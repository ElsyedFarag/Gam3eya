using Gam3eya.Domain.Common;

namespace Gam3eya.Domain.Entities;

public class PaymentAllocation : BaseAuditableEntity
{
    public Guid PaymentId { get; set; }
    public Guid InstallmentId { get; set; }
    public decimal AllocatedAmount { get; set; }

    public Payment Payment { get; set; } = null!;
    public Installment Installment { get; set; } = null!;
}
