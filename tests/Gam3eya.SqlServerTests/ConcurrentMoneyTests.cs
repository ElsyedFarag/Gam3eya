using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using FluentAssertions;
using Gam3eya.Application.Common.Interfaces;
using Gam3eya.Application.Features.Auth.Commands;
using Gam3eya.Application.Features.Wallet.Common;
using Gam3eya.Contracts.Responses;
using Gam3eya.Domain.Enums;
using Gam3eya.Infrastructure.Persistence;
using Gam3eya.IntegrationTests;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Gam3eya.SqlServerTests;

/// <summary>
/// Races that only a real database can produce. Both tests assert INVARIANTS
/// (money is never created or destroyed, nobody is paid twice) rather than an
/// exact winner, because which of two simultaneous requests wins is up to
/// SQL Server - but exactly one must.
///
/// If one of these fails it is most likely reporting a REAL money bug, not a
/// flaky test: read the assertion message before re-running.
/// </summary>
public class ConcurrentMoneyTests : IClassFixture<SqlServerFixture>
{
    private const string DemoPassword = "Demo@12345";
    private const string AdminEmail = "superadmin@gam3eya.com";
    private const string AdminPassword = "Integration#Tests1Aa";

    private readonly SqlServerFixture _fixture;

    public ConcurrentMoneyTests(SqlServerFixture fixture) => _fixture = fixture;

    [DockerFact]
    public async Task Concurrent_withdrawals_of_the_full_balance_debit_exactly_once()
    {
        const string member = "member4@gam3eya.demo";
        var userId = await UserIdAsync(member);
        await CreditAsync(userId, 100m);
        var startBalance = await BalanceAsync(userId);
        var driftBefore = await DriftAsync(userId);
        var requestsBefore = await WithdrawalCountAsync(userId);
        var client = await LoginAsync(member, DemoPassword);

        // Each request asks for the WHOLE balance, with its own idempotency
        // key - so only the balance check / RowVersion can stop a double spend.
        var responses = await Task.WhenAll(Enumerable.Range(0, 6)
            .Select(_ => WithdrawAsync(client, startBalance)));

        var statuses = responses.Select(r => r.StatusCode).ToList();
        statuses.Should().OnlyContain(
            s => s == HttpStatusCode.OK || s == HttpStatusCode.Conflict,
            "a lost race must come back as a clean 409, never a 500");
        statuses.Count(s => s == HttpStatusCode.OK).Should().Be(1, "the balance only covers one withdrawal");

        (await BalanceAsync(userId)).Should().Be(0m);
        (await WithdrawalCountAsync(userId)).Should().Be(requestsBefore + 1);
        (await DriftAsync(userId)).Should().Be(driftBefore, "every cent that left has exactly one ledger row");

        await using var db = NewDb();
        (await db.WalletTransactions.AsNoTracking().Where(t => t.UserId == userId).AnyAsync(t => t.BalanceAfter < 0))
            .Should().BeFalse("no ledger row may record a negative balance");
    }

    [DockerFact]
    public async Task Approving_and_rejecting_the_same_withdrawal_at_once_settles_exactly_one_way()
    {
        const string member = "member3@gam3eya.demo";
        var userId = await UserIdAsync(member);
        await CreditAsync(userId, 200m);
        var start = await BalanceAsync(userId);
        var memberClient = await LoginAsync(member, DemoPassword);
        var adminClient = await LoginAsync(AdminEmail, AdminPassword);

        var created = await WithdrawAsync(memberClient, 60m);
        created.StatusCode.Should().Be(HttpStatusCode.OK);
        var withdrawalId = (await created.Content.ReadAsync<ApiResponse<Guid>>())!.Data;
        (await BalanceAsync(userId)).Should().Be(start - 60m);

        // The dangerous pair: "money sent" (approve) racing "give it back" (reject).
        var results = await Task.WhenAll(
            ReviewAsync(adminClient, withdrawalId, approved: true),
            ReviewAsync(adminClient, withdrawalId, approved: false));

        results.Select(r => r.StatusCode).Should().OnlyContain(
            s => s == HttpStatusCode.OK || s == HttpStatusCode.Conflict);
        results.Count(r => r.StatusCode == HttpStatusCode.OK).Should().Be(1, "exactly one decision may win");

        await using var db = NewDb();
        var status = (await db.WalletWithdrawalRequests.AsNoTracking().SingleAsync(w => w.Id == withdrawalId)).Status;
        var refunds = await db.WalletTransactions.CountAsync(
            t => t.ReferenceId == withdrawalId && t.Type == WalletTransactionType.Refund);

        if (status == WalletWithdrawalStatus.Completed)
        {
            refunds.Should().Be(0, "approved money has left the platform - refunding it too would pay the member twice");
            (await BalanceAsync(userId)).Should().Be(start - 60m);
        }
        else
        {
            refunds.Should().Be(1);
            (await BalanceAsync(userId)).Should().Be(start, "a rejection returns the money exactly once");
        }
    }

