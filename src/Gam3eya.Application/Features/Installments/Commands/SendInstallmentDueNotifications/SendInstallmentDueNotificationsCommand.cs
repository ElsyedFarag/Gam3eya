using Gam3eya.Application.Common.Interfaces;
using Gam3eya.Application.Features.Notifications.Common;
using Gam3eya.Domain.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;
namespace Gam3eya.Application.Features.Installments.Commands.SendInstallmentDueNotifications
{
    public record InstallmentNotificationSweepResult(int RemindersSent, int DueNotificationsSent);

    /// <summary>
    /// System-triggered sweep, not a user action - no validator/authorization
    /// guard on purpose (same shape as MarkOverdueInstallmentsCommand). Two
    /// separate notices per Installment, each sent at most once:
    ///   1. A reminder a few days *before* DueDate.
    ///   2. A notice the moment DueDate has actually arrived/passed.
    /// Idempotency comes from Installment.ReminderSentAt/DueNotificationSentAt
    /// - once set, that installment is never notified again for that kind of
    /// notice, so re-running this sweep on every tick of the background
    /// service never spams a member with duplicates.
    /// </summary>
    public record SendInstallmentDueNotificationsCommand : IRequest<InstallmentNotificationSweepResult>;

    public class SendInstallmentDueNotificationsCommandHandler
        : IRequestHandler<SendInstallmentDueNotificationsCommand, InstallmentNotificationSweepResult>
    {
        // Documented default (same spirit as GetDashboardQuery's 7-day
        // "upcoming" window) since the requirements don't pin down the
        // exact lead time for a reminder.
        private const int ReminderWindowDays = 3;

        private static readonly InstallmentStatus[] NotifiableStatuses =
        [
            InstallmentStatus.Pending,
            InstallmentStatus.PartiallyPaid,
            InstallmentStatus.Overdue
        ];

        private static readonly Status[] DeadGroupStatuses = [Status.Cancelled, Status.Completed];

        private readonly IUnitOfWork _unitOfWork;

        public SendInstallmentDueNotificationsCommandHandler(IUnitOfWork unitOfWork)
        {
            _unitOfWork = unitOfWork;
        }

        public async Task<InstallmentNotificationSweepResult> Handle(
            SendInstallmentDueNotificationsCommand request,
            CancellationToken cancellationToken)
        {
            var utcNow = DateTime.UtcNow;
            var repo = _unitOfWork.Repository<Domain.Entities.Installment>();

            var remindersSent = await SendRemindersAsync(repo, utcNow, cancellationToken);
            var dueNotificationsSent = await SendDueNotificationsAsync(repo, utcNow, cancellationToken);

            if (remindersSent > 0 || dueNotificationsSent > 0)
            {
                await _unitOfWork.SaveChangesAsync(cancellationToken);
            }

            return new InstallmentNotificationSweepResult(remindersSent, dueNotificationsSent);
        }

        /// <summary>
        /// "قبل ميعاد الدفع": installments not yet due, but due within the
        /// reminder window, that have never had a reminder sent.
        /// </summary>
        private async Task<int> SendRemindersAsync(
            IRepository<Domain.Entities.Installment> repo,
            DateTime utcNow,
            CancellationToken cancellationToken)
        {
            var reminderCutoff = utcNow.AddDays(ReminderWindowDays);

            var candidates = await repo.Query()
                .Where(i => NotifiableStatuses.Contains(i.Status)
                            && i.ReminderSentAt == null
                            && i.DueDate > utcNow
                            && i.DueDate <= reminderCutoff
                            && !DeadGroupStatuses.Contains(i.Group.Status))
                .Include(i => i.Group)
                .Include(i => i.GroupMember)
                .ToListAsync(cancellationToken);

            foreach (var installment in candidates)
            {
                await NotificationDispatcher.NotifyAsync(
                    _unitOfWork,
                    installment.GroupMember.UserId,
                    title: "تذكير بموعد قسط قريب",
                    message: $"قسطك بقيمة {installment.Amount} في جمعية \"{installment.Group.Name}\" " +
                             $"مستحق بتاريخ {installment.DueDate:yyyy-MM-dd}. برجاء السداد قبل الموعد.",
                    type: NotificationType.Installment,
                    cancellationToken);

                await ExternalMessageDispatcher.EnqueueAsync(
                    _unitOfWork,
                    installment.GroupMember.UserId,
                    $"تذكير: قسطك بقيمة {installment.Amount} في جمعية \"{installment.Group.Name}\" " +
                    $"مستحق بتاريخ {installment.DueDate:yyyy-MM-dd}.",
                    cancellationToken);

                await PushNotificationDispatcher.EnqueueAsync(
                    _unitOfWork,
                    installment.GroupMember.UserId,
                    title: "تذكير بموعد قسط قريب",
                    body: $"قسطك بقيمة {installment.Amount} في جمعية \"{installment.Group.Name}\" مستحق بتاريخ {installment.DueDate:yyyy-MM-dd}.",
                    url: "/installments/upcoming",
                    cancellationToken);

                installment.ReminderSentAt = utcNow;
                repo.Update(installment);
            }

            return candidates.Count;
        }

        /// <summary>
        /// "عند وقت الدفع": installments whose DueDate has arrived (or
        /// already passed without ever being notified - e.g. the sweep was
        /// down, or the installment only just turned Overdue) that have
        /// never had a due-date notice sent.
        /// </summary>
        private async Task<int> SendDueNotificationsAsync(
            IRepository<Domain.Entities.Installment> repo,
            DateTime utcNow,
            CancellationToken cancellationToken)
        {
            var candidates = await repo.Query()
                .Where(i => NotifiableStatuses.Contains(i.Status)
                            && i.DueNotificationSentAt == null
                            && i.DueDate <= utcNow
                            && !DeadGroupStatuses.Contains(i.Group.Status))
                .Include(i => i.Group)
                .Include(i => i.GroupMember)
                .ToListAsync(cancellationToken);

            foreach (var installment in candidates)
            {
                await NotificationDispatcher.NotifyAsync(
                    _unitOfWork,
                    installment.GroupMember.UserId,
                    title: "حان موعد سداد القسط",
                    message: $"حان موعد سداد قسطك بقيمة {installment.Amount} في جمعية \"{installment.Group.Name}\". " +
                             "برجاء السداد في أقرب وقت.",
                    type: NotificationType.Installment,
                    cancellationToken);

                await ExternalMessageDispatcher.EnqueueAsync(
                    _unitOfWork,
                    installment.GroupMember.UserId,
                    $"حان موعد سداد قسطك بقيمة {installment.Amount} في جمعية \"{installment.Group.Name}\".",
                    cancellationToken);

                installment.DueNotificationSentAt = utcNow;
                repo.Update(installment);
            }

            return candidates.Count;
        }
    }
}
