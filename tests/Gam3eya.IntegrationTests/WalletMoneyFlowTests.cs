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
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Gam3eya.IntegrationTests;

/// <summary>
/// Money-path invariants for the wallet, checked end to end through the real
/// HTTP pipeline (validation, idempotency filter, handlers, ledger):
///
///  1. The balance can never go negative, and a refused debit changes nothing.
///  2. Every balance change has a ledger row, and ledger rows always sum to
///     the balance (no money appears or disappears).
///  3. A withdrawal debits at request time; rejection refunds EXACTLY once;
///     approval never refunds - and a decided request can't be decided again.
///  4. Replaying a request with the same Idempotency-Key never debits twice.
///  5. Amounts the database can't store faithfully (&gt; 2 decimals, overflow)
///     are rejected up front.
///  6. Admin decisions are written to the audit log.
///
/// Limits worth knowing: the test host uses EF's in-memory provider, which
/// does not enforce rowversion concurrency tokens - so "two simultaneous
/// withdrawals of the full balance" is NOT covered here. That race is guarded
/// by Wallet.RowVersion in SQL Server and needs a real-database test (see
/// ROADMAP). Assertions are relative to each test's own starting balance so
/// the tests don't depend on run order.
/// </summary>
public class WalletMoneyFlowTests : IClassFixture<CustomWebApplicationFactory>, IAsyncLifetime
{
    private const string DemoPassword = "Demo@12345";
    private const string AdminEmail = "superadmin@gam3eya.com";
    private const string AdminPassword = "Integration#Tests1Aa";

    private readonly CustomWebApplicationFactory _factory;
    // /auth/* is rate limited to 10 requests/minute per host; log each
    // account in once and reuse the client across tests (they run serially).
    private readonly Dictionary<string, HttpClient> _clients = new();

    public WalletMoneyFlowTests(CustomWebApplicationFactory factory)
    {
        _factory = factory;
    }

    public Task InitializeAsync() => Task.CompletedTask;

    public Task DisposeAsync()
    {
        foreach (var client in _clients.Values)
        {
            client.Dispose();
        }

        return Task.CompletedTask;
    }

    // ---------------------------------------------------------------- tests

    [Fact]
    public async Task A_withdrawal_debits_immediately_and_every_change_has_a_matching_ledger_row()
    {
        const string member = "member1@gam3eya.demo";
        var userId = await UserIdAsync(member);
        await CreditAsync(userId, 500m);
        var before = await BalanceAsync(userId);
        var drift = await DriftAsync(userId);

        var response = await WithdrawAsync(member, 120m);
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var withdrawalId = await IdFromAsync(response);

        (await BalanceAsync(userId)).Should().Be(before - 120m);

        await using var db = NewDb();
        var row = await db.WalletTransactions.AsNoTracking()
            .SingleAsync(t => t.ReferenceId == withdrawalId && t.Type == WalletTransactionType.Withdrawal);
        row.Amount.Should().Be(-120m);
        row.BalanceAfter.Should().Be(before - 120m);

        await AssertNoMoneyAppearedOrVanishedAsync(userId, drift);
    }

