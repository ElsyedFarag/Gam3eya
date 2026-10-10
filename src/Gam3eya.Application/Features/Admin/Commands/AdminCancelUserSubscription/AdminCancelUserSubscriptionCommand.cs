using Gam3eya.Application.Features.Admin.Common;
using FluentValidation;
using Gam3eya.Application.Common.Exceptions;
using Gam3eya.Application.Common.Interfaces;
using Gam3eya.Application.Features.Admin.Dtos;
using Gam3eya.Application.Features.Group.Common;
using Gam3eya.Application.Features.Notifications.Common;
using Gam3eya.Application.Features.Subscriptions.Common;
using Gam3eya.Domain.Entities;
using Gam3eya.Domain.Enums;
using MediatR;

namespace Gam3eya.Application.Features.Admin.Commands.AdminCancelUserSubscription
{
    public record AdminCancelUserSubscriptionCommand(Guid UserId) : IRequest<AdminSubscriptionListItem>;

    public class AdminCancelUserSubscriptionCommandValidator : AbstractValidator<AdminCancelUserSubscriptionCommand>
    {
        public AdminCancelUserSubscriptionCommandValidator()
        {
            RuleFor(x => x.UserId).NotEmpty();
        }
    }

    /// <summary>
    /// Same "stop renewal, don't revoke the already-paid period early"
    /// semantics as the self-service CancelSubscriptionCommand, just
    /// triggered by an admin on someone else's account (e.g. handling a
    /// refund request or a fraud/chargeback case) instead of the user
    /// themselves.
    /// </summary>
    public class AdminCancelUserSubscriptionCommandHandler
        : IRequestHandler<AdminCancelUserSubscriptionCommand, AdminSubscriptionListItem>
    {
        private readonly IUnitOfWork _unitOfWork;
        private readonly ICurrentUserService _currentUser;

        public AdminCancelUserSubscriptionCommandHandler(IUnitOfWork unitOfWork, ICurrentUserService currentUser)
        {
            _unitOfWork = unitOfWork;
            _currentUser = currentUser;
        }

        public async Task<AdminSubscriptionListItem> Handle(
            AdminCancelUserSubscriptionCommand command,
            CancellationToken cancellationToken)
        {
            if (!GroupAuthorizationGuard.IsSuperAdmin(_currentUser))
            {
                throw new UnauthorizedAccessException("إلغاء اشتراك مستخدم مقصور على المشرف العام (SuperAdmin).");
            }

            var user = await _unitOfWork.Repository<ApplicationUser>()
                .GetByIdAsync(command.UserId, cancellationToken)
                ?? throw new NotFoundException("User", command.UserId);

            var subscription = await SubscriptionLimitGuard.GetOrCreateAsync(_unitOfWork, command.UserId, cancellationToken);

            if (subscription.Plan.IsDefault)
            {
                throw new ConflictException("المستخدم بالفعل على الباقة المجانية - لا يوجد اشتراك مدفوع لإلغائه.");
            }

            if (subscription.Status == SubscriptionStatus.Canceled)
            {
                throw new ConflictException("الاشتراك ملغى بالفعل.");
            }

            subscription.Status = SubscriptionStatus.Canceled;
            subscription.CanceledAt = DateTime.UtcNow;

            _unitOfWork.Repository<Subscription>().Update(subscription);

            await NotificationDispatcher.NotifyAsync(
                _unitOfWork,
                command.UserId,
                title: "تم إلغاء اشتراكك",
                message: $"قام أحد المشرفين بإلغاء تجديد باقة \"{subscription.Plan.Name}\" الخاصة بك. هتفضل تقدر تستخدمها لحد {subscription.CurrentPeriodEnd:yyyy-MM-dd}.",
                type: NotificationType.System,
                cancellationToken);

            await AdminAuditLogger.LogAsync(
                _unitOfWork, _currentUser,
                action: "SubscriptionCanceledByAdmin",
                entityName: nameof(Subscription),
                entityId: subscription.Id,
                oldValues: new { Status = SubscriptionStatus.Active.ToString() },
                newValues: new
                {
                    AffectedUserId = command.UserId,
                    PlanCode = subscription.Plan.Code,
                    Status = subscription.Status.ToString(),
                    subscription.CurrentPeriodEnd,
                },
                cancellationToken);

            await _unitOfWork.SaveChangesAsync(cancellationToken);

            return new AdminSubscriptionListItem(
                subscription.Id,
                user.Id,
                $"{user.FirstName} {user.LastName}",
                user.Email ?? string.Empty,
                subscription.PlanId,
                subscription.Plan.Name,
                subscription.Plan.Code,
                subscription.Status.ToString(),
                subscription.BillingCycle.ToString(),
                subscription.CurrentPeriodStart,
                subscription.CurrentPeriodEnd,
                subscription.CanceledAt,
                subscription.CreatedAt);
        }
    }
}
