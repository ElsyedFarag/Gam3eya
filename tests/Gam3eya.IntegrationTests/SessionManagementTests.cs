using System.Net;
using System.Net.Http.Headers;
using FluentAssertions;
using Gam3eya.Application.Features.Auth.Commands;
using Gam3eya.Application.Features.Auth.Queries;
using Gam3eya.Contracts.Responses;
using Xunit;

namespace Gam3eya.IntegrationTests;

/// <summary>Active-sessions list: one row per device, revoke one, revoke the rest.</summary>
public class SessionManagementTests : IClassFixture<CustomWebApplicationFactory>
{
    private const string Email = "member3@gam3eya.demo";
    private const string Password = "Demo@12345";

    private readonly CustomWebApplicationFactory _factory;

    public SessionManagementTests(CustomWebApplicationFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task A_user_can_list_flag_and_revoke_their_own_device_sessions()
    {
        using var phone = _factory.CreateTestClient();
        phone.DefaultRequestHeaders.UserAgent.ParseAdd("Mozilla/5.0 (iPhone; CPU iPhone OS 17_0 like Mac OS X) Safari/604.1");
        var phoneLogin = await LoginAsync(phone);

        using var laptop = _factory.CreateTestClient();
        laptop.DefaultRequestHeaders.UserAgent.ParseAdd("Mozilla/5.0 (Windows NT 10.0) Chrome/120.0 Safari/537.36");
        var laptopLogin = await LoginAsync(laptop);
        laptop.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", laptopLogin.AccessToken);

        // --- list: two devices, the laptop flagged as current -----------------
        var sessions = await ListAsync(laptop, laptopLogin.RefreshToken!);
        sessions.Should().HaveCount(2);
        sessions.Single(s => s.IsCurrent).DeviceLabel.Should().Contain("Windows");
        var phoneSession = sessions.Single(s => !s.IsCurrent);
        phoneSession.DeviceLabel.Should().Contain("iPhone");

        // --- revoke the phone; its refresh token must stop working -----------
        var revoke = await laptop.DeleteAsync($"/api/v1/auth/sessions/{phoneSession.Id}");
        revoke.StatusCode.Should().Be(HttpStatusCode.OK);

        var refreshAfterRevoke = await phone.PostJsonAsync("/api/v1/auth/refresh-token", new
        {
            AccessToken = phoneLogin.AccessToken,
            RefreshToken = phoneLogin.RefreshToken,
        });
        refreshAfterRevoke.StatusCode.Should().Be(HttpStatusCode.Unauthorized);

        (await ListAsync(laptop, laptopLogin.RefreshToken!)).Should().ContainSingle();

        // --- unknown / someone else's id is a plain 404 ------------------------
        var missing = await laptop.DeleteAsync($"/api/v1/auth/sessions/{Guid.NewGuid()}");
        missing.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    private static async Task<IReadOnlyList<SessionDto>> ListAsync(HttpClient client, string refreshToken)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/v1/auth/sessions");
        request.Headers.Add("X-Refresh-Token", refreshToken);
        var response = await client.SendAsync(request);
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        return (await response.Content.ReadAsync<ApiResponse<List<SessionDto>>>())!.Data!;
    }

    private static async Task<LoginResult> LoginAsync(HttpClient client)
    {
        var response = await client.PostJsonAsync("/api/v1/auth/login", new { Email, Password });
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        return (await response.Content.ReadAsync<ApiResponse<LoginResult>>())!.Data!;
    }
}
