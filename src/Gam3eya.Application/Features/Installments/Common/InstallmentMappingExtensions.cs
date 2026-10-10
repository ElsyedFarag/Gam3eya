using Gam3eya.Application.Features.Installments.Dtos;

namespace Gam3eya.Application.Features.Installments.Common
{
    public static class InstallmentMappingExtensions
    {
        public static InstallmentResponse ToResponse(this Domain.Entities.Installment installment)
        {
            return new InstallmentResponse(
                installment.Id,
                installment.GroupId,
                installment.GroupCycleId,
                installment.GroupCycle?.CycleNumber ?? 0,
                installment.GroupMemberId,
                installment.GroupMember?.User?.FirstName,
                installment.GroupMember?.User?.LastName,
                installment.Amount,
                installment.PaidAmount,
                installment.RemainingAmount,
                installment.Status.ToString(),
                installment.DueDate,
                installment.PaidAt,
                installment.CreatedAt,
                installment.UpdatedAt);
        }
    }
}
