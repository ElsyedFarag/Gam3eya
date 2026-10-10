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

namespace Gam3eya.Application.Features.Admin.Commands.AdminSetUserSubscription
{
    public record AdminSetUserSubscriptionCommand(Guid UserId, AdminSetUserSubscriptionRequest Request)
        : IRequest<AdminSubscriptionListItem>;

    public class AdminSetUserSubscriptionCommandValidator : AbstractValidator<AdminSetUserSubscriptionCommand>
    {
        public AdminSetUserSubscriptionCommandValidator()
        {
            RuleFor(x => x.UserId).NotEmpty();
            RuleFor(x => x.Request.PlanId).NotEmpty();
            RuleFor(x => x.Request.CurrentPeriodEnd)
                .GreaterThan(DateTime.UtcNow)
                .WithMessage("تاريخ نهاية الفترة لازم يكون في المستقبل.");
        }
    }

    /// <summary>
    /// The admin-side equivalent of a successful Paymob checkout, minus
    /// the actual payment - grants, upgrades, downgrades, or extends one
    /// user's subscription directly (comping an account, correcting a
    /// support issue, activating a manually-collected/offline payment).
    /// Always leaves the subscription Active; use
    /// AdminCancelUserSubscriptionCommand to force it into Canceled instead.
    /// </summary>
    public class AdminSetUserSubscriptionCommandHandler
        : IRequestHandler<AdminSetUserSubscriptionCommand, AdminSubscriptionListItem>
    {
        private readonly IUnitOfWork _unitOfWork;
        private readonly ICurrentUserService _currentUser;

        public AdminSetUserSubscriptionCommandHandler(IUnitOfWork unitOfWork, ICurrentUserService currentUser)
        {
            _unitOfWork = unitOfWork;
            _currentUser = currentUser;
        }

        public async Task<AdminSubscriptionListItem> Handle(
            AdminSetUserSubscriptionCommand command,
            CancellationToken cancellationToken)
        {
            if (!GroupAuthorizationGuard.IsSuperAdmin(_currentUser))
            {
                throw new UnauthorizedAccessException("تعديل اشتراك مستخدم مقصور على المشرف العام (SuperAdmin).");
            }

            var user = await _unitOfWork.Repository<ApplicationUser>()
                .GetByIdAsync(command.UserId, cancellationToken)
                ?? throw new NotFoundException("User", command.UserId);

            var plan = await _unitOfWork.Repository<Plan>()
                .GetByIdAsync(command.Request.PlanId, cancellationToken)
                ?? throw new NotFoundException("Plan", command.Request.PlanId);

            if (!plan.IsActive && !plan.IsDefault)
            {
                throw new ConflictException("لا يمكن تعيين مستخدم على باقة معطّلة - فعّل الباقة أولًا.");
            }

            // GetOrCreateAsync so this also works the first time an admin
            // touches a user who never had a Subscription row yet.
            var subscription = await SubscriptionLimitGuard.GetOrCreateAsync(_unitOfWork, command.UserId, cancellationToken);

            var before = new
            {
                PlanId = subscription.PlanId,
                Status = subscription.Status.ToString(),
                BillingCycle = subscription.BillingCycle.ToString(),
                subscription.CurrentPeriodEnd,
            };

            subscription.PlanId = plan.Id;
            subscription.Plan = plan;
            subscription.BillingCycle = command.Request.BillingCycle;
            subscription.Status = SubscriptionStatus.Active;
            subscription.CurrentPeriodStart = DateTime.UtcNow;
            subscription.CurrentPeriodEnd = command.Request.CurrentPeriodEnd;
            subscription.CanceledAt = null;
            subscription.ExpiryReminderSentAt = null;

            _unitOfWork.Repository<Subscription>().Update(subscription);

            await NotificationDispatcher.NotifyAsync(
                _unitOfWork,
                command.UserId,
                title: "تم تحديث باقة اشتراكك",
                message: $"قام أحد المشرفين بتعيينك على باقة \"{plan.Name}\" حتى {command.Request.CurrentPeriodEnd:yyyy-MM-dd}.",
                type: NotificationType.System,
                cancellationToken);

            await AdminAuditLogger.LogAsync(
                _unitOfWork, _currentUser,
                action: "SubscriptionSetByAdmin",
                entityName: nameof(Subscription),
                entityId: subscription.Id,
                oldValues: before,
                newValues: new
                {
                    AffectedUserId = command.UserId,
                    PlanId = plan.Id,
                    PlanCode = plan.Code,
                    Status = subscription.Status.ToString(),
                    BillingCycle = subscription.BillingCycle.ToString(),
                    subscription.CurrentPeriodEnd,
                },
                cancellationToken);

            await _unitOfWork.SaveChangesAsync(cancellationToken);

            return new AdminSubscriptionListItem(
                subscription.Id,
                user.Id,
                $"{user.FirstName} {user.LastName}",
                user.Email ?? string.Empty,
                plan.Id,
                plan.Name,
                plan.Code,
                subscription.Status.ToString(),
                subscription.BillingCycle.ToString(),
                subscription.CurrentPeriodStart,
                subscription.CurrentPeriodEnd,
                subscription.CanceledAt,
                subscription.CreatedAt);
        }
    }
}
