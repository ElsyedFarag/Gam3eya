using System.Net;
using FluentAssertions;
using Gam3eya.Contracts.Responses;
using Xunit;

namespace Gam3eya.IntegrationTests;

/// <summary>
/// Confirms FluentValidation's ValidationBehaviour actually runs for real
/// requests through the real pipeline (not just in a handler-level unit
/// test) and that ExceptionHandlingMiddleware turns a validation failure
/// into a clean 400 ApiResponse - never a raw 500 or a leaked exception
/// message.
/// </summary>
public class ValidationTests : IClassFixture<CustomWebApplicationFactory>
{
    private readonly CustomWebApplicationFactory _factory;

    public ValidationTests(CustomWebApplicationFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task Login_with_a_malformed_email_returns_400_not_500()
    {
        using var client = _factory.CreateTestClient();

        var response = await client.PostJsonAsync("/api/v1/auth/login", new
        {
            Email = "not-an-email-address",
            Password = "whatever-Really-Doesnt-Matter1",
        });

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);

        var body = await response.Content.ReadAsync<ApiResponse<object>>();
        body!.Success.Should().BeFalse();
    }

    [Fact]
    public async Task Login_with_an_empty_body_returns_400_not_500()
    {
        using var client = _factory.CreateTestClient();

        var response = await client.PostJsonAsync("/api/v1/auth/login", new { });

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task A_wallet_top_up_of_zero_is_rejected_with_a_clear_message_not_a_generic_error()
    {
        using var client = _factory.CreateTestClient();

        var loginResponse = await client.PostJsonAsync("/api/v1/auth/login", new
        {
            Email = "member1@gam3eya.demo",
            Password = "Demo@12345",
        });
        var login = (await loginResponse.Content.ReadAsync<ApiResponse<Gam3eya.Application.Features.Auth.Commands.LoginResult>>())!.Data!;
        client.DefaultRequestHeaders.Authorization =
            new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", login.AccessToken);

        var response = await client.PostIdempotentJsonAsync("/api/v1/wallet/top-up", new
        {
            Amount = 0,
            Method = "MobileWallet",
        });

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);

        var body = await response.Content.ReadAsync<ApiResponse<object>>();
        body!.Errors.Should().NotBeNullOrEmpty();
    }
}