    [Fact]
    public async Task A_withdrawal_larger_than_the_balance_is_refused_and_changes_nothing()
    {
        const string member = "member2@gam3eya.demo";
        var userId = await UserIdAsync(member);
        await CreditAsync(userId, 100m);
        var before = await BalanceAsync(userId);
        var ledgerRowsBefore = await LedgerCountAsync(userId);
        var requestsBefore = await WithdrawalCountAsync(userId);

        var response = await WithdrawAsync(member, before + 0.01m);

        response.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await BalanceAsync(userId)).Should().Be(before);
        (await LedgerCountAsync(userId)).Should().Be(ledgerRowsBefore, "a refused debit must not leave a ledger row");
        (await WithdrawalCountAsync(userId)).Should().Be(requestsBefore, "a refused debit must not leave a withdrawal request");
    }

    [Fact]
    public async Task Withdrawing_the_exact_balance_leaves_zero_and_the_next_cent_is_refused()
    {
        const string member = "member3@gam3eya.demo";
        var userId = await UserIdAsync(member);
        await CreditAsync(userId, 75.50m);
        var balance = await BalanceAsync(userId);
        var drift = await DriftAsync(userId);

        (await WithdrawAsync(member, balance)).StatusCode.Should().Be(HttpStatusCode.OK);
        (await BalanceAsync(userId)).Should().Be(0m);

        (await WithdrawAsync(member, 0.01m)).StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await BalanceAsync(userId)).Should().Be(0m, "the balance must never go negative");

        await AssertNoMoneyAppearedOrVanishedAsync(userId, drift);
    }

    [Theory]
    [InlineData("0.004")]               // would be silently rounded to 0.00 by decimal(18,2)
    [InlineData("10.555")]              // third decimal
    [InlineData("99999999999999999")]   // overflows decimal(18,2)
    [InlineData("0")]
    [InlineData("-5")]
    public async Task Amounts_the_database_cannot_store_faithfully_are_rejected_before_any_money_moves(string amount)
    {
        const string member = "member4@gam3eya.demo";
        var userId = await UserIdAsync(member);
        await CreditAsync(userId, 1000m);
        var before = await BalanceAsync(userId);
        var ledgerRowsBefore = await LedgerCountAsync(userId);

        var response = await WithdrawRawAsync(member, amount);

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await BalanceAsync(userId)).Should().Be(before);
        (await LedgerCountAsync(userId)).Should().Be(ledgerRowsBefore);
    }

    [Fact]
    public async Task A_two_decimal_amount_is_accepted()
    {
        const string member = "member4@gam3eya.demo";
        var userId = await UserIdAsync(member);
        await CreditAsync(userId, 50m);
        var before = await BalanceAsync(userId);

        (await WithdrawAsync(member, 10.50m)).StatusCode.Should().Be(HttpStatusCode.OK);

        (await BalanceAsync(userId)).Should().Be(before - 10.50m);
    }

    [Fact]
    public async Task Replaying_a_withdrawal_with_the_same_idempotency_key_does_not_debit_twice()
    {
        const string member = "member5@gam3eya.demo";
        var userId = await UserIdAsync(member);
        await CreditAsync(userId, 300m);
        var before = await BalanceAsync(userId);
        var requestsBefore = await WithdrawalCountAsync(userId);
        var key = Guid.NewGuid().ToString();

        var first = await WithdrawAsync(member, 100m, key);
        var replay = await WithdrawAsync(member, 100m, key);

        first.StatusCode.Should().Be(HttpStatusCode.OK);
        replay.StatusCode.Should().Be(HttpStatusCode.OK, "a replay returns the original response");
        (await IdFromAsync(replay)).Should().Be(await IdFromAsync(first));

        (await BalanceAsync(userId)).Should().Be(before - 100m, "only one debit may happen");
        (await WithdrawalCountAsync(userId)).Should().Be(requestsBefore + 1);
    }

    [Fact]
    public async Task Reusing_an_idempotency_key_with_a_different_amount_is_refused()
    {
        const string member = "member5@gam3eya.demo";
        var userId = await UserIdAsync(member);
        await CreditAsync(userId, 300m);
        var before = await BalanceAsync(userId);
        var key = Guid.NewGuid().ToString();

        (await WithdrawAsync(member, 10m, key)).StatusCode.Should().Be(HttpStatusCode.OK);
        var tampered = await WithdrawAsync(member, 250m, key);

        tampered.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await BalanceAsync(userId)).Should().Be(before - 10m);
    }

    [Fact]
    public async Task Rejecting_a_withdrawal_refunds_exactly_once()
    {
        const string member = "member1@gam3eya.demo";
        var userId = await UserIdAsync(member);
        await CreditAsync(userId, 200m);
        var start = await BalanceAsync(userId);
        var drift = await DriftAsync(userId);

        var withdrawalId = await IdFromAsync(await WithdrawAsync(member, 80m));
        (await BalanceAsync(userId)).Should().Be(start - 80m);

        var reject = await ReviewAsync(withdrawalId, approved: false, reason: "بيانات الاستلام غير صحيحة");
        reject.StatusCode.Should().Be(HttpStatusCode.OK);
        (await BalanceAsync(userId)).Should().Be(start, "the full amount comes back");

        // Deciding the same request again - with a brand-new idempotency key,
        // so this exercises the handler's own guard, not the replay cache.
        var again = await ReviewAsync(withdrawalId, approved: false, reason: "مرة تانية");
        again.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await BalanceAsync(userId)).Should().Be(start, "a second rejection must not refund again");

        await using var db = NewDb();
        (await db.WalletTransactions.CountAsync(t => t.ReferenceId == withdrawalId && t.Type == WalletTransactionType.Refund))
            .Should().Be(1);

        await AssertNoMoneyAppearedOrVanishedAsync(userId, drift);
    }

    [Fact]
    public async Task An_approved_withdrawal_never_refunds_and_cannot_be_rejected_afterwards()
    {
        const string member = "member2@gam3eya.demo";
        var userId = await UserIdAsync(member);
        await CreditAsync(userId, 200m);
        var start = await BalanceAsync(userId);

        var withdrawalId = await IdFromAsync(await WithdrawAsync(member, 60m));

        (await ReviewAsync(withdrawalId, approved: true)).StatusCode.Should().Be(HttpStatusCode.OK);
        (await BalanceAsync(userId)).Should().Be(start - 60m, "the money has left the platform");

        // The dangerous sequence: money already sent externally, then someone
        // "rejects" it - that would hand the member the money twice.
        var lateReject = await ReviewAsync(withdrawalId, approved: false, reason: "خطأ");
        lateReject.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await BalanceAsync(userId)).Should().Be(start - 60m);

        await using var db = NewDb();
        (await db.WalletTransactions.CountAsync(t => t.ReferenceId == withdrawalId && t.Type == WalletTransactionType.Refund))
            .Should().Be(0);
        (await db.WalletWithdrawalRequests.AsNoTracking().SingleAsync(w => w.Id == withdrawalId))
            .Status.Should().Be(WalletWithdrawalStatus.Completed);
    }

    [Fact]
    public async Task A_rejection_must_carry_a_reason()
    {
        const string member = "member3@gam3eya.demo";
        var userId = await UserIdAsync(member);
        await CreditAsync(userId, 100m);
        var start = await BalanceAsync(userId);
        var withdrawalId = await IdFromAsync(await WithdrawAsync(member, 30m));

        var response = await ReviewAsync(withdrawalId, approved: false, reason: null);

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await BalanceAsync(userId)).Should().Be(start - 30m, "nothing was decided, so nothing is refunded");
    }

    [Fact]
    public async Task A_regular_member_cannot_review_withdrawals()
    {
        const string member = "member4@gam3eya.demo";
        var userId = await UserIdAsync(member);
        await CreditAsync(userId, 100m);
        var withdrawalId = await IdFromAsync(await WithdrawAsync(member, 20m));

        var response = await ReviewAsync(withdrawalId, approved: true, asEmail: member, password: DemoPassword);

        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        await using var db = NewDb();
        (await db.WalletWithdrawalRequests.AsNoTracking().SingleAsync(w => w.Id == withdrawalId))
            .Status.Should().Be(WalletWithdrawalStatus.Pending);
    }

    [Fact]
    public async Task Admin_decisions_are_written_to_the_audit_log()
    {
        const string member = "member5@gam3eya.demo";
        var userId = await UserIdAsync(member);
        await CreditAsync(userId, 100m);
        var withdrawalId = await IdFromAsync(await WithdrawAsync(member, 40m));

        (await ReviewAsync(withdrawalId, approved: false, reason: "اختبار")).StatusCode.Should().Be(HttpStatusCode.OK);

        await using var db = NewDb();
        var adminId = await UserIdAsync(AdminEmail);
        var entry = await db.AuditLogs.AsNoTracking()
            .SingleAsync(a => a.EntityId == withdrawalId && a.Action == "WithdrawalRejected");
        entry.UserId.Should().Be(adminId, "the audit row records who decided, not whose money it was");
        entry.NewValues.Should().Contain("Rejected");
    }

    // -------------------------------------------------------------- helpers

    private Gam3eyaDbContext NewDb() =>
        _factory.Services.CreateScope().ServiceProvider.GetRequiredService<Gam3eyaDbContext>();

    private async Task<Guid> UserIdAsync(string email)
    {
        await using var db = NewDb();
        return await db.Users.AsNoTracking().Where(u => u.Email == email).Select(u => u.Id).SingleAsync();
    }

    /// <summary>Credits through the real ledger (same code path production uses), bypassing payment gateways.</summary>
    private async Task CreditAsync(Guid userId, decimal amount)
    {
        using var scope = _factory.Services.CreateScope();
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

    private async Task<int> LedgerCountAsync(Guid userId)
    {
        await using var db = NewDb();
        return await db.WalletTransactions.CountAsync(t => t.UserId == userId);
    }

    private async Task<int> WithdrawalCountAsync(Guid userId)
    {
        await using var db = NewDb();
        return await db.WalletWithdrawalRequests.CountAsync(w => w.UserId == userId);
    }

    /// <summary>
    /// balance - sum(ledger). Seeded demo wallets may start with a balance
    /// that has no ledger history, so the invariant tests can rely on is
    /// "this number never changes": every cent that moves must move through
    /// the ledger. (Row ordering by timestamp is deliberately avoided - two
    /// rows written in the same millisecond would make it flaky.)
    /// </summary>
    private async Task<decimal> DriftAsync(Guid userId)
    {
        await using var db = NewDb();
        var ledgerSum = await db.WalletTransactions.AsNoTracking()
            .Where(t => t.UserId == userId)
            .Select(t => (decimal?)t.Amount)
            .SumAsync() ?? 0m;
        return await BalanceAsync(userId) - ledgerSum;
    }

    private async Task AssertNoMoneyAppearedOrVanishedAsync(Guid userId, decimal driftBefore)
    {
        (await DriftAsync(userId)).Should().Be(driftBefore, "every balance change must have a matching ledger row");

        await using var db = NewDb();
        (await db.WalletTransactions.AsNoTracking().Where(t => t.UserId == userId).AnyAsync(t => t.BalanceAfter < 0))
            .Should().BeFalse("no ledger row may ever record a negative balance");
    }

    private async Task<HttpClient> ClientAsync(string email, string password)
    {
        if (_clients.TryGetValue(email, out var existing))
        {
            return existing;
        }

        var client = _factory.CreateTestClient();
        var response = await client.PostJsonAsync("/api/v1/auth/login", new { Email = email, Password = password });
        response.StatusCode.Should().Be(HttpStatusCode.OK, $"{email} must be able to log in for these tests to mean anything");
        var login = (await response.Content.ReadAsync<ApiResponse<LoginResult>>())!.Data!;
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", login.AccessToken);

        _clients[email] = client;
        return client;
    }

    private Task<HttpResponseMessage> WithdrawAsync(string memberEmail, decimal amount, string? idempotencyKey = null) =>
        WithdrawRawAsync(memberEmail, amount.ToString(System.Globalization.CultureInfo.InvariantCulture), idempotencyKey);

    /// <summary>Sends the amount as a raw JSON number so values like 0.004 or 99999999999999999 reach the server untouched.</summary>
    private async Task<HttpResponseMessage> WithdrawRawAsync(string memberEmail, string rawAmount, string? idempotencyKey = null)
    {
        var client = await ClientAsync(memberEmail, DemoPassword);
        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/v1/wallet/withdraw")
        {
            Content = new StringContent(
                $"{{\"amount\":{rawAmount},\"method\":\"PayPal\",\"destination\":\"member@example.com\"}}",
                System.Text.Encoding.UTF8,
                "application/json"),
        };
        request.Headers.Add("Idempotency-Key", idempotencyKey ?? Guid.NewGuid().ToString());
        return await client.SendAsync(request);
    }

    private async Task<HttpResponseMessage> ReviewAsync(
        Guid withdrawalId,
        bool approved,
        string? reason = null,
        string asEmail = AdminEmail,
        string password = AdminPassword)
    {
        var client = await ClientAsync(asEmail, password);
        using var request = new HttpRequestMessage(HttpMethod.Post, $"/api/v1/admin/wallet/withdrawals/{withdrawalId}/review")
        {
            Content = JsonContent.Create(new { Approved = approved, RejectionReason = reason }, options: TestJson.Options),
        };
        request.Headers.Add("Idempotency-Key", Guid.NewGuid().ToString());
        return await client.SendAsync(request);
    }

    private static async Task<Guid> IdFromAsync(HttpResponseMessage response) =>
        (await response.Content.ReadAsync<ApiResponse<Guid>>())!.Data;
}
