using Gam3eya.Application.Common.Exceptions;
using Gam3eya.Application.Common.Interfaces;

namespace Gam3eya.Application.Features.Cycles.Common
{
    /// <summary>
    /// Centralizes the "does this cycle actually belong to this group"
    /// lookup. Looking a cycle up by its own Id without checking GroupId
    /// would let a caller probe another group's cycle through a route that
    /// only checks the {cycleId} segment - this keeps that scoped,
    /// mirroring MemberLookupGuard's IDOR-safe pattern.
    /// </summary>
    public static class CycleLookupGuard
    {
        public static async Task<Domain.Entities.GroupCycle> GetScopedCycleAsync(
            IUnitOfWork unitOfWork,
            Guid groupId,
            Guid cycleId,
            CancellationToken cancellationToken)
        {
            var cycle = await unitOfWork.Repository<Domain.Entities.GroupCycle>()
                .SingleOrDefaultAsync(
                    c => c.Id == cycleId && c.GroupId == groupId,
                    cancellationToken);

            return cycle ?? throw new NotFoundException("GroupCycle", cycleId);
        }
    }
}
