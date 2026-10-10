using Gam3eya.Application.Features.Payments.Dtos;

namespace Gam3eya.Application.Features.Payments.Common
{
    public static class PaymentMappingExtensions
    {
        public static PaymentResponse ToResponse(this Domain.Entities.Payment payment)
        {
            var allocations = payment.PaymentAllocations
                .Select(a => new PaymentAllocationResponse(
                    a.Id,
                    a.InstallmentId,
                    a.Installment?.GroupCycle?.CycleNumber ?? 0,
                    a.AllocatedAmount))
                .ToList();

            return new PaymentResponse(
                payment.Id,
                payment.GroupId,
                payment.GroupMemberId,
                payment.GroupMember?.User?.FirstName,
                payment.GroupMember?.User?.LastName,
                payment.Amount,
                payment.PaymentDate,
                payment.PaymentMethod.ToString(),
                payment.ReferenceNumber,
                payment.Notes,
                payment.RecordedByUserId,
                payment.RecordedByUser is null
                    ? null
                    : $"{payment.RecordedByUser.FirstName} {payment.RecordedByUser.LastName}".Trim(),
                payment.IsReversed,
                payment.ReversedAt,
                payment.ReversalReason,
                allocations,
                payment.CreatedAt,
                payment.UpdatedAt);
        }
    }
}
