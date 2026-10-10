using Gam3eya.Application.Common.Interfaces;
using Gam3eya.Application.Features.Notifications.Common;
using Gam3eya.Application.Features.Subscriptions.Common;
using Gam3eya.Domain.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Gam3eya.Application.Features.Subscriptions.Commands.SendSubscriptionExpiryReminders
{
    public record SubscriptionExpirySweepResult(int RemindersSent, int Downgraded);

    /// <summary>
    /// System-triggered sweep, not a user action - no validator/authorization
    /// guard, same shape as SendInstallmentDueNotificationsCommand. Two
    /// independent passes:
    ///   1. Reminder: a paid subscription whose period ends within
    ///      ReminderWindowDays gets a single "renew soon" notice - this is
    ///      the whole point of the manual-renewal model (no auto-charge,
    ///      so the user has to be told).
    ///   2. Expiry: a paid subscription whose period has actually ended
    ///      (whether it was explicitly canceled or just never renewed) is
    ///      downgraded back to the default (free) plan.
    /// Idempotency comes from Subscription.ExpiryReminderSentAt for the
    /// reminder pass, and from the plan actually being swapped for the
    /// expiry pass (a Subscription already on the default plan never
    /// matches its query again).
    /// </summary>
    public record SendSubscriptionExpiryRemindersCommand : IRequest<SubscriptionExpirySweepResult>;

    public class SendSubscriptionExpiryRemindersCommandHandler
        : IRequestHandler<SendSubscriptionExpiryRemindersCommand, SubscriptionExpirySweepResult>
    {
        private const int ReminderWindowDays = 3;

        private readonly IUnitOfWork _unitOfWork;

        public SendSubscriptionExpiryRemindersCommandHandler(IUnitOfWork unitOfWork)
        {
            _unitOfWork = unitOfWork;
        }

        public async Task<SubscriptionExpirySweepResult> Handle(
            SendSubscriptionExpiryRemindersCommand request,
            CancellationToken cancellationToken)
        {
            var utcNow = DateTime.UtcNow;
            var repo = _unitOfWork.Repository<Domain.Entities.Subscription>();

            var remindersSent = await SendRemindersAsync(repo, utcNow, cancellationToken);
            var downgraded = await DowngradeExpiredAsync(repo, utcNow, cancellationToken);

            if (remindersSent > 0 || downgraded > 0)
            {
                await _unitOfWork.SaveChangesAsync(cancellationToken);
            }

            return new SubscriptionExpirySweepResult(remindersSent, downgraded);
        }

        private async Task<int> SendRemindersAsync(
            IRepository<Domain.Entities.Subscription> repo,
            DateTime utcNow,
            CancellationToken cancellationToken)
        {
            var reminderCutoff = utcNow.AddDays(ReminderWindowDays);

            var candidates = await repo.Query()
                .Include(s => s.Plan)
                .Where(s => !s.Plan.IsDefault
                            && s.Status == SubscriptionStatus.Active
                            && s.ExpiryReminderSentAt == null
                            && s.CurrentPeriodEnd > utcNow
                            && s.CurrentPeriodEnd <= reminderCutoff)
                .ToListAsync(cancellationToken);

            foreach (var subscription in candidates)
            {
                await NotificationDispatcher.NotifyAsync(
                    _unitOfWork,
                    subscription.UserId,
                    title: "اشتراكك قرب يخلص",
                    message: $"باقة \"{subscription.Plan.Name}\" هتنتهي بتاريخ {subscription.CurrentPeriodEnd:yyyy-MM-dd}. " +
                             "جدد اشتراكك عشان تفضل مستفيد من كل مميزات الباقة.",
                    type: NotificationType.System,
                    cancellationToken);

                await ExternalMessageDispatcher.EnqueueAsync(
                    _unitOfWork,
                    subscription.UserId,
                    $"اشتراكك في \"{subscription.Plan.Name}\" هينتهي بتاريخ {subscription.CurrentPeriodEnd:yyyy-MM-dd}. جدده من التطبيق.",
                    cancellationToken);

                subscription.ExpiryReminderSentAt = utcNow;
                repo.Update(subscription);
            }

            return candidates.Count;
        }

        private async Task<int> DowngradeExpiredAsync(
            IRepository<Domain.Entities.Subscription> repo,
            DateTime utcNow,
            CancellationToken cancellationToken)
        {
            var candidates = await repo.Query()
                .Include(s => s.Plan)
                .Where(s => !s.Plan.IsDefault
                            && s.Status != SubscriptionStatus.Expired
                            && s.CurrentPeriodEnd <= utcNow)
                .ToListAsync(cancellationToken);

            if (candidates.Count == 0)
            {
                return 0;
            }

            var defaultPlan = await SubscriptionLimitGuard.GetDefaultPlanAsync(_unitOfWork, cancellationToken);

            foreach (var subscription in candidates)
            {
                var previousPlanName = subscription.Plan.Name;

                subscription.PlanId = defaultPlan.Id;
                subscription.Plan = defaultPlan;
                subscription.Status = SubscriptionStatus.Expired;
                subscription.BillingCycle = BillingCycle.Monthly;
                subscription.CurrentPeriodStart = utcNow;
                subscription.CurrentPeriodEnd = utcNow.AddYears(100);
                subscription.CanceledAt = null;
                subscription.ExpiryReminderSentAt = null;

                repo.Update(subscription);

                await NotificationDispatcher.NotifyAsync(
                    _unitOfWork,
                    subscription.UserId,
                    title: "انتهى اشتراكك المدفوع",
                    message: $"انتهت باقة \"{previousPlanName}\" ولم يتم تجديدها، فتم تحويل حسابك تلقائيًا للباقة المجانية. " +
                             "لو عايز ترجع للباقة المدفوعة تقدر تجدد اشتراكك في أي وقت.",
                    type: NotificationType.System,
                    cancellationToken);

                await ExternalMessageDispatcher.EnqueueAsync(
                    _unitOfWork,
                    subscription.UserId,
                    $"انتهت باقة \"{previousPlanName}\" ولم يتم تجديدها - تم تحويل حسابك للباقة المجانية.",
                    cancellationToken);
            }

            return candidates.Count;
        }
    }
}
