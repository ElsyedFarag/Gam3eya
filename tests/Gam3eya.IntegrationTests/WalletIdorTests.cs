using System.Net;
using System.Net.Http.Headers;
using FluentAssertions;
using Gam3eya.Application.Features.Auth.Commands;
using Gam3eya.Application.Features.Wallet.Commands.InitiateWalletTopUp;
using Gam3eya.Contracts.Responses;
using Xunit;

namespace Gam3eya.IntegrationTests;

/// <summary>
/// Confirms the IDOR protection documented directly on
/// WalletController.GetTopUpStatus ("Another user's top-up is a 404")
/// actually holds at the HTTP level, using two of the seeded demo
/// accounts. Uses the WalletTopUpMethod.MobileWallet flow specifically
/// because it only ever writes a Pending tracking row - see
/// InitiateWalletTopUpCommand.InitiateNativeTopUpAsync - and never calls
/// out to Paymob, so this test has no real network dependency.
/// </summary>
public class WalletIdorTests : IClassFixture<CustomWebApplicationFactory>
{
    private readonly CustomWebApplicationFactory _factory;

    public WalletIdorTests(CustomWebApplicationFactory factory)
    {
        _factory = factory;
    }

    private async Task<HttpClient> LoginAsAsync(string email, string password)
    {
        var client = _factory.CreateTestClient();

        var response = await client.PostJsonAsync("/api/v1/auth/login", new { Email = email, Password = password });
        response.StatusCode.Should().Be(HttpStatusCode.OK, "the seeded demo account must be able to log in for this test to mean anything");

        var login = (await response.Content.ReadAsync<ApiResponse<LoginResult>>())!.Data!;
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", login.AccessToken);

        return client;
    }

    [Fact]
    public async Task A_member_cannot_read_another_members_wallet_top_up_by_id()
    {
        using var member1Client = await LoginAsAsync("member1@gam3eya.demo", "Demo@12345");
        using var member2Client = await LoginAsAsync("member2@gam3eya.demo", "Demo@12345");

        var createResponse = await member1Client.PostIdempotentJsonAsync("/api/v1/wallet/top-up", new
        {
            Amount = 50,
            Method = "MobileWallet",
        });
        createResponse.StatusCode.Should().Be(HttpStatusCode.OK);

        var created = (await createResponse.Content.ReadAsync<ApiResponse<WalletTopUpInitiationResponse>>())!.Data!;

        // The owner can read their own top-up.
        var ownerReadResponse = await member1Client.GetAsync($"/api/v1/wallet/top-up/{created.TransactionId}");
        ownerReadResponse.StatusCode.Should().Be(HttpStatusCode.OK);

        // A different member reading the exact same id must see a 404, not
        // the transaction's data and not a 403 (a 403 would still confirm
        // the id exists at all - see GroupAuthorizationGuard's own
        // 404-not-403 convention, applied consistently here too).
        var otherMemberReadResponse = await member2Client.GetAsync($"/api/v1/wallet/top-up/{created.TransactionId}");
        otherMemberReadResponse.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task An_unauthenticated_request_to_a_protected_wallet_endpoint_is_rejected()
    {
        using var anonymousClient = _factory.CreateTestClient();

        var response = await anonymousClient.GetAsync("/api/v1/wallet");

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }
}
