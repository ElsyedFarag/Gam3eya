using FluentValidation;
using Gam3eya.Application.Common.Exceptions;
using Gam3eya.Application.Common.Interfaces;
using Gam3eya.Application.Features.Group.Common;
using Gam3eya.Application.Features.Guarantors.Common;
using Gam3eya.Application.Features.Guarantors.Dtos;
using Gam3eya.Application.Features.Notifications.Common;
using Gam3eya.Application.Features.Payments.Common;
using Gam3eya.Domain.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Gam3eya.Application.Features.Guarantors.Commands.RequestGuarantor
{
    public record RequestGuarantorCommand(
        Guid GroupId,
        Guid GroupMemberId,
        Guid GuarantorUserId) : IRequest<GuarantorResponse>;

    public class RequestGuarantorCommandValidator : AbstractValidator<RequestGuarantorCommand>
    {
        public RequestGuarantorCommandValidator()
        {
            RuleFor(x => x.GroupId).NotEmpty().WithMessage("معرّف الجروب مطلوب.");
            RuleFor(x => x.GroupMemberId).NotEmpty().WithMessage("معرّف العضو مطلوب.");
            RuleFor(x => x.GuarantorUserId).NotEmpty().WithMessage("معرّف الضامن مطلوب.");
        }
    }

    /// <summary>
    /// Creates a PendingConsent guarantor request - it has no effect (no
    /// payment authorization, no overdue notifications) until the invited
    /// person accepts via RespondToGuarantorRequestCommand. Callable by the
    /// group's Owner/Manager, or by the member requesting a guarantor for
    /// themselves (e.g. to strengthen a weak trust score before joining a
    /// new group).
    /// </summary>
    public class RequestGuarantorCommandHandler : IRequestHandler<RequestGuarantorCommand, GuarantorResponse>
    {
        private readonly IUnitOfWork _unitOfWork;
        private readonly ICurrentUserService _currentUser;

        public RequestGuarantorCommandHandler(IUnitOfWork unitOfWork, ICurrentUserService currentUser)
        {
            _unitOfWork = unitOfWork;
            _currentUser = currentUser;
        }

        public async Task<GuarantorResponse> Handle(RequestGuarantorCommand request, CancellationToken cancellationToken)
        {
            var requestedByUserId = _currentUser.UserId
                ?? throw new UnauthorizedAccessException("Authentication is required.");

            var group = await _unitOfWork.Repository<Domain.Entities.Group>()
                .GetByIdAsync(request.GroupId, cancellationToken)
                ?? throw new NotFoundException("Group", request.GroupId);

            var member = await PaymentLookupGuard.GetScopedMemberAsync(
                _unitOfWork, request.GroupId, request.GroupMemberId, cancellationToken);

            await EnsureCanRequestAsync(request.GroupId, member, cancellationToken);

            if (group.Status is Status.Completed or Status.Cancelled)
            {
                throw new ConflictException($"لا يمكن طلب ضامن لجمعية في حالة '{group.Status}'.");
            }

            if (member.Status == GroupMemberStatus.Withdrawn)
            {
                throw new ConflictException("لا يمكن طلب ضامن لعضو منسحب من الجمعية.");
            }

            if (request.GuarantorUserId == member.UserId)
            {
                throw new ConflictException("لا يمكن للعضو أن يكون ضامنًا لنفسه.");
            }

            var guarantorUser = await _unitOfWork.Repository<Domain.Entities.ApplicationUser>()
                .GetByIdAsync(request.GuarantorUserId, cancellationToken)
                ?? throw new NotFoundException("User", request.GuarantorUserId);

            var hasLiveRequest = await _unitOfWork.Repository<Domain.Entities.Guarantor>().AnyAsync(
                g => g.GroupMemberId == request.GroupMemberId
                     && g.GuarantorUserId == request.GuarantorUserId
                     && (g.Status == GuarantorStatus.PendingConsent || g.Status == GuarantorStatus.Active),
                cancellationToken);

            if (hasLiveRequest)
            {
                throw new ConflictException("يوجد بالفعل طلب ضمان قائم أو نشط لهذا الشخص لنفس العضو.");
            }

            var guarantor = new Domain.Entities.Guarantor
            {
                GroupId = request.GroupId,
                GroupMemberId = request.GroupMemberId,
                GuarantorUserId = request.GuarantorUserId,
                RequestedByUserId = requestedByUserId,
                Status = GuarantorStatus.PendingConsent,
            };

            await _unitOfWork.Repository<Domain.Entities.Guarantor>().AddAsync(guarantor, cancellationToken);

            var memberUser = await _unitOfWork.Repository<Domain.Entities.ApplicationUser>()
                .GetByIdAsync(member.UserId, cancellationToken);
            var memberDisplayName = memberUser is not null
                ? $"{memberUser.FirstName} {memberUser.LastName}"
                : "أحد الأعضاء";

            await NotificationDispatcher.NotifyAsync(
                _unitOfWork,
                request.GuarantorUserId,
                title: "طلب ضمان جديد",
                message: $"طُلب منك أن تكون ضامنًا لـ {memberDisplayName} في جمعية \"{group.Name}\".",
                type: NotificationType.General,
                cancellationToken);

            await ExternalMessageDispatcher.EnqueueAsync(
                _unitOfWork,
                request.GuarantorUserId,
                $"طُلب منك أن تكون ضامنًا لـ {memberDisplayName} في جمعية \"{group.Name}\". راجع التطبيق للرد.",
                cancellationToken);

            await _unitOfWork.SaveChangesAsync(cancellationToken);

            guarantor.Group = group;
            member.User = memberUser ?? member.User;
            guarantor.GroupMember = member;
            guarantor.GuarantorUser = guarantorUser;
            guarantor.RequestedByUser = await _unitOfWork.Repository<Domain.Entities.ApplicationUser>()
                .GetByIdAsync(requestedByUserId, cancellationToken) ?? guarantor.RequestedByUser;

            return guarantor.ToResponse();
        }

        private async Task EnsureCanRequestAsync(
            Guid groupId,
            Domain.Entities.GroupMember targetMember,
            CancellationToken cancellationToken)
        {
            if (GroupAuthorizationGuard.IsGlobalAdmin(_currentUser))
            {
                return;
            }

            var userId = _currentUser.UserId
                ?? throw new UnauthorizedAccessException("Authentication is required.");

            if (targetMember.UserId == userId)
            {
                return;
            }

            await GroupAuthorizationGuard.EnsureCanManageAsync(_unitOfWork, _currentUser, groupId, cancellationToken);
        }
    }
}
