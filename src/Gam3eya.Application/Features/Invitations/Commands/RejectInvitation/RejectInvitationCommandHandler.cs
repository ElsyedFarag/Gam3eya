using FluentValidation;
using Gam3eya.Application.Common.Exceptions;
using Gam3eya.Application.Common.Interfaces;
using Gam3eya.Application.Features.Invitations.Common;
using Gam3eya.Application.Features.Invitations.Dtos;
using Gam3eya.Domain.Enums;
using MediatR;

namespace Gam3eya.Application.Features.Invitations.Commands.RejectInvitation
{
    public record RejectInvitationCommand(
        string Token
    ) : IRequest<InvitationResponse>;

    public class RejectInvitationCommandValidator
        : AbstractValidator<RejectInvitationCommand>
    {
        public RejectInvitationCommandValidator()
        {
            RuleFor(x => x.Token)
                .NotEmpty()
                .WithMessage("توكن الدعوة مطلوب.");
        }
    }

    public class RejectInvitationCommandHandler
        : IRequestHandler<RejectInvitationCommand, InvitationResponse>
    {
        private readonly IUnitOfWork _unitOfWork;
        private readonly ICurrentUserService _currentUser;

        public RejectInvitationCommandHandler(
            IUnitOfWork unitOfWork,
            ICurrentUserService currentUser)
        {
            _unitOfWork = unitOfWork;
            _currentUser = currentUser;
        }

        public async Task<InvitationResponse> Handle(
            RejectInvitationCommand request,
            CancellationToken cancellationToken)
        {
            var userId = _currentUser.UserId
                ?? throw new UnauthorizedAccessException("Authentication is required.");

            var invitation = await _unitOfWork
                .Repository<Domain.Entities.Invitation>()
                .SingleOrDefaultAsync(
                    x => x.Token == request.Token,
                    cancellationToken)
                ?? throw new NotFoundException("Invitation not found.");

            if (invitation.InvitedUserId != userId)
            {
                throw new NotFoundException("Invitation not found.");
            }

            if (invitation.Status != InvitationStatus.Pending)
            {
                throw new ConflictException(
                    $"هذه الدعوة لم تعد صالحة (الحالة الحالية: '{invitation.Status}').");
            }

            invitation.Status = InvitationStatus.Rejected;

            await _unitOfWork.SaveChangesAsync(cancellationToken);

            invitation.Group = await _unitOfWork
                .Repository<Domain.Entities.Group>()
                .GetByIdAsync(invitation.GroupId, cancellationToken) ?? invitation.Group;

            invitation.InvitedUser = await _unitOfWork
                .Repository<Domain.Entities.ApplicationUser>()
                .GetByIdAsync(userId, cancellationToken) ?? invitation.InvitedUser;

            return invitation.ToResponse();
        }
    }
}