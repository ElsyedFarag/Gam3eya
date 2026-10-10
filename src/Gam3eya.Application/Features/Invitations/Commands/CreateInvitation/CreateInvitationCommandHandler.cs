using FluentValidation;
using Gam3eya.Application.Common.Exceptions;
using Gam3eya.Application.Common.Interfaces;
using Gam3eya.Application.Features.Group.Common;
using Gam3eya.Application.Features.Notifications.Common;
using Gam3eya.Domain.Enums;
using MediatR;
using Microsoft.Extensions.Logging;

namespace Gam3eya.Application.Features.Invitations.Commands.CreateInvitation
{
    public record CreateInvitationCommand(
        Guid GroupId,
        Guid InvitedUserId
    ) : IRequest<Guid>;

    public class CreateInvitationCommandValidator
        : AbstractValidator<CreateInvitationCommand>
    {
        public CreateInvitationCommandValidator()
        {
            RuleFor(x => x.GroupId)
                .NotEmpty()
                .WithMessage("معرّف الجروب مطلوب.");

            RuleFor(x => x.InvitedUserId)
                .NotEmpty()
                .WithMessage("معرّف المستخدم المطلوب دعوته مطلوب.");
        }
    }

    public class CreateInvitationCommandHandler
        : IRequestHandler<CreateInvitationCommand, Guid>
    {
        private readonly IUnitOfWork _unitOfWork;
        private readonly ICurrentUserService _currentUser;
        private readonly IEmailService _emailService;
        private readonly ILogger<CreateInvitationCommandHandler> _logger;

        public CreateInvitationCommandHandler(
            IUnitOfWork unitOfWork,
            ICurrentUserService currentUser,
            IEmailService emailService,
            ILogger<CreateInvitationCommandHandler> logger)
        {
            _unitOfWork = unitOfWork;
            _currentUser = currentUser;
            _emailService = emailService;
            _logger = logger;
        }

        public async Task<Guid> Handle(
            CreateInvitationCommand request,
            CancellationToken cancellationToken)
        {
            await GroupAuthorizationGuard.EnsureCanManageAsync(
                _unitOfWork,
                _currentUser,
                request.GroupId,
                cancellationToken);

            var group = await _unitOfWork
                .Repository<Domain.Entities.Group>()
                .GetByIdAsync(
                    request.GroupId,
                    cancellationToken)
                ?? throw new NotFoundException(
                    "Group",
                    request.GroupId);

            if (group.Status is Status.Completed or Status.Cancelled)
            {
                throw new ConflictException(
                    $"لا يمكن إرسال دعوات لجمعية في حالة '{group.Status}'.");
            }

            var invitedUser = await _unitOfWork
                .Repository<Domain.Entities.ApplicationUser>()
                .GetByIdAsync(
                    request.InvitedUserId,
                    cancellationToken)
                ?? throw new NotFoundException(
                    "User",
                    request.InvitedUserId);

            var isMember = await _unitOfWork
                .Repository<Domain.Entities.GroupMember>()
                .AnyAsync(
                    x =>
                        x.GroupId == request.GroupId &&
                        x.UserId == request.InvitedUserId &&
                        x.Status != GroupMemberStatus.Withdrawn,
                    cancellationToken);

            if (isMember)
            {
                throw new ConflictException(
                    "هذا المستخدم عضو بالفعل في الجمعية.");
            }

            var existingInvitation = await _unitOfWork
                .Repository<Domain.Entities.Invitation>()
                .SingleOrDefaultAsync(
                    x =>
                        x.GroupId == request.GroupId &&
                        x.InvitedUserId == request.InvitedUserId &&
                        x.Status == InvitationStatus.Pending,
                    cancellationToken);

            if (existingInvitation is not null)
            {
                throw new ConflictException(
                    "يوجد بالفعل دعوة معلقة لهذا المستخدم.");
            }

            var invitation = new Domain.Entities.Invitation
            {
                GroupId = request.GroupId,
                InvitedUserId = request.InvitedUserId,
                Token = Guid.NewGuid().ToString("N"),
                ExpiresAt = DateTime.UtcNow.AddDays(3),
                Status = InvitationStatus.Pending
            };

            await _unitOfWork
                .Repository<Domain.Entities.Invitation>()
                .AddAsync(
                    invitation,
                    cancellationToken);

            await NotificationDispatcher.NotifyAsync(
                _unitOfWork,
                invitedUser.Id,
                title: "دعوة جديدة للانضمام إلى جمعية",
                message: $"تمت دعوتك للانضمام إلى جمعية \"{group.Name}\".",
                type: NotificationType.Invitation,
                cancellationToken);

            await _unitOfWork.SaveChangesAsync(
                cancellationToken);

            // Sent after the invitation + notification are committed so a
            // transient SMTP failure can't roll back a successful invite -
            // the invitee still sees it in-app even if the email bounces.
            if (!string.IsNullOrWhiteSpace(invitedUser.Email))
            {
                try
                {
                    await _emailService.SendGroupInvitationAsync(
                        invitedUser.Email,
                        invitedUser.FirstName,
                        group.Name,
                        invitation.Token,
                        cancellationToken);
                }
                catch (Exception ex)
                {
                    // The comment above already explains why this must not
                    // roll anything back - it previously said so without
                    // actually catching the exception, so a real SMTP
                    // failure still turned a successful invite into an
                    // unhandled 500 for the caller. EmailService already
                    // logged the full exception; this just makes "this
                    // particular invitation's email never went out"
                    // independently discoverable.
                    _logger.LogWarning(
                        ex,
                        "[Invitations] Invitation {InvitationId} for GroupId={GroupId} was created, " +
                        "but its email notification could not be sent.",
                        invitation.Id, group.Id);
                }
            }

            return invitation.Id;
        }
    }
}