    // -------------------------------------------------------------- helpers

    private Gam3eyaDbContext NewDb() =>
        _fixture.App.Services.CreateScope().ServiceProvider.GetRequiredService<Gam3eyaDbContext>();

    private async Task<Guid> UserIdAsync(string email)
    {
        await using var db = NewDb();
        return await db.Users.AsNoTracking().Where(u => u.Email == email).Select(u => u.Id).SingleAsync();
    }

    /// <summary>Credits through the real ledger (the code path production uses), bypassing payment gateways.</summary>
    private async Task CreditAsync(Guid userId, decimal amount)
    {
        using var scope = _fixture.App.Services.CreateScope();
        var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
        await WalletLedger.ApplyAsync(
            unitOfWork, userId, WalletTransactionType.TopUp, amount, "test credit", referenceId: null, CancellationToken.None);
        await unitOfWork.SaveChangesAsync(CancellationToken.None);
    }

    private async Task<decimal> BalanceAsync(Guid userId)
    {
        await using var db = NewDb();
        return await db.Wallets.AsNoTracking().Where(w => w.UserId == userId).Select(w => w.Balance).SingleOrDefaultAsync();
    }

    private async Task<int> WithdrawalCountAsync(Guid userId)
    {
        await using var db = NewDb();
        return await db.WalletWithdrawalRequests.CountAsync(w => w.UserId == userId);
    }

    /// <summary>balance - sum(ledger): seeded wallets may start with un-ledgered balance, so the invariant is "this number never changes".</summary>
    private async Task<decimal> DriftAsync(Guid userId)
    {
        await using var db = NewDb();
        var ledgerSum = await db.WalletTransactions.AsNoTracking()
            .Where(t => t.UserId == userId)
            .Select(t => (decimal?)t.Amount)
            .SumAsync() ?? 0m;
        return await BalanceAsync(userId) - ledgerSum;
    }

    private async Task<HttpClient> LoginAsync(string email, string password)
    {
        var client = _fixture.App.CreateTestClient();
        var response = await client.PostJsonAsync("/api/v1/auth/login", new { Email = email, Password = password });
        response.StatusCode.Should().Be(HttpStatusCode.OK, $"{email} must be able to log in");
        var login = (await response.Content.ReadAsync<ApiResponse<LoginResult>>())!.Data!;
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", login.AccessToken);
        return client;
    }

    private static async Task<HttpResponseMessage> WithdrawAsync(HttpClient client, decimal amount)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/v1/wallet/withdraw")
        {
            Content = new StringContent(
                $"{{\"amount\":{amount.ToString(System.Globalization.CultureInfo.InvariantCulture)},\"method\":\"PayPal\",\"destination\":\"member@example.com\"}}",
                System.Text.Encoding.UTF8,
                "application/json"),
        };
        request.Headers.Add("Idempotency-Key", Guid.NewGuid().ToString());
        return await client.SendAsync(request);
    }

    private static async Task<HttpResponseMessage> ReviewAsync(HttpClient admin, Guid withdrawalId, bool approved)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, $"/api/v1/admin/wallet/withdrawals/{withdrawalId}/review")
        {
            Content = JsonContent.Create(
                new { Approved = approved, RejectionReason = approved ? null : "race test" },
                options: TestJson.Options),
        };
        request.Headers.Add("Idempotency-Key", Guid.NewGuid().ToString());
        return await admin.SendAsync(request);
    }
}
