using System.Text.Json;
using Gam3eya.Application.Features.CashPaymentRequests.Dtos;
using Gam3eya.Application.Features.Payments.Dtos;

namespace Gam3eya.Application.Features.CashPaymentRequests.Common
{
    public static class CashPaymentRequestMappingExtensions
    {
        public static CashPaymentRequestResponse ToResponse(
            this Domain.Entities.CashPaymentRequest request,
            IReadOnlyDictionary<Guid, int>? cycleNumbersByInstallmentId = null)
        {
            var allocationItems = JsonSerializer
                .Deserialize<List<PaymentAllocationRequestItem>>(request.AllocationsJson)
                ?? [];

            var allocations = allocationItems
                .Select(a => new CashPaymentRequestAllocationResponse(
                    a.InstallmentId,
                    cycleNumbersByInstallmentId is not null
                        && cycleNumbersByInstallmentId.TryGetValue(a.InstallmentId, out var cycleNumber)
                        ? cycleNumber
                        : 0,
                    a.Amount))
                .ToList();

            return new CashPaymentRequestResponse(
                request.Id,
                request.GroupId,
                request.Group?.Name ?? string.Empty,
                request.Group?.Currency.ToString() ?? "EGP",
                request.GroupMemberId,
                request.GroupMember?.User?.FirstName,
                request.GroupMember?.User?.LastName,
                request.RequestedByUserId,
                request.RequestedByUser is null
                    ? null
                    : $"{request.RequestedByUser.FirstName} {request.RequestedByUser.LastName}".Trim(),
                request.Amount,
                request.Notes,
                request.Status.ToString(),
                allocations,
                request.PaymentId,
                request.ConfirmedByUserId,
                request.ConfirmedByUser is null
                    ? null
                    : $"{request.ConfirmedByUser.FirstName} {request.ConfirmedByUser.LastName}".Trim(),
                request.ConfirmedAt,
                request.RejectedByUserId,
                request.RejectedByUser is null
                    ? null
                    : $"{request.RejectedByUser.FirstName} {request.RejectedByUser.LastName}".Trim(),
                request.RejectedAt,
                request.RejectionReason,
                request.CancelledAt,
                request.CreatedAt);
        }
    }
}
