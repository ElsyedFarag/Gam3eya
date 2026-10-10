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
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Gam3eya.IntegrationTests;

/// <summary>
/// Paying an installment from the wallet moves money and updates the group's
/// books in one step. These tests use the seeded demo group (5 members,
/// member1 is the Owner, everyone has unpaid installments in the future
/// cycle) and check that the two sides can never disagree:
///
///  - debit, Payment, allocation and installment progress all land together;
///  - the DEBIT always comes from the person paying (an owner paying for a
///    member spends their own wallet), and ordinary members can't pay for each other;
///  - nothing changes when the balance is short, the amount exceeds what is
///    owed, or the amount has fractions of a piastre;
///  - an installment can't be overpaid, and a replayed request pays once.
///
/// (Concurrent double-spend is guarded by RowVersion in SQL Server and can't
/// be reproduced on EF's in-memory provider - see WalletMoneyFlowTests.)
/// </summary>
public class WalletPayInstallmentTests : IClassFixture<CustomWebApplicationFactory>, IAsyncLifetime
{
    private const string DemoPassword = "Demo@12345";

    private readonly CustomWebApplicationFactory _factory;
    private readonly Dictionary<string, HttpClient> _clients = new();

    public WalletPayInstallmentTests(CustomWebApplicationFactory factory)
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

    [Fact]
    public async Task Paying_an_installment_debits_the_wallet_and_updates_every_record_together()
    {
        const string member = "member1@gam3eya.demo";
        var userId = await UserIdAsync(member);
        var target = await FindInstallmentAsync(member);
        await CreditAsync(userId, 500m);
        var balanceBefore = await BalanceAsync(userId);
        var drift = await DriftAsync(userId);

        var response = await PayAsync(member, target, 40m);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        (await BalanceAsync(userId)).Should().Be(balanceBefore - 40m);

        await using var db = NewDb();
        var installment = await db.Installments.AsNoTracking().SingleAsync(i => i.Id == target.InstallmentId);
        installment.PaidAmount.Should().Be(target.PaidAmount + 40m);

        var allocation = await db.PaymentAllocations.AsNoTracking()
            .SingleAsync(a => a.InstallmentId == target.InstallmentId && a.AllocatedAmount == 40m);
        var payment = await db.Payments.AsNoTracking().SingleAsync(p => p.Id == allocation.PaymentId);
        payment.PaymentMethod.Should().Be(PaymentMethod.Wallet);
        payment.Amount.Should().Be(40m);
        payment.RecordedByUserId.Should().Be(userId);

        var ledger = await db.WalletTransactions.AsNoTracking()
            .SingleAsync(t => t.UserId == userId && t.Type == WalletTransactionType.InstallmentPayment && t.ReferenceId == payment.Id);
        ledger.Amount.Should().Be(-40m);
        ledger.BalanceAfter.Should().Be(balanceBefore - 40m);

        (await DriftAsync(userId)).Should().Be(drift, "every cent that left the wallet has a ledger row");
    }

