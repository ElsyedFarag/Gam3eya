using Gam3eya.Application.Common.Exceptions;
using Gam3eya.Application.Common.Interfaces;
using Gam3eya.Contracts.Constants;
using Gam3eya.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace Gam3eya.Application.Features.Group.Common
{
    /// <summary>
    /// Centralizes the "is this caller allowed to touch this Group" checks so
    /// every Group handler applies the same authorization layers:
    /// (1) authenticated, (2) global role OR (3) actual group membership with
    /// the right in-group role. Unauthorized reads throw <see cref="NotFoundException"/>
    /// rather than <see cref="ForbiddenException"/> so a non-member cannot use
    /// this endpoint to probe for the existence of a group (IDOR protection).
    /// </summary>
    public static class GroupAuthorizationGuard
    {
        private static readonly GroupMemberRole[] ManagementRoles =
        [
            GroupMemberRole.Owner,
            GroupMemberRole.Manager
        ];

        public static bool IsGlobalAdmin(ICurrentUserService currentUser)
            => currentUser.IsInRole(Roles.SuperAdmin) || currentUser.IsInRole(Roles.Admin);

        public static bool IsSuperAdmin(ICurrentUserService currentUser)
            => currentUser.IsInRole(Roles.SuperAdmin);

        /// <summary>
        /// Throws unless the caller is a global admin or an Owner/Manager
        /// member of the group. Used before mutating a group (update,
        /// activate, pause, resume, complete, cancel, member management,
        /// payouts, invitations, guarantors).
        ///
        /// Distinguishes two very different callers instead of collapsing
        /// them into the same response: a genuine active member (of any
        /// role) already knows the group exists - they can see it in
        /// their own group list - so telling them "not found" is just
        /// confusing; they get a clear 403 explaining they need
        /// Owner/Manager. A caller with no relationship to the group at
        /// all still gets 404, to avoid confirming/denying the group's
        /// existence to an outsider (IDOR protection).
        /// </summary>
        public static async Task EnsureCanManageAsync(
            IUnitOfWork unitOfWork,
            ICurrentUserService currentUser,
            Guid groupId,
            CancellationToken cancellationToken)
        {
            if (IsGlobalAdmin(currentUser))
            {
                return;
            }

            var userId = currentUser.UserId
                ?? throw new UnauthorizedAccessException("Authentication is required.");

            var callerRole = await unitOfWork.Repository<Domain.Entities.GroupMember>()
                .Query()
                .Where(m => m.GroupId == groupId
                            && m.UserId == userId
                            && m.Status == GroupMemberStatus.Active)
                .Select(m => (GroupMemberRole?)m.Role)
                .FirstOrDefaultAsync(cancellationToken);

            if (callerRole is not null && ManagementRoles.Contains(callerRole.Value))
            {
                return;
            }

            if (callerRole is not null)
            {
                throw new ForbiddenException(
                    "هذا الإجراء متاح فقط لمالك الجمعية أو المدير. صلاحيتك الحالية كعضو لا تسمح بإدارة الجمعية.");
            }

            // Hide whether the group exists from a caller with no
            // relationship to it.
            throw new NotFoundException("Group", groupId);
        }

        /// <summary>
        /// Throws unless the caller is a global admin or an active member of
        /// the group (any role). Used before returning group details.
        /// </summary>
        public static async Task EnsureCanViewAsync(
            IUnitOfWork unitOfWork,
            ICurrentUserService currentUser,
            Guid groupId,
            CancellationToken cancellationToken)
        {
            if (IsGlobalAdmin(currentUser))
            {
                return;
            }

            var userId = currentUser.UserId
                ?? throw new UnauthorizedAccessException("Authentication is required.");

            var isMember = await unitOfWork.Repository<Domain.Entities.GroupMember>().AnyAsync(
                m => m.GroupId == groupId
                     && m.UserId == userId
                     && m.Status == GroupMemberStatus.Active,
                cancellationToken);

            if (!isMember)
            {
                throw new NotFoundException("Group", groupId);
            }
        }
    }
}
