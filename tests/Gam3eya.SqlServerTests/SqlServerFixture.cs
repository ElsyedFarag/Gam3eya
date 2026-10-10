using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Testcontainers.MsSql;
using Xunit;

namespace Gam3eya.SqlServerTests;

/// <summary>
/// One SQL Server container per test class. The API runs in the "Testing"
/// environment exactly like the in-memory suite (demo users seeded, schema
/// created with EnsureCreated, background workers removed) - the only
/// difference is that ConnectionStrings:DefaultConnection points at the
/// container, so the app's own SQL Server registration is used untouched and
/// RowVersion / locking behave like production.
/// </summary>
public sealed class SqlServerFixture : IAsyncLifetime
{
    // Built inside InitializeAsync, not in a field initializer: Build() itself throws when no
    // Docker endpoint can be resolved, which would defeat the "skip when no Docker" behaviour.
    private MsSqlContainer? _container;

    public Factory App { get; private set; } = null!;

    public async Task InitializeAsync()
    {
        // xUnit builds class fixtures even when every test in the class is skipped, so
        // without this a machine with no Docker would FAIL here instead of skipping.
        if (DockerGate.ShouldSkip) return;

#pragma warning disable CS0618 // parameterless builder ctor is marked obsolete in newer Testcontainers; WithImage is the supported way to pin the image.
        _container = new MsSqlBuilder()
            .WithImage("mcr.microsoft.com/mssql/server:2022-latest")
            .Build();
#pragma warning restore CS0618

        await _container.StartAsync();
        App = new Factory(_container.GetConnectionString());
        // Forces host start-up (EnsureCreated + seeding) now, so a startup failure
        // is reported once, here, instead of as a confusing error inside every test.
        _ = App.Server;
    }

    public async Task DisposeAsync()
    {
        if (DockerGate.ShouldSkip) return;

        if (App is not null) await App.DisposeAsync();
        if (_container is not null) await _container.DisposeAsync();
    }

    public sealed class Factory : WebApplicationFactory<Program>
    {
        private readonly string _connectionString;

        public Factory(string connectionString) => _connectionString = connectionString;

        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.UseEnvironment("Testing");

            builder.ConfigureAppConfiguration((_, config) =>
            {
                config.AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["ConnectionStrings:DefaultConnection"] = _connectionString,
                    ["JwtSettings:SecretKey"] = "integration-tests-only-not-a-real-secret-0123456789ABCDEF",
                    ["JwtSettings:Issuer"] = "Gam3eya.IntegrationTests",
                    ["JwtSettings:Audience"] = "Gam3eya.IntegrationTests.Client",
                    ["Paymob:HmacSecret"] = "integration-tests-hmac-secret",
                    ["Paymob:ApiKey"] = "integration-tests-fake-api-key",
                    ["Paymob:IntegrationId"] = "1",
                    ["Paymob:WalletIntegrationId"] = "2",
                    ["Paymob:KioskIntegrationId"] = "3",
                    ["SuperAdmin:Email"] = "superadmin@gam3eya.com",
                    ["SuperAdmin:Password"] = "Integration#Tests1Aa",
                });
            });

            builder.ConfigureTestServices(services => services.RemoveAll<IHostedService>());
        }

        public HttpClient CreateTestClient() => CreateClient(new WebApplicationFactoryClientOptions
        {
            AllowAutoRedirect = false,
        });
    }
}
