using Gam3eya.Application.Common.Interfaces;
using Gam3eya.Contracts.Constants;
using Gam3eya.Application.Features.Admin.Dtos;
using Gam3eya.Application.Features.Group.Common;
using Gam3eya.Domain.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Gam3eya.Application.Features.Admin.Queries.GetAdminSubscriptionStats
{
    public record GetAdminSubscriptionStatsQuery : IRequest<AdminSubscriptionStatsResponse>;

    public class GetAdminSubscriptionStatsQueryHandler
        : IRequestHandler<GetAdminSubscriptionStatsQuery, AdminSubscriptionStatsResponse>
    {
        private readonly IUnitOfWork _unitOfWork;
        private readonly ICurrentUserService _currentUser;

        public GetAdminSubscriptionStatsQueryHandler(IUnitOfWork unitOfWork, ICurrentUserService currentUser)
        {
            _unitOfWork = unitOfWork;
            _currentUser = currentUser;
        }

        public async Task<AdminSubscriptionStatsResponse> Handle(
            GetAdminSubscriptionStatsQuery request,
            CancellationToken cancellationToken)
        {
            if (!_currentUser.HasPermission(Permissions.SubscriptionsView))
            {
                throw new UnauthorizedAccessException("The admin subscriptions dashboard is restricted to administrators.");
            }

            var query = _unitOfWork.Repository<Domain.Entities.Subscription>().Query().AsNoTracking();

            var totalSubscriptions = await query.CountAsync(cancellationToken);
            var activeSubscriptions = await query.CountAsync(s => s.Status == SubscriptionStatus.Active, cancellationToken);
            var canceledSubscriptions = await query.CountAsync(s => s.Status == SubscriptionStatus.Canceled, cancellationToken);
            var expiredSubscriptions = await query.CountAsync(s => s.Status == SubscriptionStatus.Expired, cancellationToken);
            var paidActiveSubscriptions = await query
                .CountAsync(s => s.Status == SubscriptionStatus.Active && !s.Plan.IsDefault, cancellationToken);

            var activeByPlan = (await query
                .Where(s => s.Status == SubscriptionStatus.Active)
                .GroupBy(s => new { s.PlanId, s.Plan.Name, s.Plan.Code })
                .Select(g => new { g.Key.PlanId, g.Key.Name, g.Key.Code, Count = g.Count() })
                .ToListAsync(cancellationToken))
                .Select(x => new AdminPlanSubscriberCount(x.PlanId, x.Name, x.Code, x.Count))
                .OrderByDescending(x => x.Count)
                .ToList();

            // Normalized monthly run-rate: a yearly subscriber's price is
            // divided by 12 so it's directly comparable to a monthly
            // subscriber's, grouped by the currency each plan is priced
            // in (never summed across currencies - same rule as the main
            // admin dashboard's currency totals).
            var paidActive = await query
                .Where(s => s.Status == SubscriptionStatus.Active && !s.Plan.IsDefault)
                .Select(s => new { s.BillingCycle, s.Plan.Currency, s.Plan.MonthlyPrice, s.Plan.YearlyPrice })
                .ToListAsync(cancellationToken);

            var estimatedMonthlyRevenue = paidActive
                .GroupBy(s => s.Currency)
                .Select(g => new AdminCurrencyAmount(
                    g.Key.ToString(),
                    g.Sum(s => s.BillingCycle == BillingCycle.Monthly ? s.MonthlyPrice : s.YearlyPrice / 12m)))
                .OrderBy(x => x.Currency)
                .ToList();

            return new AdminSubscriptionStatsResponse(
                totalSubscriptions,
                activeSubscriptions,
                canceledSubscriptions,
                expiredSubscriptions,
                paidActiveSubscriptions,
                activeByPlan,
                estimatedMonthlyRevenue);
        }
    }
}
