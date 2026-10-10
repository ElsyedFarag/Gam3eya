using FluentValidation;
using Gam3eya.Application.Common.Exceptions;
using Gam3eya.Application.Common.Interfaces;
using Gam3eya.Application.Features.Group.Common;
using Gam3eya.Application.Features.Group.Dtos;
using Gam3eya.Domain.Enums;
using MediatR;

namespace Gam3eya.Application.Features.Group.Commands.CompleteGroup
{
    public record CompleteGroupCommand(Guid Id) : IRequest<GroupResponse>;

    public class CompleteGroupCommandValidator : AbstractValidator<CompleteGroupCommand>
    {
        public CompleteGroupCommandValidator()
        {
            RuleFor(x => x.Id).NotEmpty().WithMessage("معرّف الجروب مطلوب.");
        }
    }

    public class CompleteGroupCommandHandler : IRequestHandler<CompleteGroupCommand, GroupResponse>
    {
        private static readonly Status[] CompletableFrom = [Status.Active, Status.Paused];

        private readonly IUnitOfWork _unitOfWork;
        private readonly ICurrentUserService _currentUser;

        public CompleteGroupCommandHandler(IUnitOfWork unitOfWork, ICurrentUserService currentUser)
        {
            _unitOfWork = unitOfWork;
            _currentUser = currentUser;
        }

        public async Task<GroupResponse> Handle(CompleteGroupCommand request, CancellationToken cancellationToken)
        {
            var group = await _unitOfWork.Repository<Domain.Entities.Group>()
                .GetByIdAsync(request.Id, cancellationToken)
                ?? throw new NotFoundException("Group", request.Id);

            await GroupAuthorizationGuard.EnsureCanManageAsync(
                _unitOfWork, _currentUser, request.Id, cancellationToken);

            if (!CompletableFrom.Contains(group.Status))
            {
                throw new ConflictException(
                    $"لا يمكن إنهاء الجمعية وهي في حالة '{group.Status}'. يجب أن تكون Active أو Paused.");
            }

            // Guard against a manual "force complete" leaving the group in
            // a state that contradicts what CycleProgressionService treats
            // as done: any cycle not yet Completed/Cancelled means either
            // outstanding installments could still be owed, or a payout
            // hasn't been disbursed yet. Marking the group Completed here
            // would silently strand that money/debt, since CreatePayment
            // rejects payments once the group is Completed. See also
            // PayPayoutCommandHandler, which already refuses to disburse
            // once the group is Cancelled - Completed should carry the
            // same guarantee, which is why we don't let it happen "early".
            var unfinishedCyclesCount = await _unitOfWork.Repository<Domain.Entities.GroupCycle>()
                .CountAsync(
                    c => c.GroupId == group.Id
                        && c.Status != GroupCycleStatus.Completed
                        && c.Status != GroupCycleStatus.Cancelled,
                    cancellationToken);

            if (unfinishedCyclesCount > 0)
            {
                throw new ConflictException(
                    $"لا يمكن إنهاء الجمعية: يوجد {unfinishedCyclesCount} دورة لم تكتمل أو تُلغَ بعد. " +
                    "يجب اكتمال أو إلغاء كل الدورات أولًا (راجع تبويب الدورات).");
            }

            var oldStatus = group.Status;
            group.Status = Status.Completed;

            _unitOfWork.Repository<Domain.Entities.Group>().Update(group);

            await GroupAuditLogger.LogAsync(
                _unitOfWork,
                _currentUser,
                action: "GroupCompleted",
                groupId: group.Id,
                oldValues: new { Status = oldStatus },
                newValues: new { Status = group.Status },
                cancellationToken);

            await _unitOfWork.SaveChangesAsync(cancellationToken);

            var activeMembersCount = await _unitOfWork.Repository<Domain.Entities.GroupMember>().CountAsync(
                m => m.GroupId == group.Id && m.Status == GroupMemberStatus.Active,
                cancellationToken);

            return group.ToResponse() with { MembersCount = activeMembersCount };
        }
    }
}
