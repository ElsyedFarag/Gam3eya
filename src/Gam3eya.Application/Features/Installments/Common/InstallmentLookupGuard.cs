using Gam3eya.Application.Common.Exceptions;
using Gam3eya.Application.Common.Interfaces;

namespace Gam3eya.Application.Features.Installments.Common
{
    /// <summary>
    /// Lookups shared by the Installments handlers that aren't scoped by a
    /// {groupId} route segment (GET /api/installments/{id},
    /// GET /api/members/{memberId}/installments). Each caller is still
    /// required to pass the resolved GroupId through
    /// <c>GroupAuthorizationGuard.EnsureCanViewAsync</c> before returning
    /// any data, so a caller with no relationship to the group gets a 404
    /// instead of learning the installment/member exists.
    /// </summary>
    public static class InstallmentLookupGuard
    {
        public static async Task<Domain.Entities.Installment> GetByIdAsync(
            IUnitOfWork unitOfWork,
            Guid installmentId,
            CancellationToken cancellationToken)
        {
            var installment = await unitOfWork.Repository<Domain.Entities.Installment>()
                .SingleOrDefaultAsync(i => i.Id == installmentId, cancellationToken);

            return installment ?? throw new NotFoundException("Installment", installmentId);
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
