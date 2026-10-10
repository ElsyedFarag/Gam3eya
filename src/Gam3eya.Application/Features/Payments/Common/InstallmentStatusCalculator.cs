using Gam3eya.Domain.Common;
using Gam3eya.Domain.Entities;
using Gam3eya.Domain.Enums;

namespace Gam3eya.Application.Features.Payments.Common
{
    /// <summary>
    /// Recomputes an Installment's Status/PaidAt purely from its current
    /// PaidAmount vs. Amount/DueDate. Used after both applying a payment
    /// allocation and undoing one on reversal, so the two code paths can
    /// never disagree on what "Paid"/"PartiallyPaid"/"Overdue" means.
    /// Cancelled installments are left untouched - allocation onto a
    /// cancelled installment is rejected earlier, so this never needs to
    /// move an installment into/out of Cancelled.
    /// </summary>
    public static class InstallmentStatusCalculator
    {
        public static void Recalculate(Installment installment, DateTime utcNow)
        {
            if (installment.Status == InstallmentStatus.Cancelled)
            {
                return;
            }

            if (installment.PaidAmount >= installment.Amount)
            {
                installment.Status = InstallmentStatus.Paid;
                installment.PaidAt ??= utcNow;
                return;
            }

            installment.PaidAt = null;

            if (installment.PaidAmount > 0)
            {
                installment.Status = InstallmentStatus.PartiallyPaid;
                return;
            }

            installment.Status = CairoTime.HasCairoDayElapsed(installment.DueDate, utcNow)
                ? InstallmentStatus.Overdue
                : InstallmentStatus.Pending;
        }
    }
}
