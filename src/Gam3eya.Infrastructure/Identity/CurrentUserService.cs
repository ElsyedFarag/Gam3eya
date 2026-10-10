using System.Security.Claims;
using Gam3eya.Application.Common.Interfaces;
using Microsoft.AspNetCore.Http;

namespace Gam3eya.Infrastructure.Identity;

public class CurrentUserService : ICurrentUserService
{
    private readonly IHttpContextAccessor _httpContextAccessor;

    public CurrentUserService(IHttpContextAccessor httpContextAccessor)
    {
        _httpContextAccessor = httpContextAccessor;
    }

    private ClaimsPrincipal? User => _httpContextAccessor.HttpContext?.User;

    public Guid? UserId
    {
        get
        {
            var value = User?.FindFirstValue(ClaimTypes.NameIdentifier);
            return Guid.TryParse(value, out var id) ? id : null;
        }
    }

    public IReadOnlyList<string> Roles =>
        User?.FindAll(ClaimTypes.Role).Select(c => c.Value).ToList()
        ?? [];

    /// <summary>
    /// Reads only HttpContext.Connection.RemoteIpAddress - never
    /// re-parses X-Forwarded-For (or any other forwarded header)
    /// directly. Program.cs's ForwardedHeadersMiddleware already resolves
    /// RemoteIpAddress correctly (the real client IP if the request came
    /// through a proxy listed in ReverseProxy:TrustedProxies/
    /// TrustedNetworks, the raw TCP peer otherwise) before any handler
    /// ever runs - re-reading the raw header here instead (as this
    /// property used to) discards that trust decision entirely, since
    /// X-Forwarded-For can be set to anything by any caller, proxy or
    /// not. This property feeds every AuditLog IP column across the app
    /// (PaymentAuditLogger, PayoutAuditLogger, MemberAuditLogger,
    /// AuthAuditLogger, RefreshTokenService, IdempotencyService, ...) -
    /// spoofing it here would have spoofed all of them at once.
    /// </summary>
    public string? IpAddress => _httpContextAccessor.HttpContext?.Connection.RemoteIpAddress?.ToString();

    public string? UserAgent =>
        _httpContextAccessor.HttpContext?.Request.Headers.UserAgent.ToString();

    public bool IsInRole(string role) => User?.IsInRole(role) ?? false;
}
