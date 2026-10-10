using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using FluentAssertions;
using Gam3eya.Application.Common.Interfaces;
using Gam3eya.Application.Features.Auth.Commands;
using Gam3eya.Application.Features.FeatureFlags.Common;
using Gam3eya.Application.Features.Wallet.Common;
using Gam3eya.Contracts.Responses;
using Gam3eya.Domain.Enums;
using Gam3eya.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Gam3eya.IntegrationTests;

/// <summary>
/// The emergency pause switches: while one is ON the matching money action is
/// refused with a clear 409 and NOTHING moves; switching it OFF restores
/// normal service immediately. Also pins what must stay available while
/// paused (rejecting a withdrawal = giving money back).
/// </summary>
public class EmergencyControlsTests : IClassFixture<CustomWebApplicationFactory>
{
    private const string Admin = "superadmin@gam3eya.com";
    private const string AdminPassword = "Integration#Tests1Aa";
    private const string Member = "member3@gam3eya.demo";
    private const string MemberPassword = "Demo@12345";

    private readonly CustomWebApplicationFactory _factory;

    public EmergencyControlsTests(CustomWebApplicationFactory factory)
    {
        _factory = factory;
    }

    // One login per account for the whole class (the /auth rate limit is 10/min).
    private static readonly Dictionary<string, HttpClient> Clients = new();
    private static readonly SemaphoreSlim Gate = new(1, 1);

    private async Task<HttpClient> ClientAsync(string email, string password)
    {
        await Gate.WaitAsync();
        try
        {
            if (Clients.TryGetValue(email, out var existing)) return existing;

            var client = _factory.CreateTestClient();
            var response = await client.PostJsonAsync("/api/v1/auth/login", new { Email = email, Password = password });
            response.StatusCode.Should().Be(HttpStatusCode.OK);
            var login = (await response.Content.ReadAsync<ApiResponse<LoginResult>>())!.Data!;
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", login.AccessToken);
            return Clients[email] = client;
        }
        finally
        {
            Gate.Release();
        }
    }

    private async Task SetPausedAsync(string key, bool paused)
    {
        var admin = await ClientAsync(Admin, AdminPassword);
        var response = await admin.PutAsJsonAsync($"/api/v1/feature-flags/admin/{key}", new
        {
            Description = "test",
            IsEnabled = paused,
            RolloutPercentage = 100,
            AdminsOnly = false,
        }, TestJson.Options);
        response.StatusCode.Should().Be(HttpStatusCode.OK, $"SuperAdmin must be able to flip {key}");
    }

    private Gam3eyaDbContext NewDb() =>
        _factory.Services.CreateScope().ServiceProvider.GetRequiredService<Gam3eyaDbContext>();

    private async Task<Guid> UserIdAsync(string email)
    {
        await using var db = NewDb();
        return await db.Users.AsNoTracking().Where(u => u.Email == email).Select(u => u.Id).SingleAsync();
    }

    private async Task<decimal> BalanceAsync(Guid userId)
    {
        await using var db = NewDb();
        return await db.Wallets.AsNoTracking().Where(w => w.UserId == userId).Select(w => w.Balance).SingleOrDefaultAsync();
    }

    private async Task CreditAsync(Guid userId, decimal amount)
    {
        using var scope = _factory.Services.CreateScope();
        var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
        await WalletLedger.ApplyAsync(unitOfWork, userId, WalletTransactionType.TopUp, amount, "test credit", null, CancellationToken.None);
        await unitOfWork.SaveChangesAsync(CancellationToken.None);
    }

    private async Task<HttpResponseMessage> WithdrawAsync(decimal amount)
    {
        var member = await ClientAsync(Member, MemberPassword);
        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/v1/wallet/withdraw")
        {
            Content = JsonContent.Create(new { Amount = amount, Method = "PayPal", Destination = "m@example.com" }, options: TestJson.Options),
        };
        request.Headers.Add("Idempotency-Key", Guid.NewGuid().ToString());
        return await member.SendAsync(request);
    }

    private async Task<HttpResponseMessage> ReviewAsync(Guid withdrawalId, bool approved, string? reason = null)
    {
        var admin = await ClientAsync(Admin, AdminPassword);
        using var request = new HttpRequestMessage(HttpMethod.Post, $"/api/v1/admin/wallet/withdrawals/{withdrawalId}/review")
        {
            Content = JsonContent.Create(new { Approved = approved, RejectionReason = reason }, options: TestJson.Options),
        };
        request.Headers.Add("Idempotency-Key", Guid.NewGuid().ToString());
        return await admin.SendAsync(request);
    }

