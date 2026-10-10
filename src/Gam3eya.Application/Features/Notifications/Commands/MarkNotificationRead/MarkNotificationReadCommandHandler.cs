using FluentValidation;
using Gam3eya.Application.Common.Interfaces;
using Gam3eya.Application.Features.Notifications.Common;
using Gam3eya.Application.Features.Notifications.Dtos;
using MediatR;

namespace Gam3eya.Application.Features.Notifications.Commands.MarkNotificationRead
{
    public record MarkNotificationReadCommand(Guid NotificationId) : IRequest<NotificationResponse>;

    public class MarkNotificationReadCommandValidator : AbstractValidator<MarkNotificationReadCommand>
    {
        public MarkNotificationReadCommandValidator()
        {
            RuleFor(x => x.NotificationId).NotEmpty().WithMessage("معرّف الإشعار مطلوب.");
        }
    }

    /// <summary>Idempotent: marking an already-read notification as read again is a no-op, not an error.</summary>
    public class MarkNotificationReadCommandHandler
        : IRequestHandler<MarkNotificationReadCommand, NotificationResponse>
    {
        private readonly IUnitOfWork _unitOfWork;
        private readonly ICurrentUserService _currentUser;

        public MarkNotificationReadCommandHandler(IUnitOfWork unitOfWork, ICurrentUserService currentUser)
        {
            _unitOfWork = unitOfWork;
            _currentUser = currentUser;
        }

        public async Task<NotificationResponse> Handle(
            MarkNotificationReadCommand request,
            CancellationToken cancellationToken)
        {
            var notification = await NotificationLookupGuard.GetOwnAsync(
                _unitOfWork, _currentUser, request.NotificationId, cancellationToken);

            if (!notification.IsRead)
            {
                notification.IsRead = true;
                notification.ReadAt = DateTime.UtcNow;

                _unitOfWork.Repository<Domain.Entities.Notification>().Update(notification);

                await _unitOfWork.SaveChangesAsync(cancellationToken);
            }

            return new NotificationResponse(
                notification.Id,
                notification.Title,
                notification.Message,
                notification.Type.ToString(),
                notification.IsRead,
                notification.CreatedAt,
                notification.ReadAt);
        }
    }
}
