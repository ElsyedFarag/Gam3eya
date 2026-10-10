using Gam3eya.Application.Common.Interfaces;
using Gam3eya.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace Gam3eya.Application.Features.Cycles.Common
{
    /// <summary>
    /// Advances a Group's cycle state machine. GenerateGroupCyclesCommand only
    /// ever creates cycle #1 as Active and everything after it as Pending -
    /// nothing else in the system used to move a cycle forward, so cycles
    /// 2..N stayed Pending forever and the Group itself never reached
    /// Completed. This is the single place that closes that gap: called
    /// right after a Payout is marked Paid (the real-world signal that a
    /// cycle's beneficiary has been settled and the group can move on).
    /// </summary>
    public static class CycleProgressionService
    {
        /// <summary>
        /// Marks <paramref name="paidCycleId"/> Completed, activates the next
        /// Pending cycle in CycleNumber order for the same group (if any),
        /// and marks the Group Completed once its last cycle is done.
        /// Caller still owns SaveChangesAsync - this only stages changes.
        /// </summary>
        public static async Task AdvanceAfterPayoutAsync(
            IUnitOfWork unitOfWork,
            Guid groupId,
            Guid paidCycleId,
            CancellationToken cancellationToken)
        {
            var cycleRepo = unitOfWork.Repository<Domain.Entities.GroupCycle>();

            var paidCycle = await cycleRepo.GetByIdAsync(paidCycleId, cancellationToken);
            if (paidCycle is null)
            {
                return;
            }

            // Defensive: only a still-Active cycle can be completed here -
            // e.g. a re-entrant call (or a Payout being paid out of order)
            // must never regress a cycle that's already Completed/Cancelled.
            if (paidCycle.Status == GroupCycleStatus.Active)
            {
                paidCycle.Status = GroupCycleStatus.Completed;
                cycleRepo.Update(paidCycle);
            }

            var nextCycle = await cycleRepo.Query()
                .Where(c => c.GroupId == groupId
                            && c.CycleNumber == paidCycle.CycleNumber + 1
                            && c.Status == GroupCycleStatus.Pending)
                .SingleOrDefaultAsync(cancellationToken);

            if (nextCycle is not null)
            {
                nextCycle.Status = GroupCycleStatus.Active;
                cycleRepo.Update(nextCycle);
                return;
            }

            // No next cycle: this was the last one. Only flip the Group to
            // Completed if every one of its cycles is actually settled -
            // guards against a cycle skipped/cancelled out of order leaving
            // the group prematurely marked Completed.
            var hasUnsettledCycles = await cycleRepo.AnyAsync(
                c => c.GroupId == groupId
                     && c.Status != GroupCycleStatus.Completed
                     && c.Status != GroupCycleStatus.Cancelled,
                cancellationToken);

            if (hasUnsettledCycles)
            {
                return;
            }

            var groupRepo = unitOfWork.Repository<Domain.Entities.Group>();
            var group = await groupRepo.GetByIdAsync(groupId, cancellationToken);

            if (group is not null && group.Status == Status.Active)
            {
                group.Status = Status.Completed;
                groupRepo.Update(group);
            }
        }
    }
}
