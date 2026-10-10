using Gam3eya.Application.Common.Exceptions;
using Gam3eya.Application.Common.Interfaces;
using Gam3eya.Application.Features.Notifications.Common;
using Gam3eya.Application.Features.Subscriptions.Common;
using Gam3eya.Application.Features.Subscriptions.Dtos;
using Gam3eya.Domain.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Gam3eya.Application.Features.Subscriptions.Commands.CancelSubscription
{
    public record CancelSubscriptionCommand : IRequest<SubscriptionResponse>;

    /// <summary>
    /// Manual-renewal model, so "cancel" only means "don't remind/renew
    /// me" - it never revokes access early. The already-paid-for period
    /// keeps working normally; SendSubscriptionExpiryRemindersCommand
    /// downgrades to the free plan once CurrentPeriodEnd actually arrives,
    /// same as if the user had simply let it lapse without canceling.
    /// </summary>
    public class CancelSubscriptionCommandHandler : IRequestHandler<CancelSubscriptionCommand, SubscriptionResponse>
    {
        private static readonly Status[] TerminalGroupStatuses = [Status.Completed, Status.Cancelled];

        private readonly IUnitOfWork _unitOfWork;
        private readonly ICurrentUserService _currentUser;

        public CancelSubscriptionCommandHandler(IUnitOfWork unitOfWork, ICurrentUserService currentUser)
        {
            _unitOfWork = unitOfWork;
            _currentUser = currentUser;
        }

        public async Task<SubscriptionResponse> Handle(CancelSubscriptionCommand request, CancellationToken cancellationToken)
        {
            var userId = _currentUser.UserId
                ?? throw new UnauthorizedAccessException("Authentication is required.");

            var subscription = await SubscriptionLimitGuard.GetOrCreateAsync(_unitOfWork, userId, cancellationToken);

            if (subscription.Plan.IsDefault)
            {
                throw new ConflictException("أنت بالفعل على الباقة المجانية - لا يوجد اشتراك مدفوع لإلغائه.");
            }

            if (subscription.Status == SubscriptionStatus.Canceled)
            {
                throw new ConflictException("الاشتراك ملغى بالفعل.");
            }

            subscription.Status = SubscriptionStatus.Canceled;
            subscription.CanceledAt = DateTime.UtcNow;

            _unitOfWork.Repository<Domain.Entities.Subscription>().Update(subscription);

            await NotificationDispatcher.NotifyAsync(
                _unitOfWork,
                userId,
                title: "تم إلغاء الاشتراك",
                message: $"تم إلغاء تجديد باقة \"{subscription.Plan.Name}\". هتفضل تقدر تستخدمها لحد {subscription.CurrentPeriodEnd:yyyy-MM-dd}، وبعدها هترجع تلقائيًا للباقة المجانية.",
                type: NotificationType.System,
                cancellationToken);

            await _unitOfWork.SaveChangesAsync(cancellationToken);

            var activeGroupsCount = await _unitOfWork.Repository<Domain.Entities.GroupMember>()
                .Query()
                .Where(m => m.UserId == userId
                            && m.Role == GroupMemberRole.Owner
                            && m.Status != GroupMemberStatus.Withdrawn
                            && !TerminalGroupStatuses.Contains(m.Group.Status))
                .Select(m => m.GroupId)
                .Distinct()
                .CountAsync(cancellationToken);

            return subscription.ToResponse(activeGroupsCount);
        }
    }
}
