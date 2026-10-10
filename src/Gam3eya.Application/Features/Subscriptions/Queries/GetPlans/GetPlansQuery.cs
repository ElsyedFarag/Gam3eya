using Gam3eya.Application.Common.Interfaces;
using Gam3eya.Application.Features.Subscriptions.Common;
using Gam3eya.Application.Features.Subscriptions.Dtos;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Gam3eya.Application.Features.Subscriptions.Queries.GetPlans
{
    /// <summary>Public pricing list - no auth required, only active/purchasable plans, ordered for display.</summary>
    public record GetPlansQuery : IRequest<IReadOnlyList<PlanResponse>>, ICacheableQuery
    {
        /// <summary>
        /// Shared with CreatePlanCommandHandler/UpdatePlanCommandHandler,
        /// which invalidate this exact key right after a write succeeds -
        /// keeping the string here as the single source of truth means
        /// those handlers can't silently drift onto a hand-typed copy of
        /// it.
        /// </summary>
        public const string CacheKeyValue = "subscriptions:plans:active";

        public string CacheKey => CacheKeyValue;

        // Plan pricing/limits change rarely (an admin action, not a
        // customer-facing action), so a few minutes of staleness on the
        // public pricing page is an easy trade for cutting DB load on a
        // query every visitor hits - and it's actively invalidated on
        // write anyway (see CacheKeyValue's doc), so this duration only
        // matters as a safety net if that invalidation is ever missed.
        public TimeSpan CacheDuration => TimeSpan.FromMinutes(10);
    }

    public class GetPlansQueryHandler : IRequestHandler<GetPlansQuery, IReadOnlyList<PlanResponse>>
    {
        private readonly IUnitOfWork _unitOfWork;

        public GetPlansQueryHandler(IUnitOfWork unitOfWork)
        {
            _unitOfWork = unitOfWork;
        }

        public async Task<IReadOnlyList<PlanResponse>> Handle(GetPlansQuery request, CancellationToken cancellationToken)
        {
            var plans = await _unitOfWork.Repository<Domain.Entities.Plan>()
                .Query().AsNoTracking()
                .Where(p => p.IsActive)
                .OrderBy(p => p.SortOrder)
                .ToListAsync(cancellationToken);

            return plans.Select(p => p.ToResponse()).ToList();
        }
    }
}
