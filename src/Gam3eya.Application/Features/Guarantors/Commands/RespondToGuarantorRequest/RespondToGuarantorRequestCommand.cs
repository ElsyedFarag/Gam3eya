using FluentValidation;
using Gam3eya.Application.Common.Exceptions;
using Gam3eya.Application.Common.Interfaces;
using Gam3eya.Application.Features.Guarantors.Common;
using Gam3eya.Application.Features.Guarantors.Dtos;
using Gam3eya.Application.Features.Notifications.Common;
using Gam3eya.Domain.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Gam3eya.Application.Features.Guarantors.Commands.RespondToGuarantorRequest
{
    public record RespondToGuarantorRequestCommand(
        Guid GuarantorId,
        bool Accept,
        string? RejectionReason) : IRequest<GuarantorResponse>;

    public class RespondToGuarantorRequestCommandValidator : AbstractValidator<RespondToGuarantorRequestCommand>
    {
        public RespondToGuarantorRequestCommandValidator()
        {
            RuleFor(x => x.GuarantorId).NotEmpty().WithMessage("معرّف طلب الضمان مطلوب.");

            RuleFor(x => x.RejectionReason)
                .MaximumLength(500).WithMessage("سبب الرفض طويل جدًا.");
        }
    }

    /// <summary>
    /// Only the invited guarantor themselves may respond - not the group's
    /// Owner/Manager, not the member being guaranteed, since consent has to
    /// come from the person actually taking on the responsibility.
    /// </summary>
    public class RespondToGuarantorRequestCommandHandler
        : IRequestHandler<RespondToGuarantorRequestCommand, GuarantorResponse>
    {
        private readonly IUnitOfWork _unitOfWork;
        private readonly ICurrentUserService _currentUser;

        public RespondToGuarantorRequestCommandHandler(IUnitOfWork unitOfWork, ICurrentUserService currentUser)
        {
            _unitOfWork = unitOfWork;
            _currentUser = currentUser;
        }

        public async Task<GuarantorResponse> Handle(
            RespondToGuarantorRequestCommand request,
            CancellationToken cancellationToken)
        {
            var userId = _currentUser.UserId
                ?? throw new UnauthorizedAccessException("Authentication is required.");

            var guarantor = await _unitOfWork.Repository<Domain.Entities.Guarantor>()
                .Query()
                .Include(g => g.Group)
                .Include(g => g.GroupMember).ThenInclude(m => m.User)
                .Include(g => g.GuarantorUser)
                .Include(g => g.RequestedByUser)
                .SingleOrDefaultAsync(g => g.Id == request.GuarantorId, cancellationToken)
                ?? throw new NotFoundException("Guarantor", request.GuarantorId);

            if (guarantor.GuarantorUserId != userId)
            {
                // Hides whether the request exists from anyone but the
                // invited guarantor - same IDOR-avoidance shape as the
                // rest of the app.
                throw new NotFoundException("Guarantor", request.GuarantorId);
            }

            if (guarantor.Status != GuarantorStatus.PendingConsent)
            {
                throw new ConflictException($"تم الرد على طلب الضمان هذا بالفعل (الحالة الحالية: {guarantor.Status}).");
            }

            var utcNow = DateTime.UtcNow;
            guarantor.RespondedAt = utcNow;
            guarantor.Status = request.Accept ? GuarantorStatus.Active : GuarantorStatus.Rejected;

            if (!request.Accept)
            {
                guarantor.RejectionReason = request.RejectionReason;
            }

            _unitOfWork.Repository<Domain.Entities.Guarantor>().Update(guarantor);

            var guarantorName = $"{guarantor.GuarantorUser.FirstName} {guarantor.GuarantorUser.LastName}";
            var memberName = $"{guarantor.GroupMember.User.FirstName} {guarantor.GroupMember.User.LastName}";

            var outcomeMessage = request.Accept
                ? $"{guarantorName} وافق/ت على أن يكون ضامنًا لـ {memberName} في جمعية \"{guarantor.Group.Name}\"."
                : $"{guarantorName} رفض/ت طلب الضمان لـ {memberName} في جمعية \"{guarantor.Group.Name}\".";

            // Both the requester and the guaranteed member care about the
            // outcome - the requester might be the member themselves
            // (self-requested), in which case this simply sends one
            // notification instead of a duplicate.
            var notifyUserIds = new HashSet<Guid> { guarantor.RequestedByUserId, guarantor.GroupMember.UserId };

            foreach (var recipientId in notifyUserIds)
            {
                await NotificationDispatcher.NotifyAsync(
                    _unitOfWork,
                    recipientId,
                    title: request.Accept ? "تم قبول طلب الضمان" : "تم رفض طلب الضمان",
                    message: outcomeMessage,
                    type: NotificationType.General,
                    cancellationToken);
            }

            await _unitOfWork.SaveChangesAsync(cancellationToken);

            return guarantor.ToResponse();
        }
    }
}
