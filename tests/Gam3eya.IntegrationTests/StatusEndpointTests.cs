using System.Net;
using System.Text.Json;
using FluentAssertions;
using Xunit;

namespace Gam3eya.IntegrationTests;

/// <summary>The public status endpoint: reachable without login, and never leaks internals.</summary>
public class StatusEndpointTests : IClassFixture<CustomWebApplicationFactory>
{
    private readonly CustomWebApplicationFactory _factory;

    public StatusEndpointTests(CustomWebApplicationFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task Status_is_public_and_reports_the_three_components_with_coarse_states_only()
    {
        using var client = _factory.CreateTestClient(); // deliberately NOT logged in

        var response = await client.GetAsync("/api/v1/status");

        response.StatusCode.Should().Be(HttpStatusCode.OK, "a status page must answer even when nobody can log in");

        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var data = json.RootElement.GetProperty("data");

        data.GetProperty("overall").GetString().Should().BeOneOf("operational", "degraded", "outage");
        var components = data.GetProperty("components").EnumerateArray().ToList();
        components.Select(c => c.GetProperty("id").GetString())
            .Should().BeEquivalentTo(new[] { "api", "database", "payments" });
        components.Should().OnlyContain(c =>
            new[] { "operational", "degraded", "outage" }.Contains(c.GetProperty("status").GetString()!));
    }

    [Fact]
    public async Task Status_does_not_expose_health_check_internals()
    {
        using var client = _factory.CreateTestClient();

        var body = await (await client.GetAsync("/api/v1/status")).Content.ReadAsStringAsync();

        // Health-check details (exception text, durations, descriptions, data)
        // must never reach an anonymous caller.
        foreach (var leak in new[] { "exception", "duration", "description", "entries", "Exception", "Server=" })
        {
            body.Should().NotContain(leak);
        }
    }
}
