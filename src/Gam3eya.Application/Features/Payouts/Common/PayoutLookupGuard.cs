using Gam3eya.Application.Common.Exceptions;
using Gam3eya.Application.Common.Interfaces;

namespace Gam3eya.Application.Features.Payouts.Common
{
    /// <summary>
    /// Lookup shared by the Payouts handlers that aren't scoped by a
    /// {groupId} route segment (GET /api/payouts/{id}, POST
    /// /api/payouts/{id}/pay, POST /api/payouts/{id}/cancel). Each caller
    /// still has to pass the resolved GroupId through
    /// <c>GroupAuthorizationGuard</c> before returning or mutating any
    /// data, mirroring PaymentLookupGuard/InstallmentLookupGuard.
    /// </summary>
    public static class PayoutLookupGuard
    {
        public static async Task<Domain.Entities.Payout> GetByIdAsync(
            IUnitOfWork unitOfWork,
            Guid payoutId,
            CancellationToken cancellationToken)
        {
            var payout = await unitOfWork.Repository<Domain.Entities.Payout>()
                .SingleOrDefaultAsync(p => p.Id == payoutId, cancellationToken);

            return payout ?? throw new NotFoundException("Payout", payoutId);
        }
    }
}
