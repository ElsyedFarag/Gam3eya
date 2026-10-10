using Gam3eya.Application.Common.Exceptions;
using Gam3eya.Application.Common.Interfaces;
using Gam3eya.Domain.Enums;

namespace Gam3eya.Application.Features.Members.Common
{
    /// <summary>
    /// Centralizes the "does this member actually belong to this group"
    /// lookup and the cross-cutting invariants shared by several Members
    /// handlers (unique collection order, last-remaining-owner protection).
    /// Looking a member up by its own Id without checking GroupId would let
    /// a caller probe another group's member through a route that only
    /// checks the {memberId} segment - this keeps that scoped, mirroring
    /// GroupAuthorizationGuard's IDOR-safe pattern.
    /// </summary>
    public static class MemberLookupGuard
    {
        public static async Task<Domain.Entities.GroupMember> GetScopedMemberAsync(
            IUnitOfWork unitOfWork,
            Guid groupId,
            Guid memberId,
            CancellationToken cancellationToken)
        {
            var member = await unitOfWork.Repository<Domain.Entities.GroupMember>()
                .SingleOrDefaultAsync(
                    m => m.Id == memberId && m.GroupId == groupId,
                    cancellationToken);

            return member ?? throw new NotFoundException("GroupMember", memberId);
        }

        /// <summary>
        /// True if <paramref name="member"/> is the only Active Owner left
        /// in its group. Used to block suspending/withdrawing/demoting the
        /// last person able to manage a group.
        /// </summary>
        public static async Task<bool> IsLastActiveOwnerAsync(
            IUnitOfWork unitOfWork,
            Domain.Entities.GroupMember member,
            CancellationToken cancellationToken)
        {
            if (member.Role != GroupMemberRole.Owner || member.Status != GroupMemberStatus.Active)
            {
                return false;
            }

            var otherActiveOwners = await unitOfWork.Repository<Domain.Entities.GroupMember>().CountAsync(
                m => m.GroupId == member.GroupId
                     && m.Id != member.Id
                     && m.Role == GroupMemberRole.Owner
                     && m.Status == GroupMemberStatus.Active,
                cancellationToken);

            return otherActiveOwners == 0;
        }

        public static Task<bool> HasStartedCyclesAsync(
            IUnitOfWork unitOfWork,
            Guid groupId,
            CancellationToken cancellationToken)
        {
            return unitOfWork.Repository<Domain.Entities.GroupCycle>().AnyAsync(
                c => c.GroupId == groupId,
                cancellationToken);
        }
    }
}