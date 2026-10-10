using Gam3eya.Application.Common.Exceptions;
using Gam3eya.Application.Common.Interfaces;
using Gam3eya.Application.Features.Group.Common;
using Gam3eya.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace Gam3eya.Application.Features.Payments.Common
{
    /// <summary>
    /// Payments have their own authorization shape: collecting money is a
    /// day-to-day job that a Collector should be able to do without being
    /// promoted to Manager/Owner, but reversing a payment is a financial
    /// correction and stays restricted to the same roles that manage the
    /// group. Viewing reuses <see cref="GroupAuthorizationGuard.EnsureCanViewAsync"/>
    /// as-is - any active member can see the group's payment history.
    /// </summary>
    public static class PaymentAuthorizationGuard
    {
        private static readonly GroupMemberRole[] RecordRoles =
        [
            GroupMemberRole.Owner,
            GroupMemberRole.Manager,
            GroupMemberRole.Collector
        ];

        private static readonly GroupMemberRole[] ReverseRoles =
        [
            GroupMemberRole.Owner,
            GroupMemberRole.Manager
        ];

        public static Task EnsureCanRecordAsync(
            IUnitOfWork unitOfWork,
            ICurrentUserService currentUser,
            Guid groupId,
            CancellationToken cancellationToken)
            => EnsureHasRoleAsync(unitOfWork, currentUser, groupId, RecordRoles, cancellationToken);

        /// <summary>
        /// Same as <see cref="EnsureCanRecordAsync"/> but also allows an
        /// Active <see cref="Domain.Entities.Guarantor"/> for this specific
        /// member to record a payment on their behalf - a guarantor's
        /// commitment is meaningless if they can't actually step in and pay.
        ///
        /// Same 403-vs-404 distinction as <see cref="EnsureHasRoleAsync"/>:
        /// a genuine active member who just isn't Owner/Manager/Collector
        /// and isn't a guarantor for this member gets a clear 403, while a
        /// total outsider still gets 404 (IDOR protection).
        /// </summary>
        public static async Task EnsureCanRecordForMemberAsync(
            IUnitOfWork unitOfWork,
            ICurrentUserService currentUser,
            Guid groupId,
            Guid groupMemberId,
            CancellationToken cancellationToken)
        {
            if (GroupAuthorizationGuard.IsGlobalAdmin(currentUser))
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

            if (callerRole is not null && RecordRoles.Contains(callerRole.Value))
            {
                return;
            }

            var isActiveGuarantor = await unitOfWork.Repository<Domain.Entities.Guarantor>().AnyAsync(
                g => g.GroupMemberId == groupMemberId
                     && g.GuarantorUserId == userId
                     && g.Status == GuarantorStatus.Active,
                cancellationToken);

            if (isActiveGuarantor)
            {
                return;
            }

            if (callerRole is not null)
            {
                var allowedRolesText = string.Join(" أو ", RecordRoles.Select(RoleDisplayName));
                throw new ForbiddenException(
                    $"تسجيل الدفعة متاح فقط لـ {allowedRolesText}، أو لضامن نشط لهذا العضو. صلاحيتك الحالية لا تسمح بذلك.");
            }

            // Hide whether the group exists from a caller with no
            // relationship to it (IDOR protection).
            throw new NotFoundException("Group", groupId);
        }

        public static Task EnsureCanReverseAsync(
            IUnitOfWork unitOfWork,
            ICurrentUserService currentUser,
            Guid groupId,
            CancellationToken cancellationToken)
            => EnsureHasRoleAsync(unitOfWork, currentUser, groupId, ReverseRoles, cancellationToken);

        /// <summary>
        /// Same distinction as <see cref="GroupAuthorizationGuard.EnsureCanManageAsync"/>:
        /// a genuine active member without the right role gets a clear 403
        /// explaining which roles are allowed, while a total outsider still
        /// gets 404 so the group's existence isn't confirmed/denied to them.
        /// </summary>
        private static async Task EnsureHasRoleAsync(
            IUnitOfWork unitOfWork,
            ICurrentUserService currentUser,
            Guid groupId,
            GroupMemberRole[] allowedRoles,
            CancellationToken cancellationToken)
        {
            if (GroupAuthorizationGuard.IsGlobalAdmin(currentUser))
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

            if (callerRole is not null && allowedRoles.Contains(callerRole.Value))
            {
                return;
            }

            if (callerRole is not null)
            {
                var allowedRolesText = string.Join(" أو ", allowedRoles.Select(RoleDisplayName));
                throw new ForbiddenException(
                    $"هذا الإجراء متاح فقط لـ {allowedRolesText}. صلاحيتك الحالية كعضو لا تسمح بذلك.");
            }

            // Hide whether the group exists from a caller with no
            // relationship to it (IDOR protection).
            throw new NotFoundException("Group", groupId);
        }

        private static string RoleDisplayName(GroupMemberRole role) => role switch
        {
            GroupMemberRole.Owner => "مالك الجمعية",
            GroupMemberRole.Manager => "المدير",
            GroupMemberRole.Collector => "المحصّل",
            GroupMemberRole.Member => "العضو",
            GroupMemberRole.Viewer => "المُشاهد",
            _ => role.ToString(),
        };
    }
}