    [Fact]
    public async Task The_pause_withdrawals_switch_blocks_new_requests_without_moving_money_and_lifts_cleanly()
    {
        var userId = await UserIdAsync(Member);
        await CreditAsync(userId, 200m);
        var before = await BalanceAsync(userId);

        await SetPausedAsync(EmergencyControls.PauseWithdrawals, true);
        try
        {
            var blocked = await WithdrawAsync(50m);

            blocked.StatusCode.Should().Be(HttpStatusCode.Conflict);
            (await BalanceAsync(userId)).Should().Be(before, "a paused withdrawal must not debit");
        }
        finally
        {
            await SetPausedAsync(EmergencyControls.PauseWithdrawals, false);
        }

        (await WithdrawAsync(50m)).StatusCode.Should().Be(HttpStatusCode.OK, "service resumes the moment the switch is off");
        (await BalanceAsync(userId)).Should().Be(before - 50m);
    }

    [Fact]
    public async Task While_withdrawals_are_paused_approval_is_blocked_but_rejection_still_refunds()
    {
        var userId = await UserIdAsync(Member);
        await CreditAsync(userId, 300m);

        // Two requests made BEFORE the pause.
        var start = await BalanceAsync(userId);
        var first = (await (await WithdrawAsync(40m)).Content.ReadAsync<ApiResponse<Guid>>())!.Data;
        var second = (await (await WithdrawAsync(60m)).Content.ReadAsync<ApiResponse<Guid>>())!.Data;
        (await BalanceAsync(userId)).Should().Be(start - 100m);

        await SetPausedAsync(EmergencyControls.PauseWithdrawals, true);
        try
        {
            (await ReviewAsync(first, approved: true)).StatusCode.Should().Be(HttpStatusCode.Conflict, "approving would send money out");

            (await ReviewAsync(second, approved: false, "إيقاف طارئ")).StatusCode.Should().Be(HttpStatusCode.OK, "rejecting only gives money back");
            (await BalanceAsync(userId)).Should().Be(start - 40m, "the rejected 60 is refunded; the still-pending 40 stays held");
        }
        finally
        {
            await SetPausedAsync(EmergencyControls.PauseWithdrawals, false);
        }

        (await ReviewAsync(first, approved: true)).StatusCode.Should().Be(HttpStatusCode.OK, "the held request can be approved once the pause is lifted");
    }

    [Fact]
    public async Task The_pause_topups_switch_blocks_starting_a_top_up()
    {
        var member = await ClientAsync(Member, MemberPassword);

        await SetPausedAsync(EmergencyControls.PauseTopUps, true);
        try
        {
            var response = await member.PostAsJsonAsync("/api/v1/wallet/top-up", new { Amount = 100m, Method = "Card" }, TestJson.Options);

            response.StatusCode.Should().Be(HttpStatusCode.Conflict);
        }
        finally
        {
            await SetPausedAsync(EmergencyControls.PauseTopUps, false);
        }
    }

    [Fact]
    public async Task The_pause_wallet_payments_switch_blocks_paying_installments_from_the_wallet()
    {
        var userId = await UserIdAsync(Member);
        await CreditAsync(userId, 100m);
        var before = await BalanceAsync(userId);

        await using var db = NewDb();
        var target = await db.Installments.AsNoTracking()
            .Where(i => i.GroupMember.UserId == userId && i.Amount - i.PaidAmount > 0)
            .Select(i => new { i.GroupId, i.GroupMemberId, i.Id })
            .FirstAsync();

        await SetPausedAsync(EmergencyControls.PauseWalletPayments, true);
        try
        {
            var member = await ClientAsync(Member, MemberPassword);
            using var request = new HttpRequestMessage(HttpMethod.Post, "/api/v1/wallet/pay-installment")
            {
                Content = JsonContent.Create(new
                {
                    GroupId = target.GroupId,
                    GroupMemberId = target.GroupMemberId,
                    Amount = 10m,
                    Allocations = new[] { new { InstallmentId = target.Id, Amount = 10m } },
                }, options: TestJson.Options),
            };
            request.Headers.Add("Idempotency-Key", Guid.NewGuid().ToString());

            (await member.SendAsync(request)).StatusCode.Should().Be(HttpStatusCode.Conflict);
            (await BalanceAsync(userId)).Should().Be(before);
        }
        finally
        {
            await SetPausedAsync(EmergencyControls.PauseWalletPayments, false);
        }
    }

    [Fact]
    public async Task A_regular_member_cannot_flip_an_emergency_switch()
    {
        var member = await ClientAsync(Member, MemberPassword);

        var response = await member.PutAsJsonAsync($"/api/v1/feature-flags/admin/{EmergencyControls.PauseWithdrawals}",
            new { IsEnabled = true, RolloutPercentage = 100, AdminsOnly = false }, TestJson.Options);

        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }
}
