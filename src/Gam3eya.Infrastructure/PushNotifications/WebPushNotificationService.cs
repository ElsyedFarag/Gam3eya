using System.Net;
using System.Text.Json;
using Gam3eya.Application.Common.Interfaces;
using Gam3eya.Contracts.Options;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using WebPush;

namespace Gam3eya.Infrastructure.PushNotifications;

/// <summary>
/// Wraps the WebPush library (RFC 8030/8291/8292 - payload encryption and
/// VAPID signing) - the actual crypto/HTTP details are the library's job,
/// this class only ever translates our own types
/// (endpoint/p256dh/auth/title/body/url) to/from its API and turns a
/// thrown WebPushException into a <see cref="PushSendResult"/>.
///
/// NOTE: written without the ability to compile/test against the real
/// WebPush NuGet package in this sandbox (no NuGet access - see
/// Directory.Packages.props's comment on the WebPush PackageVersion).
/// The shape used here (VapidDetails/PushSubscription/WebPushClient,
/// WebPushException.StatusCode) matches the library's documented API as
/// of this project's target framework, but verify it compiles against
/// whatever version `dotnet restore` actually resolves before deploying.
/// </summary>
public class WebPushNotificationService : IPushNotificationService
{
    private readonly VapidDetails _vapidDetails;
    private readonly WebPushClient _client;
    private readonly ILogger<WebPushNotificationService> _logger;

    public WebPushNotificationService(
        IOptions<VapidSettings> vapidSettings,
        ILogger<WebPushNotificationService> logger)
    {
        var settings = vapidSettings.Value;
        _vapidDetails = new VapidDetails(settings.Subject, settings.PublicKey, settings.PrivateKey);
        _client = new WebPushClient();
        _logger = logger;
    }

    public async Task<PushSendResult> SendAsync(
        string endpoint,
        string p256dh,
        string auth,
        string title,
        string body,
        string? url,
        CancellationToken cancellationToken)
    {
        // VapidSettings not configured yet (fresh install, VAPID keys not
        // generated - see SECRETS.md) - fail every send the same
        // "nothing we can do, don't keep retrying forever" way an
        // expired subscription does, rather than throwing and taking
        // down the whole sweep.
        if (string.IsNullOrWhiteSpace(_vapidDetails.PublicKey) || string.IsNullOrWhiteSpace(_vapidDetails.PrivateKey))
        {
            return new PushSendResult(false, SubscriptionExpired: false, "VAPID keys are not configured.");
        }

        var subscription = new WebPush.PushSubscription(endpoint, p256dh, auth);

        var payload = JsonSerializer.Serialize(new { title, body, url });

        try
        {
            await _client.SendNotificationAsync(subscription, payload, _vapidDetails, cancellationToken);
            return new PushSendResult(true, SubscriptionExpired: false, null);
        }
        catch (WebPushException ex)
        {
            // 404/410 from the browser's push service both mean "this
            // subscription doesn't exist anymore" (uninstalled, storage
            // cleared, permission revoked outside the app) - every other
            // status is treated as transient and left for the sweep's
            // normal retry count instead.
            var expired = ex.StatusCode is HttpStatusCode.Gone or HttpStatusCode.NotFound;

            _logger.LogWarning(
                ex,
                "Web Push send failed ({StatusCode}) for endpoint ending in ...{EndpointSuffix}.",
                ex.StatusCode,
                endpoint.Length > 12 ? endpoint[^12..] : endpoint);

            return new PushSendResult(false, expired, ex.Message);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger.LogError(ex, "Unexpected Web Push failure.");
            return new PushSendResult(false, SubscriptionExpired: false, ex.Message);
        }
    }
}
