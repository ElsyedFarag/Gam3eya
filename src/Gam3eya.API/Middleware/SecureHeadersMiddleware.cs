namespace Gam3eya.API.Middleware;

/// <summary>
/// Adds the handful of security-relevant response headers an API should
/// send regardless of framework defaults: stop browsers guessing content
/// types, stop the API being framed, and keep referrers from leaking full
/// URLs (which may contain tokens in query strings) to third parties. No
/// Content-Security-Policy here on purpose - a strict CSP is meaningful
/// for HTML-serving apps, but this is a JSON/PDF API consumed by Swagger
/// UI and separate frontends, so a wrong CSP would just break Swagger UI
/// without adding real protection.
/// </summary>
public class SecureHeadersMiddleware
{
    private readonly RequestDelegate _next;

    public SecureHeadersMiddleware(RequestDelegate next)
    {
        _next = next;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        context.Response.OnStarting(() =>
        {
            var headers = context.Response.Headers;

            headers["X-Content-Type-Options"] = "nosniff";
            headers["X-Frame-Options"] = "DENY";
            headers["Referrer-Policy"] = "no-referrer";
            headers["Permissions-Policy"] = "camera=(), microphone=(), geolocation=()";

            return Task.CompletedTask;
        });

        await _next(context);
    }
}
