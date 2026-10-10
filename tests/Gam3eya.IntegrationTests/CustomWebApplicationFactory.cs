using Gam3eya.Application.Common.Interfaces;
using Gam3eya.Infrastructure.Persistence;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;

namespace Gam3eya.IntegrationTests;

/// <summary>
/// Boots the real Gam3eya.API host - real routing, [Authorize], model
/// binding, FluentValidation, ExceptionHandlingMiddleware, real MediatR
/// handlers - with three things swapped out so it runs standalone, with no
/// real database, no real secrets, and no background noise:
///
/// 1. Gam3eyaDbContext is repointed at EF Core's InMemory provider instead
///    of SQL Server. A fresh, uniquely-named database per factory instance
///    (see <see cref="_databaseName"/>) means tests in different classes
///    never see each other's data; tests within the same class (sharing one
///    <see cref="IClassFixture{TFixture}"/> instance, the normal xUnit
///    pattern) share one database and one seeded set of demo users, which
///    is intentional and mirrors how a real environment behaves.
///
/// 2. JwtSettings:SecretKey and Paymob:HmacSecret are given known
///    (non-secret, test-only) values via configuration - Program.cs's
///    Application.AddPersistence still eagerly reads
///    ConnectionStrings:DefaultConnection at service-registration time
///    (throwing if it's missing, before this factory gets a chance to
///    swap the DbContext itself), so a syntactically valid placeholder
///    value must exist even though it's never actually connected to.
///
/// 3. Every background *BackgroundService (HostedService) is removed -
///    none of them need to run for an API-level test, and leaving them
///    running would mean real timers ticking, real logging, and - for
///    StaleGatewayTransactionsBackgroundService specifically - a real
///    outbound HTTP attempt to Paymob if the test data ever contains a
///    pending gateway transaction old enough to sweep.
///
/// DataSeeder still runs exactly as it does in Development (Testing
/// environment gets seedDemoData: true - see Program.cs), so the demo
/// users (member1@gam3eya.demo / "Demo@12345", etc.) and roles/SuperAdmin
/// exist in every test that uses this factory.
/// </summary>
public class CustomWebApplicationFactory : WebApplicationFactory<Program>
{
    private readonly string _databaseName = $"Gam3eyaTests_{Guid.NewGuid()}";

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");

        builder.ConfigureAppConfiguration((_, config) =>
        {
            config.AddInMemoryCollection(new Dictionary<string, string?>
            {
                // Never connected to (see this class's doc comment,
                // point 2) - only needs to be present and non-empty so
                // AddPersistence's eager read doesn't throw before this
                // factory's ConfigureTestServices below gets to run.
                ["ConnectionStrings:DefaultConnection"] =
                    "Server=(unused-in-tests);Database=Gam3eyaIntegrationTests;Trusted_Connection=True;",

                // A fixed, obviously-not-real test key - long enough for
                // HS256 (32+ bytes). Every test run uses the same value,
                // so a token issued by one request in a test is valid for
                // a later request in the same test.
                ["JwtSettings:SecretKey"] =
                    "integration-tests-only-not-a-real-secret-0123456789ABCDEF",
                ["JwtSettings:Issuer"] = "Gam3eya.IntegrationTests",
                ["JwtSettings:Audience"] = "Gam3eya.IntegrationTests.Client",

                // Used by WebhookHmacTests to compute a *valid* signature
                // for the "accepted" case, and left un-matched for the
                // "rejected" case by simply not using this value.
                ["Paymob:HmacSecret"] = "integration-tests-hmac-secret",
                ["Paymob:ApiKey"] = "integration-tests-fake-api-key",
                ["Paymob:IntegrationId"] = "1",
                ["Paymob:WalletIntegrationId"] = "2",
                ["Paymob:KioskIntegrationId"] = "3",

                // DataSeeder skips the SuperAdmin account entirely while no
                // password is configured (deliberately - no hardcoded
                // default). Money-path tests need an admin to review
                // withdrawals, so give the in-memory test host one. Test-only
                // value; the in-memory database never outlives the run.
                ["SuperAdmin:Email"] = "superadmin@gam3eya.com",
                ["SuperAdmin:Password"] = "Integration#Tests1Aa",
            });
        });

        builder.ConfigureTestServices(services =>
        {
            var dbContextDescriptor = services.SingleOrDefault(
                d => d.ServiceType == typeof(DbContextOptions<Gam3eyaDbContext>));
            if (dbContextDescriptor is not null)
            {
                services.Remove(dbContextDescriptor);
            }

            services.AddDbContext<Gam3eyaDbContext>(options =>
                options.UseInMemoryDatabase(_databaseName));

            // See this class's doc comment, point 3.
            services.RemoveAll<IHostedService>();

            // No real SMTP in tests: a recording fake, reachable from a test as
            // factory.Services.GetRequiredService<FakeEmailService>().
            services.RemoveAll<IEmailService>();
            services.AddSingleton<FakeEmailService>();
            services.AddSingleton<IEmailService>(sp => sp.GetRequiredService<FakeEmailService>());
        });
    }

    /// <summary>Convenience for tests that just need a plain client with no cookie/redirect surprises.</summary>
    public HttpClient CreateTestClient() => CreateClient(new WebApplicationFactoryClientOptions
    {
        AllowAutoRedirect = false,
    });
}
