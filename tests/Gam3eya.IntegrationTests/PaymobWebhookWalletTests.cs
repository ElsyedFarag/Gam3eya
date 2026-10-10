using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using FluentAssertions;
using Gam3eya.Domain.Entities;
using Gam3eya.Domain.Enums;
using Gam3eya.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Gam3eya.IntegrationTests;

/// <summary>
/// The Paymob webhook is the only thing that turns a card payment into wallet
/// money, so these tests send genuinely signed callbacks (same HMAC recipe as
/// production) for seeded pending top-ups and check the money side:
///
///  - a successful, signed callback credits exactly once - however many times
///    Paymob (or the redirect fallback) delivers it;
///  - a callback whose amount differs from what was quoted credits nothing;
///  - one real Paymob payment cannot fund two top-ups;
///  - pending / refunded / failed callbacks never credit; a verified success
///    after an earlier failure DOES (Paymob lets customers retry);
///  - a manual InstaPay top-up can't be settled through the Paymob webhook.
///
/// (Signature rejection itself is covered by WebhookSecurityTests.)
/// </summary>
public class PaymobWebhookWalletTests : IClassFixture<CustomWebApplicationFactory>
{
    // Must match CustomWebApplicationFactory's Paymob:HmacSecret.
    private const string HmacSecret = "integration-tests-hmac-secret";
    private static long _nextPaymobTransactionId = 7_000_000;

    private readonly CustomWebApplicationFactory _factory;

    public PaymobWebhookWalletTests(CustomWebApplicationFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task A_successful_callback_credits_the_wallet_exactly_once_however_often_it_is_delivered()
    {
        var userId = await UserIdAsync("member1@gam3eya.demo");
        var topUp = await SeedTopUpAsync(userId, 250m);
        var before = await BalanceAsync(userId);
        var paymobId = NextPaymobId();

        for (var delivery = 1; delivery <= 3; delivery++)
        {
            var response = await DeliverAsync(topUp.MerchantOrderId, 25_000, paymobId);
            response.StatusCode.Should().Be(HttpStatusCode.OK, $"delivery #{delivery} must be acknowledged so Paymob stops retrying");
        }

        (await BalanceAsync(userId)).Should().Be(before + 250m, "three deliveries, one credit");

        await using var db = NewDb();
        (await db.WalletTransactions.CountAsync(t => t.ReferenceId == topUp.Id && t.Type == WalletTransactionType.TopUp))
            .Should().Be(1);

        var stored = await db.WalletTopUpTransactions.AsNoTracking().SingleAsync(t => t.Id == topUp.Id);
        stored.Status.Should().Be(PaymentGatewayTransactionStatus.Completed);
        stored.ProviderTransactionId.Should().Be(paymobId.ToString());
        stored.WalletTransactionId.Should().NotBeNull();
    }

    [Fact]
    public async Task A_signed_callback_for_a_different_amount_credits_nothing()
    {
        var userId = await UserIdAsync("member2@gam3eya.demo");
        var topUp = await SeedTopUpAsync(userId, 500m);
        var before = await BalanceAsync(userId);

        // Genuinely signed by Paymob, but for 5.00 EGP - not the 500.00 quoted.
        var response = await DeliverAsync(topUp.MerchantOrderId, amountCents: 500, NextPaymobId());

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        (await BalanceAsync(userId)).Should().Be(before);
        (await StatusAsync(topUp.Id)).Should().Be(PaymentGatewayTransactionStatus.Pending, "left for manual reconciliation, not settled");
    }

    [Fact]
    public async Task A_callback_in_a_different_currency_credits_nothing()
    {
        var userId = await UserIdAsync("member2@gam3eya.demo");
        var topUp = await SeedTopUpAsync(userId, 100m);
        var before = await BalanceAsync(userId);

        var response = await DeliverAsync(topUp.MerchantOrderId, 10_000, NextPaymobId(), currency: "USD");

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        (await BalanceAsync(userId)).Should().Be(before);
    }

    [Fact]
    public async Task One_paymob_payment_cannot_fund_two_top_ups()
    {
        var userId = await UserIdAsync("member3@gam3eya.demo");
        var first = await SeedTopUpAsync(userId, 100m);
        var second = await SeedTopUpAsync(userId, 100m);
        var before = await BalanceAsync(userId);
        var samePaymobPayment = NextPaymobId();

        // merchant_order_id is not covered by the HMAC, so the same signed
        // payment can be re-pointed at another pending top-up of equal value.
        await DeliverAsync(first.MerchantOrderId, 10_000, samePaymobPayment);
        await DeliverAsync(second.MerchantOrderId, 10_000, samePaymobPayment);

        (await BalanceAsync(userId)).Should().Be(before + 100m, "the second top-up must not be credited by the same payment");
        (await StatusAsync(first.Id)).Should().Be(PaymentGatewayTransactionStatus.Completed);
        (await StatusAsync(second.Id)).Should().Be(PaymentGatewayTransactionStatus.Pending);
    }

    [Theory]
    [InlineData("pending")]
    [InlineData("refunded")]
    [InlineData("voided")]
    public async Task Pending_refunded_and_voided_callbacks_never_credit(string kind)
    {
        var userId = await UserIdAsync("member4@gam3eya.demo");
        var topUp = await SeedTopUpAsync(userId, 80m);
        var before = await BalanceAsync(userId);

        var response = await DeliverAsync(
            topUp.MerchantOrderId, 8_000, NextPaymobId(),
            pending: kind == "pending",
            refunded: kind == "refunded",
            voided: kind == "voided");

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        (await BalanceAsync(userId)).Should().Be(before);
        (await StatusAsync(topUp.Id)).Should().Be(PaymentGatewayTransactionStatus.Pending);
    }

    [Fact]
    public async Task A_failed_callback_does_not_credit_but_a_later_verified_success_does()
    {
        var userId = await UserIdAsync("member4@gam3eya.demo");
        var topUp = await SeedTopUpAsync(userId, 60m);
        var before = await BalanceAsync(userId);

        await DeliverAsync(topUp.MerchantOrderId, 6_000, NextPaymobId(), success: false);
        (await BalanceAsync(userId)).Should().Be(before);
        (await StatusAsync(topUp.Id)).Should().Be(PaymentGatewayTransactionStatus.Failed);

        // Paymob lets the customer retry on the same checkout; the money was really captured.
        await DeliverAsync(topUp.MerchantOrderId, 6_000, NextPaymobId());
        (await BalanceAsync(userId)).Should().Be(before + 60m);
        (await StatusAsync(topUp.Id)).Should().Be(PaymentGatewayTransactionStatus.Completed);
    }

    [Fact]
    public async Task A_manual_instapay_top_up_cannot_be_settled_through_the_paymob_webhook()
    {
        var userId = await UserIdAsync("member5@gam3eya.demo");
        var topUp = await SeedTopUpAsync(userId, 90m, PaymentGatewayProvider.InstaPay);
        var before = await BalanceAsync(userId);

        var response = await DeliverAsync(topUp.MerchantOrderId, 9_000, NextPaymobId());

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        (await BalanceAsync(userId)).Should().Be(before, "InstaPay top-ups are only ever settled by an admin's review");
        (await StatusAsync(topUp.Id)).Should().Be(PaymentGatewayTransactionStatus.Pending);
    }

    // -------------------------------------------------------------- helpers

    private static long NextPaymobId() => Interlocked.Increment(ref _nextPaymobTransactionId);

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

    private async Task<PaymentGatewayTransactionStatus> StatusAsync(Guid topUpId)
    {
        await using var db = NewDb();
        return await db.WalletTopUpTransactions.AsNoTracking().Where(t => t.Id == topUpId).Select(t => t.Status).SingleAsync();
    }

    private async Task<WalletTopUpTransaction> SeedTopUpAsync(
        Guid userId,
        decimal amount,
        PaymentGatewayProvider provider = PaymentGatewayProvider.Paymob)
    {
        await using var db = NewDb();
        var topUp = new WalletTopUpTransaction
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            Amount = amount,
            Provider = provider,
            Status = PaymentGatewayTransactionStatus.Pending,
            MerchantOrderId = Guid.NewGuid(),
        };
        db.WalletTopUpTransactions.Add(topUp);
        await db.SaveChangesAsync();
        return topUp;
    }

