using Gam3eya.Application.Features.Payouts.Dtos;

namespace Gam3eya.Application.Features.Payouts.Common
{
    public static class PayoutMappingExtensions
    {
        public static PayoutResponse ToResponse(this Domain.Entities.Payout payout)
        {
            return new PayoutResponse(
                payout.Id,
                payout.GroupId,
                payout.GroupCycleId,
                payout.GroupCycle?.CycleNumber ?? 0,
                payout.BeneficiaryMemberId,
                payout.BeneficiaryMember?.UserId ?? Guid.Empty,
                payout.BeneficiaryMember?.User?.FirstName,
                payout.BeneficiaryMember?.User?.LastName,
                payout.Amount,
                payout.PayoutDate,
                payout.Status.ToString(),
                payout.PaymentMethod.ToString(),
                payout.ReferenceNumber,
                payout.Notes,
                payout.RecipientWalletNumber,
                payout.RecordedByUserId,
                payout.RecordedByUser is null
                    ? null
                    : $"{payout.RecordedByUser.FirstName} {payout.RecordedByUser.LastName}".Trim(),
                payout.CancelledAt,
                payout.CancellationReason,
                payout.CreatedAt,
                payout.UpdatedAt);
        }
    }
}
