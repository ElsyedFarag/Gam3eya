using Gam3eya.Infrastructure.Persistence;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace Gam3eya.Infrastructure.HealthChecks;

/// <summary>
/// Reports "ready" only when the API can actually reach SQL Server -
/// tagged <c>"ready"</c> (see Program.cs's <c>/health/ready</c> mapping)
/// rather than <c>"live"</c>, since a down database means this instance
/// shouldn't receive traffic yet but the process itself is fine and
/// shouldn't be killed/restarted for it (that's what liveness would
/// imply). Deliberately a plain <see cref="Database.CanConnectAsync"/>
/// check rather than pulling in a generic third-party SQL Server
/// health-check package for something this small - consistent with the
/// project's general preference for hand-rolled code over an extra
/// dependency (see e.g. ClosedXML over EPPlus in Directory.Packages.props).
/// </summary>
public class DatabaseHealthCheck : IHealthCheck
{
    private readonly Gam3eyaDbContext _dbContext;

    public DatabaseHealthCheck(Gam3eyaDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task<HealthCheckResult> CheckHealthAsync(
        HealthCheckContext context,
        CancellationToken cancellationToken = default)
    {
        try
        {
            return await _dbContext.Database.CanConnectAsync(cancellationToken)
                ? HealthCheckResult.Healthy("Database connection succeeded.")
                : HealthCheckResult.Unhealthy("Database connection failed.");
        }
        catch (Exception ex)
        {
            // Swallowed deliberately, not rethrown - a health check that
            // throws produces a 500 from the health-check middleware
            // instead of the clean "Unhealthy" JSON body monitoring tools
            // expect, and the exception detail (which can include the
            // connection string's server name) has no business in a
            // response an unauthenticated load balancer probe can read.
            return HealthCheckResult.Unhealthy("Database connection threw an exception.", ex);
        }
    }
}
