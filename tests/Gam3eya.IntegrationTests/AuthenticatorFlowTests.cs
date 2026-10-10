using System.Net;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using FluentAssertions;
using Gam3eya.Application.Features.Auth.Commands;
using Gam3eya.Contracts.Responses;
using Xunit;

namespace Gam3eya.IntegrationTests;

/// <summary>
/// End-to-end TOTP flow: enable the authenticator on the seeded demo
/// account, then prove login now demands a code from the app (never an
/// SMS), rejects bad codes, accepts a good one, and accepts each recovery
/// code exactly once. One test method on purpose - /auth/* shares a
/// 10-requests/minute rate limit per test host and this flow needs ~8.
/// </summary>
public class AuthenticatorFlowTests : IClassFixture<CustomWebApplicationFactory>
{
    private const string Email = "member2@gam3eya.demo";
    private const string Password = "Demo@12345";

    private readonly CustomWebApplicationFactory _factory;

    public AuthenticatorFlowTests(CustomWebApplicationFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task Enabling_the_authenticator_makes_login_require_a_totp_or_a_one_time_recovery_code()
    {
        // --- enable ----------------------------------------------------
        using var client = _factory.CreateTestClient();
        var login = await LoginAsync(client);
        login.RequiresTwoFactor.Should().BeFalse();
        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", login.AccessToken);

        var setupResponse = await client.PostJsonAsync(
            "/api/v1/auth/2fa/authenticator/setup", new { Password });
        setupResponse.StatusCode.Should().Be(HttpStatusCode.OK);
        var setup = (await setupResponse.Content.ReadAsync<ApiResponse<SetupAuthenticatorResult>>())!.Data!;
        setup.OtpAuthUri.Should().StartWith("otpauth://totp/");

        var confirmResponse = await client.PostJsonAsync(
            "/api/v1/auth/2fa/authenticator/confirm",
            new { Code = Totp.Compute(setup.SharedKey) });
        confirmResponse.StatusCode.Should().Be(HttpStatusCode.OK);
        var codes = (await confirmResponse.Content.ReadAsync<ApiResponse<RecoveryCodesResult>>())!
            .Data!.RecoveryCodes;
        codes.Should().HaveCount(10);

        // --- login now needs the second factor ---------------------------
        using var fresh = _factory.CreateTestClient();
        var challenge = await LoginAsync(fresh);
        challenge.RequiresTwoFactor.Should().BeTrue();
        challenge.TwoFactorMethod.Should().Be("Authenticator");
        challenge.AccessToken.Should().BeNull("no session may be issued before the second factor");
        challenge.ChallengeToken.Should().NotBeNullOrWhiteSpace();

        var wrong = await fresh.PostJsonAsync("/api/v1/auth/2fa/verify",
            new { challenge.ChallengeToken, Code = "000000" });
        wrong.StatusCode.Should().Be(HttpStatusCode.Unauthorized);

        var good = await fresh.PostJsonAsync("/api/v1/auth/2fa/verify",
            new { challenge.ChallengeToken, Code = Totp.Compute(setup.SharedKey) });
        good.StatusCode.Should().Be(HttpStatusCode.OK);
        var session = (await good.Content.ReadAsync<ApiResponse<LoginResult>>())!.Data!;
        session.AccessToken.Should().NotBeNullOrWhiteSpace();

        // --- recovery code works once ---------------------------------------
        var second = await LoginAsync(fresh);
        var first = await fresh.PostJsonAsync("/api/v1/auth/2fa/verify",
            new { second.ChallengeToken, Code = codes[0] });
        first.StatusCode.Should().Be(HttpStatusCode.OK);

        var third = await LoginAsync(fresh);
        var reuse = await fresh.PostJsonAsync("/api/v1/auth/2fa/verify",
            new { third.ChallengeToken, Code = codes[0] });
        reuse.StatusCode.Should().Be(HttpStatusCode.Unauthorized, "a recovery code is single-use");
    }

    private static async Task<LoginResult> LoginAsync(HttpClient client)
    {
        var response = await client.PostJsonAsync("/api/v1/auth/login", new { Email, Password });
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        return (await response.Content.ReadAsync<ApiResponse<LoginResult>>())!.Data!;
    }

    /// <summary>Minimal RFC 6238 (SHA-1, 30 s, 6 digits) - what every authenticator app does.</summary>
    private static class Totp
    {
        public static string Compute(string sharedKey)
        {
            var key = Base32Decode(sharedKey.Replace(" ", string.Empty).ToUpperInvariant());
            var step = DateTimeOffset.UtcNow.ToUnixTimeSeconds() / 30;
            var counter = BitConverter.GetBytes(step);
            if (BitConverter.IsLittleEndian) Array.Reverse(counter);

            using var hmac = new HMACSHA1(key);
            var hash = hmac.ComputeHash(counter);
            var offset = hash[^1] & 0x0F;
            var binary = ((hash[offset] & 0x7F) << 24)
                         | (hash[offset + 1] << 16)
                         | (hash[offset + 2] << 8)
                         | hash[offset + 3];
            return (binary % 1_000_000).ToString("D6");
        }

        private static byte[] Base32Decode(string input)
        {
            const string alphabet = "ABCDEFGHIJKLMNOPQRSTUVWXYZ234567";
            var output = new List<byte>();
            int buffer = 0, bits = 0;
            foreach (var c in input.TrimEnd('='))
            {
                buffer = (buffer << 5) | alphabet.IndexOf(c);
                bits += 5;
                if (bits >= 8)
                {
                    bits -= 8;
                    output.Add((byte)((buffer >> bits) & 0xFF));
                }
            }
            return output.ToArray();
        }
    }
}
