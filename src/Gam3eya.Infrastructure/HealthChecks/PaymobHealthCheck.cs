using Gam3eya.Contracts.Options;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Http;
using Microsoft.Extensions.Options;

namespace Gam3eya.Infrastructure.HealthChecks;

/// <summary>
/// Reports whether Paymob's own base host is reachable at all - a plain
/// network-level check, not a real API call (see below for why), so it
/// carries no risk of consuming API quota, needing the real secret key at
/// idle-probe time, or having any side effect on a real payment.
///
/// Tagged "diagnostics", not "ready" - deliberately never wired into
/// /health/ready (see Program.cs's mapping). A member being unable to log
/// in or view their own wallet has nothing to do with whether Paymob is up
/// right now, so a Paymob outage must never make a load balancer/orchestrator
/// stop routing all traffic to a perfectly healthy instance. This exists
/// purely for a human checking /health/paymob while investigating a
/// payments-specific report, as the task asked for ("Paymob اختياري").
///
/// Paymob doesn't document a lightweight unauthenticated "ping"/health
/// endpoint, so rather than guessing at one (or spending a real
/// auth-token call, which does count against Paymob's own API and needs
/// the live secret key even for this idle check), this simply requests
/// the configured base URL itself and treats *any* HTTP response - even
/// a 404 - as proof the host is reachable and answering; only a timeout
/// or connection failure is reported Unhealthy.
/// </summary>
public class PaymobHealthCheck : IHealthCheck
{
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly PaymobOptions _options;

    public PaymobHealthCheck(IHttpClientFactory httpClientFactory, IOptions<PaymobOptions> options)
    {
        _httpClientFactory = httpClientFactory;
        _options = options.Value;
    }

    public async Task<HealthCheckResult> CheckHealthAsync(
        HealthCheckContext context,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(_options.BaseUrl))
        {
            return HealthCheckResult.Unhealthy("Paymob:BaseUrl is not configured.");
        }

        try
        {
            using var client = _httpClientFactory.CreateClient();
            client.Timeout = TimeSpan.FromSeconds(5);

            using var response = await client.GetAsync(_options.BaseUrl, cancellationToken);

            // Any HTTP response at all - including a 404 for a path that
            // isn't a real page - means the host is up and answering.
            return HealthCheckResult.Healthy($"Paymob host responded with HTTP {(int)response.StatusCode}.");
        }
        catch (Exception ex)
        {
            // Swallowed, not rethrown - same reasoning as DatabaseHealthCheck:
            // a clean Unhealthy result, not a 500 or a leaked exception detail.
            return HealthCheckResult.Unhealthy("Could not reach Paymob's base host.", ex);
        }
    }
}
