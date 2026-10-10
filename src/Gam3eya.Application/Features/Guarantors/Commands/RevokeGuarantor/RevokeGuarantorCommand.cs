using FluentValidation;
using Gam3eya.Application.Common.Exceptions;
using Gam3eya.Application.Common.Interfaces;
using Gam3eya.Application.Features.Group.Common;
using Gam3eya.Application.Features.Guarantors.Common;
using Gam3eya.Application.Features.Guarantors.Dtos;
using Gam3eya.Application.Features.Notifications.Common;
using Gam3eya.Domain.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Gam3eya.Application.Features.Guarantors.Commands.RevokeGuarantor
{
    public record RevokeGuarantorCommand(Guid GuarantorId, string? Reason) : IRequest<GuarantorResponse>;

    public class RevokeGuarantorCommandValidator : AbstractValidator<RevokeGuarantorCommand>
    {
        public RevokeGuarantorCommandValidator()
        {
            RuleFor(x => x.GuarantorId).NotEmpty().WithMessage("معرّف الضمان مطلوب.");

            RuleFor(x => x.Reason)
                .MaximumLength(500).WithMessage("السبب طويل جدًا.");
        }
    }

    /// <summary>
    /// Ends an Active guarantee going forward - it does not retroactively
    /// undo anything (payments already made, notifications already sent).
    /// Callable by the group's Owner/Manager (e.g. replacing a guarantor)
    /// or by the guarantor themselves (walking away from the commitment) -
    /// nobody can be forced to stay on the hook indefinitely, but the
    /// member and the group's managers are notified immediately so they
    /// aren't caught unaware.
    /// </summary>
    public class RevokeGuarantorCommandHandler : IRequestHandler<RevokeGuarantorCommand, GuarantorResponse>
    {
        private readonly IUnitOfWork _unitOfWork;
        private readonly ICurrentUserService _currentUser;

        public RevokeGuarantorCommandHandler(IUnitOfWork unitOfWork, ICurrentUserService currentUser)
        {
            _unitOfWork = unitOfWork;
            _currentUser = currentUser;
        }

        public async Task<GuarantorResponse> Handle(RevokeGuarantorCommand request, CancellationToken cancellationToken)
        {
            var userId = _currentUser.UserId
                ?? throw new UnauthorizedAccessException("Authentication is required.");

            var guarantor = await _unitOfWork.Repository<Domain.Entities.Guarantor>()
                .Query()
                .Include(g => g.Group)
                .Include(g => g.GroupMember).ThenInclude(m => m.User)
                .Include(g => g.GuarantorUser)
                .SingleOrDefaultAsync(g => g.Id == request.GuarantorId, cancellationToken)
                ?? throw new NotFoundException("Guarantor", request.GuarantorId);

            await EnsureCanRevokeAsync(guarantor, userId, cancellationToken);

            if (guarantor.Status != GuarantorStatus.Active)
            {
                throw new ConflictException($"لا يمكن إلغاء ضمان في حالة '{guarantor.Status}'.");
            }

            guarantor.Status = GuarantorStatus.Revoked;
            guarantor.RevokedAt = DateTime.UtcNow;
            guarantor.RevokedByUserId = userId;
            guarantor.RevocationReason = request.Reason;

            _unitOfWork.Repository<Domain.Entities.Guarantor>().Update(guarantor);

            var guarantorName = $"{guarantor.GuarantorUser.FirstName} {guarantor.GuarantorUser.LastName}";
            var message = $"تم إلغاء ضمان {guarantorName} لك في جمعية \"{guarantor.Group.Name}\".";

            await NotificationDispatcher.NotifyAsync(
                _unitOfWork,
                guarantor.GroupMember.UserId,
                title: "تم إلغاء ضمان",
                message: message,
                type: NotificationType.General,
                cancellationToken);

            await _unitOfWork.SaveChangesAsync(cancellationToken);

            return guarantor.ToResponse();
        }

        private async Task EnsureCanRevokeAsync(
            Domain.Entities.Guarantor guarantor,
            Guid userId,
            CancellationToken cancellationToken)
        {
            if (GroupAuthorizationGuard.IsGlobalAdmin(_currentUser))
            {
                return;
            }

            if (guarantor.GuarantorUserId == userId)
            {
                return;
            }

            await GroupAuthorizationGuard.EnsureCanManageAsync(
                _unitOfWork, _currentUser, guarantor.GroupId, cancellationToken);
        }
    }
}
