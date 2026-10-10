using System.Security.Cryptography;
using FluentValidation;
using Gam3eya.Application.Common.Exceptions;
using Gam3eya.Application.Common.Interfaces;
using Gam3eya.Application.Features.Group.Common;
using Gam3eya.Application.Features.Members.Common;
using Gam3eya.Application.Features.Members.Dtos;
using Gam3eya.Application.Features.Notifications.Common;
using Gam3eya.Domain.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Gam3eya.Application.Features.Members.Commands.RunGroupDraw
{
    /// <summary>
    /// The "قرعة" (draw/lottery) Business Operation: randomly re-assigns
    /// CollectionOrder (the member's turn to receive the payout) across all
    /// of a group's Active members, in one atomic, auditable shot.
    ///
    /// This exists instead of relying on managers to hand-pick
    /// CollectionOrder via AddMember/UpdateMember, because a manual order is
    /// exactly what a "قرعة" is meant to replace: an unbiased, verifiable
    /// random draw every member can trust. It is only allowed before the
    /// group's cycles have been generated (GenerateGroupCyclesCommand reads
    /// CollectionOrder once and freezes it into the cycle schedule), and it
    /// re-draws ALL active members' orders together so a partial re-draw can
    /// never collide with orders left over from a previous draw or from
    /// manual assignment.
    /// </summary>
    public record RunGroupDrawCommand(Guid GroupId) : IRequest<GroupDrawResponse>;

    public class RunGroupDrawCommandValidator : AbstractValidator<RunGroupDrawCommand>
    {
        public RunGroupDrawCommandValidator()
        {
            RuleFor(x => x.GroupId).NotEmpty().WithMessage("معرّف الجروب مطلوب.");
        }
    }

    public class RunGroupDrawCommandHandler : IRequestHandler<RunGroupDrawCommand, GroupDrawResponse>
    {
        private const int MinimumActiveMembers = 2;

        private readonly IUnitOfWork _unitOfWork;
        private readonly ICurrentUserService _currentUser;

        public RunGroupDrawCommandHandler(IUnitOfWork unitOfWork, ICurrentUserService currentUser)
        {
            _unitOfWork = unitOfWork;
            _currentUser = currentUser;
        }

        public async Task<GroupDrawResponse> Handle(RunGroupDrawCommand request, CancellationToken cancellationToken)
        {
            var group = await _unitOfWork.Repository<Domain.Entities.Group>()
                .GetByIdAsync(request.GroupId, cancellationToken)
                ?? throw new NotFoundException("Group", request.GroupId);

            await GroupAuthorizationGuard.EnsureCanManageAsync(
                _unitOfWork, _currentUser, request.GroupId, cancellationToken);

            // Once cycles exist, CollectionOrder has already been frozen
            // into the schedule (each GroupCycle.BeneficiaryMemberId was
            // derived from it) - re-drawing afterwards would silently
            // desync members from the cycles they were already promised.
            var hasStartedCycles = await MemberLookupGuard.HasStartedCyclesAsync(
                _unitOfWork, request.GroupId, cancellationToken);

            if (hasStartedCycles)
            {
                throw new ConflictException(
                    "لا يمكن إجراء القرعة بعد توليد دورات الجمعية. القرعة متاحة فقط قبل بدء الدورات.");
            }

            if (group.Status is Status.Completed or Status.Cancelled)
            {
                throw new ConflictException(
                    $"لا يمكن إجراء القرعة لجمعية في حالة '{group.Status}'.");
            }

            var activeMembers = await _unitOfWork.Repository<Domain.Entities.GroupMember>()
                .Query()
                .Include(m => m.User)
                .Where(m => m.GroupId == request.GroupId && m.Status == GroupMemberStatus.Active)
                .ToListAsync(cancellationToken);

            if (activeMembers.Count < MinimumActiveMembers)
            {
                throw new ConflictException(
                    $"لا يمكن إجراء القرعة بأقل من {MinimumActiveMembers} أعضاء نشطين.");
            }

            if (activeMembers.Any(m => m.ContributionAmount <= 0))
            {
                throw new ConflictException(
                    "كل عضو نشط يجب أن يكون له قيمة مساهمة أكبر من صفر قبل إجراء القرعة.");
            }

            var oldOrders = activeMembers.ToDictionary(m => m.Id, m => m.CollectionOrder);

            // Fisher-Yates shuffle over 1..N driven by a CSPRNG (not
            // Random/Guid ordering) so the draw is genuinely unbiased and
            // can't be predicted or influenced - that's the whole point of
            // calling this a "قرعة" instead of a manual assignment.
            var drawnOrder = SecureShuffle(activeMembers.Count);

            var memberRepo = _unitOfWork.Repository<Domain.Entities.GroupMember>();

            // Phase 1: zero out every active member's CollectionOrder and
            // persist immediately, BEFORE assigning the drawn values.
            //
            // This looks redundant but isn't: IX_GroupMembers_GroupId_
            // CollectionOrder_ActiveUnique is a real (non-deferrable)
            // unique index, and SQL Server validates it after each
            // individual UPDATE statement in the batch - not once at the
            // end of the transaction. A shuffle is effectively a chain of
            // swaps, so writing the new values directly (e.g. member A:
            // 1->2 executing before member B: 2->3 has committed) creates
            // a real moment where two Active members share a
            // CollectionOrder in the database, even though the FINAL
            // result of the whole operation has no collisions at all.
            // That transient state is exactly what threw the
            // "Cannot insert duplicate key row" DbUpdateException here.
            //
            // Zeroing first sidesteps this: the filtered index excludes
            // CollectionOrder = 0, so every active member can safely hold
            // 0 at once. Only after that's persisted do we assign the
            // actual drawn permutation, at which point every row starts
            // from the same collision-free baseline and no intermediate
            // UPDATE can ever collide with another row's still-pending
            // value.
            foreach (var member in activeMembers)
            {
                member.CollectionOrder = 0;
                memberRepo.Update(member);
            }

            await _unitOfWork.SaveChangesAsync(cancellationToken);

            for (var i = 0; i < activeMembers.Count; i++)
            {
                activeMembers[i].CollectionOrder = drawnOrder[i];
                memberRepo.Update(activeMembers[i]);
            }

            var results = activeMembers
                .OrderBy(m => m.CollectionOrder)
                .Select(m => new GroupDrawResultItem(
                    m.Id,
                    m.UserId,
                    m.User?.FirstName,
                    m.User?.LastName,
                    m.CollectionOrder))
                .ToList();

            await GroupAuditLogger.LogAsync(
                _unitOfWork,
                _currentUser,
                action: "GroupDrawCompleted",
                groupId: group.Id,
                oldValues: new { CollectionOrders = oldOrders },
                newValues: new { CollectionOrders = activeMembers.ToDictionary(m => m.Id, m => m.CollectionOrder) },
                cancellationToken);

            foreach (var member in activeMembers)
            {
                await NotificationDispatcher.NotifyAsync(
                    _unitOfWork,
                    member.UserId,
                    title: "نتيجة القرعة",
                    message: $"تم إجراء قرعة جمعية \"{group.Name}\". ترتيب استلامك هو المركز رقم {member.CollectionOrder}.",
                    type: NotificationType.Group,
                    cancellationToken);
            }

            await _unitOfWork.SaveChangesAsync(cancellationToken);

            return new GroupDrawResponse(group.Id, DateTime.UtcNow, results);
        }

        /// <summary>
        /// Returns a random permutation of 1..count using
        /// RandomNumberGenerator (CSPRNG) + Fisher-Yates, so every ordering
        /// is equally likely and no member can be advantaged by a
        /// predictable RNG seed.
        /// </summary>
        private static List<int> SecureShuffle(int count)
        {
            var numbers = Enumerable.Range(1, count).ToList();

            for (var i = numbers.Count - 1; i > 0; i--)
            {
                var j = RandomNumberGenerator.GetInt32(i + 1);
                (numbers[i], numbers[j]) = (numbers[j], numbers[i]);
            }

            return numbers;
        }
    }
}