    /// <summary>POSTs a callback signed the way Paymob signs it (HMAC-SHA512 over the documented field order).</summary>
    private async Task<HttpResponseMessage> DeliverAsync(
        Guid merchantOrderId,
        long amountCents,
        long paymobTransactionId,
        bool success = true,
        bool pending = false,
        bool refunded = false,
        bool voided = false,
        string currency = "EGP")
    {
        var transaction = new Dictionary<string, object?>
        {
            ["amount_cents"] = amountCents,
            ["created_at"] = "2026-01-01T00:00:00Z",
            ["currency"] = currency,
            ["error_occured"] = false,
            ["has_parent_transaction"] = false,
            ["id"] = paymobTransactionId,
            ["integration_id"] = 1,
            ["is_3d_secure"] = false,
            ["is_auth"] = false,
            ["is_capture"] = false,
            ["is_refunded"] = refunded,
            ["is_standalone_payment"] = true,
            ["is_voided"] = voided,
            ["order"] = new Dictionary<string, object?>
            {
                ["id"] = 987_654_321,
                ["merchant_order_id"] = merchantOrderId.ToString(),
            },
            ["owner"] = 555,
            ["pending"] = pending,
            ["source_data"] = new Dictionary<string, object?>
            {
                ["pan"] = "1234",
                ["sub_type"] = "Visa",
                ["type"] = "card",
            },
            ["success"] = success,
        };

        using var client = _factory.CreateTestClient();
        return await client.PostAsJsonAsync(
            $"/api/v1/payments/gateway/paymob/webhook?hmac={Sign(transaction)}",
            new { obj = transaction });
    }

    private static string Sign(Dictionary<string, object?> transaction)
    {
        string[] fieldOrder =
        [
            "amount_cents", "created_at", "currency", "error_occured", "has_parent_transaction",
            "id", "integration_id", "is_3d_secure", "is_auth", "is_capture", "is_refunded",
            "is_standalone_payment", "is_voided", "order.id", "owner", "pending",
            "source_data.pan", "source_data.sub_type", "source_data.type", "success",
        ];

        var json = JsonSerializer.SerializeToElement(transaction);
        var concatenated = new StringBuilder();

        foreach (var field in fieldOrder)
        {
            var current = json;
            foreach (var segment in field.Split('.'))
            {
                current = current.TryGetProperty(segment, out var next) ? next : default;
            }

            concatenated.Append(current.ValueKind switch
            {
                JsonValueKind.True => "true",
                JsonValueKind.False => "false",
                JsonValueKind.String => current.GetString(),
                JsonValueKind.Number => current.GetRawText(),
                _ => string.Empty,
            });
        }

        using var hmac = new HMACSHA512(Encoding.UTF8.GetBytes(HmacSecret));
        return Convert.ToHexString(hmac.ComputeHash(Encoding.UTF8.GetBytes(concatenated.ToString()))).ToLowerInvariant();
    }
}
