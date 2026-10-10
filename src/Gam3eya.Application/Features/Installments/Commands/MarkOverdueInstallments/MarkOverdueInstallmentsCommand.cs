using Gam3eya.Application.Common.Interfaces;
using Gam3eya.Application.Features.Notifications.Common;
using Gam3eya.Application.Features.Payments.Common;
using Gam3eya.Domain.Common;
using Gam3eya.Domain.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Gam3eya.Application.Features.Installments.Commands.MarkOverdueInstallments
{
    /// <summary>
    /// System-triggered sweep, not a user action - no validator/authorization
    /// guard on purpose. <see cref="InstallmentStatusCalculator"/> only ever
    /// runs from CreatePayment/ReversePayment, so an Installment nobody has
    /// touched since its DueDate passed stays stuck on Pending forever
    /// without something periodically re-evaluating it against "now". This
    /// command is that missing re-evaluation step; it's meant to be invoked
    /// on a recurring schedule (see the Infrastructure-layer background
    /// service that calls it) as well as being safely callable on demand.
    ///
    /// The moment an installment is confirmed Overdue is also exactly when
    /// any Active guarantor for that member should be told - that's the
    /// whole functional point of a guarantor existing, so it happens right
    /// here rather than needing a separate sweep.
    /// </summary>
    public record MarkOverdueInstallmentsCommand : IRequest<int>;

    public class MarkOverdueInstallmentsCommandHandler : IRequestHandler<MarkOverdueInstallmentsCommand, int>
    {
        private readonly IUnitOfWork _unitOfWork;

        public MarkOverdueInstallmentsCommandHandler(IUnitOfWork unitOfWork)
        {
            _unitOfWork = unitOfWork;
        }

        public async Task<int> Handle(MarkOverdueInstallmentsCommand request, CancellationToken cancellationToken)
        {
            var utcNow = DateTime.UtcNow;
            var repo = _unitOfWork.Repository<Domain.Entities.Installment>();

            // Computed once, outside the query, so it can be translated
            // into a plain SQL parameter comparison against DueDate.Date -
            // see CairoTime's doc comment for why this isn't simply
            // "i.DueDate < utcNow": that would mark an installment overdue
            // hours before its due day has actually finished in Cairo.
            var cairoToday = CairoTime.TodayInCairo(utcNow);

            // Only Pending installments ever need to flip forward here.
            // PartiallyPaid/Paid/Cancelled/already-Overdue are all left
            // alone - identical to what InstallmentStatusCalculator would
            // do, since a Pending installment always has PaidAmount == 0.
            var dueInstallments = await repo.Query()
                .Where(i => i.Status == InstallmentStatus.Pending && i.DueDate.Date < cairoToday)
                .Include(i => i.Group)
                .Include(i => i.GroupMember).ThenInclude(m => m.User)
                .ToListAsync(cancellationToken);

            foreach (var installment in dueInstallments)
            {
                InstallmentStatusCalculator.Recalculate(installment, utcNow);
                repo.Update(installment);

                if (installment.Status == InstallmentStatus.Overdue)
                {
                    await NotifyActiveGuarantorsAsync(installment, cancellationToken);
                }
            }

            if (dueInstallments.Count > 0)
            {
                await _unitOfWork.SaveChangesAsync(cancellationToken);
            }

            return dueInstallments.Count;
        }

        private async Task NotifyActiveGuarantorsAsync(
            Domain.Entities.Installment installment,
            CancellationToken cancellationToken)
        {
            var guarantorUserIds = await _unitOfWork.Repository<Domain.Entities.Guarantor>()
                .Query()
                .Where(g => g.GroupMemberId == installment.GroupMemberId && g.Status == GuarantorStatus.Active)
                .Select(g => g.GuarantorUserId)
                .ToListAsync(cancellationToken);

            if (guarantorUserIds.Count == 0)
            {
                return;
            }

            var memberName = installment.GroupMember.User is not null
                ? $"{installment.GroupMember.User.FirstName} {installment.GroupMember.User.LastName}"
                : "العضو الذي تضمنه";

            var message =
                $"{memberName} متأخر عن سداد قسط بقيمة {installment.Amount} في جمعية \"{installment.Group.Name}\" - " +
                "بصفتك ضامنًا، برجاء المتابعة.";

            foreach (var guarantorUserId in guarantorUserIds)
            {
                await NotificationDispatcher.NotifyAsync(
                    _unitOfWork,
                    guarantorUserId,
                    title: "تنبيه ضامن: تأخر في السداد",
                    message: message,
                    type: NotificationType.Installment,
                    cancellationToken);

                await ExternalMessageDispatcher.EnqueueAsync(
                    _unitOfWork, guarantorUserId, message, cancellationToken);
            }
        }
    }
}
