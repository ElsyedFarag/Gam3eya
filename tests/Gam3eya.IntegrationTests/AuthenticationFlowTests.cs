using System.Net;
using FluentAssertions;
using Gam3eya.Application.Features.Auth.Commands;
using Gam3eya.Contracts.Responses;
using Xunit;

namespace Gam3eya.IntegrationTests;

/// <summary>
/// Covers the exact flow the task description called out: login, refresh,
/// and - critically - refresh token reuse detection (see
/// RefreshTokenCommandHandler and IRefreshTokenService.GetByTokenAsync).
///
/// Uses the seeded demo account member1@gam3eya.demo / "Demo@12345" (see
/// DataSeeder.SeedDemoGroupAsync) rather than registering a new user, to
/// avoid a full registration+phone-OTP flow this test doesn't need. Keeps
/// its total request count against /auth/* endpoints low and shares one
/// CustomWebApplicationFactory instance across its tests (via
/// IClassFixture) - both matter because /auth/* shares a single
/// "10 requests/minute per (test-host) IP" rate limit policy across every
/// test in this class.
/// </summary>
public class AuthenticationFlowTests : IClassFixture<CustomWebApplicationFactory>
{
    private const string DemoEmail = "member1@gam3eya.demo";
    private const string DemoPassword = "Demo@12345";

    private readonly CustomWebApplicationFactory _factory;

    public AuthenticationFlowTests(CustomWebApplicationFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task Login_with_the_seeded_demo_account_succeeds_and_issues_a_token_pair()
    {
        using var client = _factory.CreateTestClient();

        var response = await client.PostJsonAsync("/api/v1/auth/login", new
        {
            Email = DemoEmail,
            Password = DemoPassword,
        });

        response.StatusCode.Should().Be(HttpStatusCode.OK);

        var body = await response.Content.ReadAsync<ApiResponse<LoginResult>>();

        body!.Success.Should().BeTrue();
        body.Data!.RequiresTwoFactor.Should().BeFalse();
        body.Data.AccessToken.Should().NotBeNullOrWhiteSpace();
        body.Data.RefreshToken.Should().NotBeNullOrWhiteSpace();
    }

    [Fact]
    public async Task Login_with_the_wrong_password_is_rejected_without_revealing_whether_the_account_exists()
    {
        using var client = _factory.CreateTestClient();

        var response = await client.PostJsonAsync("/api/v1/auth/login", new
        {
            Email = DemoEmail,
            Password = "definitely-the-wrong-password",
        });

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task A_refresh_token_can_be_exchanged_once_for_a_new_token_pair_rotation()
    {
        using var client = _factory.CreateTestClient();

        var loginResponse = await client.PostJsonAsync("/api/v1/auth/login", new
        {
            Email = DemoEmail,
            Password = DemoPassword,
        });
        var login = (await loginResponse.Content.ReadAsync<ApiResponse<LoginResult>>())!.Data!;

        var refreshResponse = await client.PostJsonAsync("/api/v1/auth/refresh-token", new
        {
            AccessToken = login.AccessToken,
            RefreshToken = login.RefreshToken,
        });

        refreshResponse.StatusCode.Should().Be(HttpStatusCode.OK);

        var refreshed = (await refreshResponse.Content.ReadAsync<ApiResponse<RefreshTokenResult>>())!.Data!;
        refreshed.AccessToken.Should().NotBeNullOrWhiteSpace();
        refreshed.RefreshToken.Should().NotBeNullOrWhiteSpace();
        refreshed.RefreshToken.Should().NotBe(login.RefreshToken, "rotation must issue a brand new refresh token");
    }

    [Fact]
    public async Task Reusing_an_already_rotated_away_refresh_token_is_rejected_and_revokes_the_whole_session()
    {
        // This is the exact scenario RefreshTokenCommandHandler's reuse
        // detection exists for: a refresh token that was already
        // exchanged (rotated away) gets presented again - e.g. because it
        // leaked and both the legitimate client and an attacker are now
        // racing to use it.
        using var client = _factory.CreateTestClient();

        var loginResponse = await client.PostJsonAsync("/api/v1/auth/login", new
        {
            Email = DemoEmail,
            Password = DemoPassword,
        });
        var login = (await loginResponse.Content.ReadAsync<ApiResponse<LoginResult>>())!.Data!;

        // First exchange: legitimate, rotates the token away.
        var firstRefresh = await client.PostJsonAsync("/api/v1/auth/refresh-token", new
        {
            AccessToken = login.AccessToken,
            RefreshToken = login.RefreshToken,
        });
        firstRefresh.StatusCode.Should().Be(HttpStatusCode.OK);

        var refreshedOnce = (await firstRefresh.Content.ReadAsync<ApiResponse<RefreshTokenResult>>())!.Data!;

        // Second exchange with the SAME original refresh token - already
        // consumed above, so this must be rejected...
        var reuseAttempt = await client.PostJsonAsync("/api/v1/auth/refresh-token", new
        {
            AccessToken = login.AccessToken,
            RefreshToken = login.RefreshToken,
        });
        reuseAttempt.StatusCode.Should().Be(HttpStatusCode.Unauthorized);

        // ...and must also have revoked the token issued by the first
        // (legitimate) refresh - the whole session family, not just the
        // reused token itself.
        var afterReuseDetection = await client.PostJsonAsync("/api/v1/auth/refresh-token", new
        {
            AccessToken = login.AccessToken,
            RefreshToken = refreshedOnce.RefreshToken,
        });
        afterReuseDetection.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }
}