    [Fact]
    public async Task A_payment_the_balance_cannot_cover_changes_nothing()
    {
        const string member = "member2@gam3eya.demo";
        var userId = await UserIdAsync(member);
        var target = await FindInstallmentAsync(member);
        var balance = await BalanceAsync(userId);
        var paymentsBefore = await PaymentCountAsync(target.GroupMemberId);
        var ledgerBefore = await LedgerCountAsync(userId);

        var response = await PayAsync(member, target, balance + 10m);

        response.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await BalanceAsync(userId)).Should().Be(balance);
        (await InstallmentAsync(target.InstallmentId)).PaidAmount.Should().Be(target.PaidAmount);
        (await PaymentCountAsync(target.GroupMemberId)).Should().Be(paymentsBefore, "no Payment may exist without a successful debit");
        (await LedgerCountAsync(userId)).Should().Be(ledgerBefore);
    }

    [Fact]
    public async Task Paying_more_than_is_owed_is_refused_before_any_money_moves()
    {
        const string member = "member3@gam3eya.demo";
        var userId = await UserIdAsync(member);
        var target = await FindInstallmentAsync(member);
        await CreditAsync(userId, 5000m);
        var balance = await BalanceAsync(userId);

        var response = await PayAsync(member, target, target.Remaining + 1m);

        response.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await BalanceAsync(userId)).Should().Be(balance);
        (await InstallmentAsync(target.InstallmentId)).PaidAmount.Should().Be(target.PaidAmount);
    }

    [Theory]
    [InlineData("0.005")]
    [InlineData("12.345")]
    [InlineData("0")]
    [InlineData("-10")]
    public async Task Amounts_with_fractions_of_a_piastre_or_non_positive_are_rejected(string rawAmount)
    {
        const string member = "member3@gam3eya.demo";
        var userId = await UserIdAsync(member);
        var target = await FindInstallmentAsync(member);
        await CreditAsync(userId, 100m);
        var balance = await BalanceAsync(userId);

        var response = await PayRawAsync(member, target, rawAmount);

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await BalanceAsync(userId)).Should().Be(balance);
        (await InstallmentAsync(target.InstallmentId)).PaidAmount.Should().Be(target.PaidAmount);
    }

    [Fact]
    public async Task Replaying_a_payment_with_the_same_idempotency_key_pays_once()
    {
        const string member = "member4@gam3eya.demo";
        var userId = await UserIdAsync(member);
        var target = await FindInstallmentAsync(member);
        await CreditAsync(userId, 300m);
        var balance = await BalanceAsync(userId);
        var paymentsBefore = await PaymentCountAsync(target.GroupMemberId);
        var key = Guid.NewGuid().ToString();

        var first = await PayAsync(member, target, 30m, key);
        var replay = await PayAsync(member, target, 30m, key);

        first.StatusCode.Should().Be(HttpStatusCode.OK);
        replay.StatusCode.Should().Be(HttpStatusCode.OK);
        (await BalanceAsync(userId)).Should().Be(balance - 30m, "charged once");
        (await InstallmentAsync(target.InstallmentId)).PaidAmount.Should().Be(target.PaidAmount + 30m);
        (await PaymentCountAsync(target.GroupMemberId)).Should().Be(paymentsBefore + 1);
    }

    [Fact]
    public async Task The_owner_paying_for_a_member_spends_their_own_wallet_not_the_members()
    {
        const string owner = "member1@gam3eya.demo";
        const string member = "member2@gam3eya.demo";
        var ownerId = await UserIdAsync(owner);
        var memberId = await UserIdAsync(member);
        var target = await FindInstallmentAsync(member);
        await CreditAsync(ownerId, 200m);
        await CreditAsync(memberId, 200m);
        var ownerBefore = await BalanceAsync(ownerId);
        var memberBefore = await BalanceAsync(memberId);

        var response = await PayAsync(owner, target, 25m);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        (await BalanceAsync(ownerId)).Should().Be(ownerBefore - 25m);
        (await BalanceAsync(memberId)).Should().Be(memberBefore, "the member's wallet must not be touched");
        (await InstallmentAsync(target.InstallmentId)).PaidAmount.Should().Be(target.PaidAmount + 25m);
    }

    [Fact]
    public async Task An_ordinary_member_cannot_pay_another_members_installment()
    {
        const string payer = "member2@gam3eya.demo";
        const string other = "member3@gam3eya.demo";
        var payerId = await UserIdAsync(payer);
        var target = await FindInstallmentAsync(other);
        await CreditAsync(payerId, 200m);
        var balance = await BalanceAsync(payerId);

        var response = await PayAsync(payer, target, 20m);

        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await BalanceAsync(payerId)).Should().Be(balance);
        (await InstallmentAsync(target.InstallmentId)).PaidAmount.Should().Be(target.PaidAmount);
    }

    [Fact]
    public async Task Paying_the_exact_remainder_settles_the_installment_and_it_cannot_be_overpaid_afterwards()
    {
        const string member = "member5@gam3eya.demo";
        var userId = await UserIdAsync(member);
        var target = await FindInstallmentAsync(member);
        await CreditAsync(userId, target.Remaining + 100m);

        (await PayAsync(member, target, target.Remaining)).StatusCode.Should().Be(HttpStatusCode.OK);

        var settled = await InstallmentAsync(target.InstallmentId);
        settled.PaidAmount.Should().Be(settled.Amount);
        settled.Status.Should().Be(InstallmentStatus.Paid);

        var balanceAfter = await BalanceAsync(userId);
        var again = await PayAsync(member, target, 1m);

        again.StatusCode.Should().Be(HttpStatusCode.Conflict, "nothing is left to pay");
        (await BalanceAsync(userId)).Should().Be(balanceAfter);
        (await InstallmentAsync(target.InstallmentId)).PaidAmount.Should().Be(settled.Amount);
    }

    // -------------------------------------------------------------- helpers

    private sealed record Target(
        Guid GroupId,
        Guid GroupMemberId,
        Guid InstallmentId,
        decimal Amount,
        decimal PaidAmount)
    {
        public decimal Remaining => Amount - PaidAmount;
    }

    private Gam3eyaDbContext NewDb() =>
        _factory.Services.CreateScope().ServiceProvider.GetRequiredService<Gam3eyaDbContext>();

    private async Task<Guid> UserIdAsync(string email)
    {
        await using var db = NewDb();
        return await db.Users.AsNoTracking().Where(u => u.Email == email).Select(u => u.Id).SingleAsync();
    }

    /// <summary>The member's installment with the most still owing in an active group - an untouched future-cycle one in the demo data.</summary>
    private async Task<Target> FindInstallmentAsync(string email)
    {
        var userId = await UserIdAsync(email);
        await using var db = NewDb();

        var found = await db.Installments.AsNoTracking()
            .Where(i => i.GroupMember.UserId == userId
                        && i.Group.Status == Status.Active
                        && i.Status != InstallmentStatus.Cancelled
                        && i.Amount - i.PaidAmount > 0)
            .OrderByDescending(i => i.Amount - i.PaidAmount)
            .ThenByDescending(i => i.DueDate)
            .Select(i => new Target(i.GroupId, i.GroupMemberId, i.Id, i.Amount, i.PaidAmount))
            .FirstOrDefaultAsync();

        found.Should().NotBeNull($"the demo seed should give {email} at least one unpaid installment in an active group");
        return found!;
    }

    private async Task<Domain.Entities.Installment> InstallmentAsync(Guid id)
    {
        await using var db = NewDb();
        return await db.Installments.AsNoTracking().SingleAsync(i => i.Id == id);
    }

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

    private async Task<int> PaymentCountAsync(Guid groupMemberId)
    {
        await using var db = NewDb();
        return await db.Payments.CountAsync(p => p.GroupMemberId == groupMemberId);
    }

    /// <summary>balance - sum(ledger): constant as long as every cent moves through the ledger (seeded wallets may start with history-less balance).</summary>
    private async Task<decimal> DriftAsync(Guid userId)
    {
        await using var db = NewDb();
        var ledgerSum = await db.WalletTransactions.AsNoTracking()
            .Where(t => t.UserId == userId)
            .Select(t => (decimal?)t.Amount)
            .SumAsync() ?? 0m;
        return await BalanceAsync(userId) - ledgerSum;
    }

    private async Task<HttpClient> ClientAsync(string email)
    {
        if (_clients.TryGetValue(email, out var existing))
        {
            return existing;
        }

        var client = _factory.CreateTestClient();
        var response = await client.PostJsonAsync("/api/v1/auth/login", new { Email = email, Password = DemoPassword });
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var login = (await response.Content.ReadAsync<ApiResponse<LoginResult>>())!.Data!;
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", login.AccessToken);

        _clients[email] = client;
        return client;
    }

    private Task<HttpResponseMessage> PayAsync(string payerEmail, Target target, decimal amount, string? idempotencyKey = null) =>
        PayRawAsync(payerEmail, target, amount.ToString(System.Globalization.CultureInfo.InvariantCulture), idempotencyKey);

    /// <summary>Raw JSON number so values like 0.005 reach the server untouched.</summary>
    private async Task<HttpResponseMessage> PayRawAsync(string payerEmail, Target target, string rawAmount, string? idempotencyKey = null)
    {
        var client = await ClientAsync(payerEmail);
        var json =
            $"{{\"groupId\":\"{target.GroupId}\",\"groupMemberId\":\"{target.GroupMemberId}\",\"amount\":{rawAmount}," +
            $"\"allocations\":[{{\"installmentId\":\"{target.InstallmentId}\",\"amount\":{rawAmount}}}]}}";

        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/v1/wallet/pay-installment")
        {
            Content = new StringContent(json, System.Text.Encoding.UTF8, "application/json"),
        };
        request.Headers.Add("Idempotency-Key", idempotencyKey ?? Guid.NewGuid().ToString());
        return await client.SendAsync(request);
    }
}
