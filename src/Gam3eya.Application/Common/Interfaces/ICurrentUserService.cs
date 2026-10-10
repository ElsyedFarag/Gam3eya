namespace Gam3eya.Application.Common.Interfaces;

/// <summary>
/// Exposes the identity of the currently authenticated request inside
/// Application-layer handlers, which have no direct access to HttpContext.
/// </summary>
public interface ICurrentUserService
{
    Guid? UserId { get; }

    IReadOnlyList<string> Roles { get; }

    string? IpAddress { get; }

    string? UserAgent { get; }

    bool IsInRole(string role);
}
