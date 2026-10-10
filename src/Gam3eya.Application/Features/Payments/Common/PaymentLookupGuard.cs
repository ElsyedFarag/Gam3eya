using Gam3eya.Application.Common.Exceptions;
using Gam3eya.Application.Common.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace Gam3eya.Application.Features.Payments.Common
{
    /// <summary>
    /// Lookups shared by the Payments handlers that aren't scoped by a
    /// {groupId} route segment (GET /api/payments/{id}, POST
    /// /api/payments/{id}/reverse, GET /api/members/{memberId}/payments).
    /// Each caller still has to pass the resolved GroupId through
    /// <c>GroupAuthorizationGuard</c>/<c>PaymentAuthorizationGuard</c>
    /// before returning or mutating any data, mirroring the
    /// InstallmentLookupGuard/MemberLookupGuard pattern.
    /// </summary>
    public static class PaymentLookupGuard
    {
        public static async Task<Domain.Entities.Payment> GetByIdAsync(
            IUnitOfWork unitOfWork,
            Guid paymentId,
            CancellationToken cancellationToken)
        {
            var payment = await unitOfWork.Repository<Domain.Entities.Payment>()
                .Query()
                .Include(p => p.PaymentAllocations)
                .SingleOrDefaultAsync(p => p.Id == paymentId, cancellationToken);

            return payment ?? throw new NotFoundException("Payment", paymentId);
        }

        public static async Task<Domain.Entities.GroupMember> GetScopedMemberAsync(
            IUnitOfWork unitOfWork,
            Guid groupId,
            Guid memberId,
            CancellationToken cancellationToken)
        {
            var member = await unitOfWork.Repository<Domain.Entities.GroupMember>()
                .SingleOrDefaultAsync(
                    m => m.Id == memberId && m.GroupId == groupId,
                    cancellationToken);

            return member ?? throw new NotFoundException("GroupMember", memberId);
        }

        public static async Task<Domain.Entities.GroupMember> GetMemberByIdAsync(
            IUnitOfWork unitOfWork,
            Guid memberId,
            CancellationToken cancellationToken)
        {
            var member = await unitOfWork.Repository<Domain.Entities.GroupMember>()
                .SingleOrDefaultAsync(m => m.Id == memberId, cancellationToken);

            return member ?? throw new NotFoundException("GroupMember", memberId);
        }
    }
}
