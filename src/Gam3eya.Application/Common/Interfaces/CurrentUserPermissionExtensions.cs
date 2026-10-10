using Gam3eya.Contracts.Constants;

namespace Gam3eya.Application.Common.Interfaces;

public static class CurrentUserPermissionExtensions
{
    /// <summary>
    /// True when any of the caller's roles carries <paramref name="permission"/>
    /// (see <see cref="StaffAccess"/>). Back-office handlers use this instead of
    /// "is SuperAdmin or Admin" so that staff roles like Finance or Support get
    /// exactly the screens they were given and nothing else.
    /// </summary>
    public static bool HasPermission(this ICurrentUserService currentUser, string permission) =>
        StaffAccess.Has(currentUser.Roles, permission);
}
