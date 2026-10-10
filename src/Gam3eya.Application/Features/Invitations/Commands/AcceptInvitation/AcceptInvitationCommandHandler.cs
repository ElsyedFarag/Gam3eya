using FluentValidation;
using Gam3eya.Application.Common.Exceptions;
using Gam3eya.Application.Common.Interfaces;
using Gam3eya.Application.Features.Kyc.Common;
using Gam3eya.Application.Features.Members.Common;
using Gam3eya.Application.Features.Members.Dtos;
using Gam3eya.Application.Features.Notifications.Common;
using Gam3eya.Application.Features.Subscriptions.Common;
using Gam3eya.Domain.Enums;
using MediatR;

namespace Gam3eya.Application.Features.Invitations.Commands.AcceptInvitation
{
    public record AcceptInvitationCommand(
        string Token
    ) : IRequest<GroupMemberResponse>;

    public class AcceptInvitationCommandValidator
        : AbstractValidator<AcceptInvitationCommand>
    {
        public AcceptInvitationCommandValidator()
        {
            RuleFor(x => x.Token)
                .NotEmpty()
                .WithMessage("توكن الدعوة مطلوب.");
        }
    }

    public class AcceptInvitationCommandHandler
        : IRequestHandler<AcceptInvitationCommand, GroupMemberResponse>
    {
        private readonly IUnitOfWork _unitOfWork;
        private readonly ICurrentUserService _currentUser;

        public AcceptInvitationCommandHandler(
            IUnitOfWork unitOfWork,
            ICurrentUserService currentUser)
        {
            _unitOfWork = unitOfWork;
            _currentUser = currentUser;
        }

        public async Task<GroupMemberResponse> Handle(
            AcceptInvitationCommand request,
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
                // Hide the invitation's existence from anyone it wasn't sent
                // to, same IDOR-protection approach used across the app.
                throw new NotFoundException("Invitation not found.");
            }

            if (invitation.Status != InvitationStatus.Pending)
            {
                throw new ConflictException(
                    $"هذه الدعوة لم تعد صالحة (الحالة الحالية: '{invitation.Status}').");
            }

            if (invitation.ExpiresAt < DateTime.UtcNow)
            {
                invitation.Status = InvitationStatus.Expired;

                await _unitOfWork.SaveChangesAsync(cancellationToken);

                throw new ConflictException("انتهت صلاحية هذه الدعوة.");
            }

            var group = await _unitOfWork
                .Repository<Domain.Entities.Group>()
                .GetByIdAsync(invitation.GroupId, cancellationToken)
                ?? throw new NotFoundException("Group", invitation.GroupId);

            if (group.Status is Status.Completed or Status.Cancelled)
            {
                throw new ConflictException(
                    $"لا يمكن الانضمام لجمعية في حالة '{group.Status}'.");
            }

            var existingMembership = await _unitOfWork
                .Repository<Domain.Entities.GroupMember>()
                .SingleOrDefaultAsync(
                    m =>
                        m.GroupId == invitation.GroupId &&
                        m.UserId == userId,
                    cancellationToken);

            if (existingMembership is not null &&
                existingMembership.Status != GroupMemberStatus.Withdrawn)
            {
                throw new ConflictException(
                    "أنت عضو بالفعل في هذه الجمعية.");
            }

            await SubscriptionLimitGuard.EnsureCanAddMemberAsync(_unitOfWork, invitation.GroupId, cancellationToken);

            await KycGuard.EnsureVerifiedForLargeGroupAsync(
                _unitOfWork, userId, group.ContributionAmount, cancellationToken);

            var existingOrders = (await _unitOfWork
                    .Repository<Domain.Entities.GroupMember>()
                    .FindAsync(
                        m =>
                            m.GroupId == invitation.GroupId &&
                            m.Status != GroupMemberStatus.Withdrawn,
                        cancellationToken))
                .Select(m => m.CollectionOrder)
                .ToList();

            var collectionOrder = existingOrders.Count == 0
                ? 1
                : existingOrders.Max() + 1;

            var member = new Domain.Entities.GroupMember
            {
                GroupId = invitation.GroupId,
                UserId = userId,
                Role = GroupMemberRole.Member,
                Status = GroupMemberStatus.Active,
                JoinDate = DateTime.UtcNow,
                CollectionOrder = collectionOrder,
                ContributionAmount = group.ContributionAmount,
            };

            await _unitOfWork
                .Repository<Domain.Entities.GroupMember>()
                .AddAsync(member, cancellationToken);

            invitation.Status = InvitationStatus.Accepted;

            var acceptingUser = await _unitOfWork
                .Repository<Domain.Entities.ApplicationUser>()
                .GetByIdAsync(userId, cancellationToken);

            var managerUserIds = (await _unitOfWork
                    .Repository<Domain.Entities.GroupMember>()
                    .FindAsync(
                        m =>
                            m.GroupId == invitation.GroupId &&
                            m.Status == GroupMemberStatus.Active &&
                            (m.Role == GroupMemberRole.Owner || m.Role == GroupMemberRole.Manager),
                        cancellationToken))
                .Select(m => m.UserId)
                .ToList();

            if (managerUserIds.Count > 0)
            {
                var accepterName = acceptingUser is null
                    ? "عضو جديد"
                    : $"{acceptingUser.FirstName} {acceptingUser.LastName}".Trim();

                await NotificationDispatcher.NotifyManyAsync(
                    _unitOfWork,
                    managerUserIds,
                    title: "قبول دعوة انضمام",
                    message: $"قام {accepterName} بقبول الدعوة والانضمام إلى جمعية \"{group.Name}\".",
                    type: Domain.Enums.NotificationType.Invitation,
                    cancellationToken);
            }

            await MemberAuditLogger.LogAsync(
                _unitOfWork,
                _currentUser,
                action: "MemberAdded",
                memberId: member.Id,
                oldValues: null,
                newValues: new
                {
                    member.GroupId,
                    member.UserId,
                    member.Role,
                    member.CollectionOrder,
                    member.ContributionAmount
                },
                cancellationToken);

            await _unitOfWork.SaveChangesAsync(cancellationToken);

            member.User = acceptingUser ?? member.User;

            return member.ToResponse();
        }
    }
}