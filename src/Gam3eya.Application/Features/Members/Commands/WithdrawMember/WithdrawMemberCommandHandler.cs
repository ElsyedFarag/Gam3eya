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

namespace Gam3eya.Application.Features.Members.Commands.WithdrawMember
{
    public record WithdrawMemberCommand(
        Guid GroupId,
        Guid MemberId
    ) : IRequest<GroupMemberResponse>;

    public class WithdrawMemberCommandValidator
        : AbstractValidator<WithdrawMemberCommand>
    {
        public WithdrawMemberCommandValidator()
        {
            RuleFor(x => x.GroupId)
                .NotEmpty()
                .WithMessage("معرّف الجروب مطلوب.");

            RuleFor(x => x.MemberId)
                .NotEmpty()
                .WithMessage("معرّف العضو مطلوب.");
        }
    }

    public class WithdrawMemberCommandHandler
        : IRequestHandler<WithdrawMemberCommand, GroupMemberResponse>
    {
        private readonly IUnitOfWork _unitOfWork;
        private readonly ICurrentUserService _currentUser;

        public WithdrawMemberCommandHandler(
            IUnitOfWork unitOfWork,
            ICurrentUserService currentUser)
        {
            _unitOfWork = unitOfWork;
            _currentUser = currentUser;
        }

        public async Task<GroupMemberResponse> Handle(
            WithdrawMemberCommand request,
            CancellationToken cancellationToken)
        {
            await GroupAuthorizationGuard.EnsureCanManageAsync(
                _unitOfWork,
                _currentUser,
                request.GroupId,
                cancellationToken);

            var member = await MemberLookupGuard.GetScopedMemberAsync(
                _unitOfWork,
                request.GroupId,
                request.MemberId,
                cancellationToken);

            if (member.Status != GroupMemberStatus.Active)
            {
                throw new ConflictException(
                    $"لا يمكن سحب العضو وهو في حالة '{member.Status}'. يجب أن يكون Active.");
            }

            if (await MemberLookupGuard.IsLastActiveOwnerAsync(
                    _unitOfWork,
                    member,
                    cancellationToken))
            {
                throw new ConflictException(
                    "لا يمكن سحب آخر Owner نشط في الجمعية. يجب تعيين Owner آخر أولاً.");
            }

            // A member who's still the beneficiary of a not-yet-paid
            // payout can't just quietly disappear - PayPayoutCommandHandler
            // now refuses to disburse to a non-Active member, so leaving
            // this unresolved would permanently strand that cycle. Force
            // an explicit decision (cancel/reassign the payout, or settle
            // it first) before the withdrawal itself is allowed.
            var hasUnsettledPayoutAsBeneficiary = await _unitOfWork.Repository<Domain.Entities.Payout>()
                .AnyAsync(
                    p => p.BeneficiaryMemberId == member.Id && p.Status == PayoutStatus.Pending,
                    cancellationToken);

            if (hasUnsettledPayoutAsBeneficiary)
            {
                throw new ConflictException(
                    "لا يمكن سحب هذا العضو - هو مستفيد من صرف (Payout) لم يُصرف بعد. " +
                    "يجب تسوية أو إلغاء هذا الصرف أولاً من تبويب الصرفيات.");
            }

            var oldStatus = member.Status;

            member.Status = GroupMemberStatus.Withdrawn;

            _unitOfWork
                .Repository<Domain.Entities.GroupMember>()
                .Update(member);

            // The member can no longer pay - CreatePaymentCommandHandler
            // already refuses payments for a Withdrawn member - so any
            // installment still expecting money from them would otherwise
            // sit Pending/Overdue forever with no way to resolve it.
            // Cancelling them here makes that explicit and auditable
            // instead of leaving a silent, permanently-stuck debt. This
            // does leave a real shortfall in whichever cycles those
            // installments belonged to (the pot collected will fall short
            // of ExpectedPayoutAmount) - that's a real-world consequence of
            // the withdrawal, not something this command can paper over,
            // which is why managers are notified below.
            var outstandingInstallments = await _unitOfWork.Repository<Domain.Entities.Installment>()
                .Query()
                .Where(i => i.GroupMemberId == member.Id
                            && (i.Status == InstallmentStatus.Pending
                                || i.Status == InstallmentStatus.PartiallyPaid
                                || i.Status == InstallmentStatus.Overdue))
                .ToListAsync(cancellationToken);

            var cancelledInstallmentsShortfall = 0m;

            foreach (var installment in outstandingInstallments)
            {
                cancelledInstallmentsShortfall += installment.RemainingAmount;
                installment.Status = InstallmentStatus.Cancelled;
                _unitOfWork.Repository<Domain.Entities.Installment>().Update(installment);
            }

            await MemberAuditLogger.LogAsync(
                _unitOfWork,
                _currentUser,
                action: "MemberWithdrawn",
                memberId: member.Id,
                oldValues: new
                {
                    Status = oldStatus
                },
                newValues: new
                {
                    Status = member.Status,
                    CancelledInstallmentsCount = outstandingInstallments.Count,
                    CancelledInstallmentsShortfall = cancelledInstallmentsShortfall,
                },
                cancellationToken);

            if (outstandingInstallments.Count > 0)
            {
                var managerUserIds = await _unitOfWork.Repository<Domain.Entities.GroupMember>()
                    .Query()
                    .Where(m => m.GroupId == request.GroupId
                                && m.Status == GroupMemberStatus.Active
                                && (m.Role == GroupMemberRole.Owner || m.Role == GroupMemberRole.Manager))
                    .Select(m => m.UserId)
                    .Distinct()
                    .ToListAsync(cancellationToken);

                await NotificationDispatcher.NotifyManyAsync(
                    _unitOfWork,
                    managerUserIds,
                    title: "انسحاب عضو وأقساط مُلغاة",
                    message: $"انسحب {member.User?.FirstName ?? "عضو"} من الجمعية، وتم إلغاء " +
                        $"{outstandingInstallments.Count} قسط بقيمة إجمالية {cancelledInstallmentsShortfall} " +
                        "لم يكن قد سددها - راجع تأثير ذلك على مبلغ الدورات القادمة.",
                    type: NotificationType.Group,
                    cancellationToken);
            }

            await _unitOfWork.SaveChangesAsync(
                cancellationToken);

            member.User ??= await _unitOfWork
                .Repository<Domain.Entities.ApplicationUser>()
                .Query()
                .AsNoTracking()
                .SingleAsync(
                    u => u.Id == member.UserId,
                    cancellationToken);

            return member.ToResponse();
        }
    }
}