using Gam3eya.Application.Common.Interfaces;
using Gam3eya.Application.Features.Notifications.Common;
using Gam3eya.Contracts.Constants;
using Gam3eya.Domain.Entities;
using Gam3eya.Domain.Enums;
using Microsoft.AspNetCore.Identity;

namespace Gam3eya.Application.Features.Support.Common;

public static class SupportHelpers
{
    public const int MaxMessagesPerTicket = 200;

    public const int MaxActiveTicketsPerUser = 10;

    public static string FullName(ApplicationUser user) => $"{user.FirstName} {user.LastName}".Trim();

    /// <summary>Every active SuperAdmin/Admin - who "support staff" means in this app.</summary>
    public static async Task<IReadOnlyList<ApplicationUser>> GetActiveStaffAsync(
        UserManager<ApplicationUser> userManager)
    {
        var admins = await userManager.GetUsersInRoleAsync(Roles.Admin);
        var superAdmins = await userManager.GetUsersInRoleAsync(Roles.SuperAdmin);

        return admins.Concat(superAdmins)
            .Where(u => u.IsActive)
            .GroupBy(u => u.Id)
            .Select(g => g.First())
            .ToList();
    }

    public static Task NotifyAsync(
        IUnitOfWork unitOfWork,
        Guid userId,
        string title,
        string message,
        CancellationToken cancellationToken) =>
        NotificationDispatcher.NotifyAsync(
            unitOfWork, userId, title, message, NotificationType.Support, cancellationToken);
}
