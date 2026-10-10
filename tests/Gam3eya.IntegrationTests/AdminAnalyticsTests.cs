using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using FluentAssertions;
using Gam3eya.Application.Features.Auth.Commands;
using Gam3eya.Contracts.Responses;
using Xunit;

namespace Gam3eya.IntegrationTests;

/// <summary>Admin analytics: admin-only, well-formed, and internally consistent on the seeded demo data.</summary>
public class AdminAnalyticsTests : IClassFixture<CustomWebApplicationFactory>
{
    private readonly CustomWebApplicationFactory _factory;

    public AdminAnalyticsTests(CustomWebApplicationFactory factory)
    {
        _factory = factory;
    }

    private async Task<HttpClient> LoginAsync(string email, string password)
    {
        var client = _factory.CreateTestClient();
        var response = await client.PostJsonAsync("/api/v1/auth/login", new { Email = email, Password = password });
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var login = (await response.Content.ReadAsync<ApiResponse<LoginResult>>())!.Data!;
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", login.AccessToken);
        return client;
    }

    [Fact]
    public async Task Analytics_is_admin_only_and_validates_the_month_range()
    {
        using var member = await LoginAsync("member1@gam3eya.demo", "Demo@12345");
        (await member.GetAsync("/api/v1/admin/analytics")).StatusCode.Should().Be(HttpStatusCode.Forbidden);

        using var admin = await LoginAsync("superadmin@gam3eya.com", "Integration#Tests1Aa");
        (await admin.GetAsync("/api/v1/admin/analytics?months=0")).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await admin.GetAsync("/api/v1/admin/analytics?months=25")).StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Analytics_returns_one_row_per_month_and_consistent_collection_figures()
    {
        using var admin = await LoginAsync("superadmin@gam3eya.com", "Integration#Tests1Aa");

        var response = await admin.GetAsync("/api/v1/admin/analytics?months=6");

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var data = json.RootElement.GetProperty("data");

        var growth = data.GetProperty("growth").EnumerateArray().ToList();
        var churn = data.GetProperty("churn").EnumerateArray().ToList();
        growth.Should().HaveCount(6);
        churn.Should().HaveCount(6);

        // Same consecutive months, oldest first, ending with the current month.
        var months = growth.Select(g => g.GetProperty("month").GetString()!).ToList();
        months.Should().BeInAscendingOrder();
        months.Last().Should().Be(DateTime.UtcNow.ToString("yyyy-MM"));
        churn.Select(c => c.GetProperty("month").GetString()).Should().Equal(months);

        // The seed creates users/groups "now", so the current month must show them.
        growth.Last().GetProperty("newUsers").GetInt32().Should().BeGreaterThan(0);

        foreach (var c in churn)
        {
            var rate = c.GetProperty("churnRate").GetDecimal();
            rate.Should().BeInRange(0m, 1m + 0.0001m);
            c.GetProperty("canceled").GetInt32().Should().BeGreaterThanOrEqualTo(0);
        }

        foreach (var g in data.GetProperty("groupPerformance").EnumerateArray())
        {
            var due = g.GetProperty("dueSoFar").GetDecimal();
            var collected = g.GetProperty("collected").GetDecimal();
            var overdue = g.GetProperty("overdue").GetDecimal();

            g.GetProperty("collectionRate").GetDecimal().Should().BeInRange(0m, 1m);
            overdue.Should().BeGreaterThanOrEqualTo(0m);
            (collected + overdue).Should().Be(due, "what was collected plus what is overdue is exactly what fell due");
        }

        // Worst collectors are listed first.
        var rates = data.GetProperty("groupPerformance").EnumerateArray()
            .Select(g => g.GetProperty("collectionRate").GetDecimal()).ToList();
        rates.Should().BeInAscendingOrder();
    }
}
