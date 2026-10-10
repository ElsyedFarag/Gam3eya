using Gam3eya.Application.Common.Interfaces;
using Gam3eya.Application.Features.Dashboard.Dtos;
using Gam3eya.Application.Features.Group.Common;
using Gam3eya.Domain.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Gam3eya.Application.Features.Dashboard.Queries.GetDashboard
{
    public record GetDashboardQuery : IRequest<DashboardResponse>;

    /// <summary>
    /// Platform-wide stats for a global admin (SuperAdmin/Admin), or the
    /// same shape scoped to the groups the caller actually belongs to
    /// (Active membership, any role) otherwise. "Upcoming" installments
    /// means Pending and due within the next 7 days - a documented default
    /// since the requirements don't pin down the exact window.
    /// </summary>
    public class GetDashboardQueryHandler : IRequestHandler<GetDashboardQuery, DashboardResponse>
    {
        private const int UpcomingWindowDays = 7;

        private readonly IUnitOfWork _unitOfWork;
        private readonly ICurrentUserService _currentUser;

        public GetDashboardQueryHandler(IUnitOfWork unitOfWork, ICurrentUserService currentUser)
        {
            _unitOfWork = unitOfWork;
            _currentUser = currentUser;
        }

        public async Task<DashboardResponse> Handle(GetDashboardQuery request, CancellationToken cancellationToken)
        {
            List<Guid>? scopedGroupIds = null;

            if (!GroupAuthorizationGuard.IsGlobalAdmin(_currentUser))
            {
                var userId = _currentUser.UserId
                    ?? throw new UnauthorizedAccessException("Authentication is required.");

                scopedGroupIds = await _unitOfWork.Repository<Domain.Entities.GroupMember>()
                    .Query().AsNoTracking()
                    .Where(m => m.UserId == userId && m.Status == GroupMemberStatus.Active)
                    .Select(m => m.GroupId)
                    .Distinct()
                    .ToListAsync(cancellationToken);

                if (scopedGroupIds.Count == 0)
                {
                    return new DashboardResponse(0, 0, 0, [], 0, 0);
                }
            }

            var groupsQuery = _unitOfWork.Repository<Domain.Entities.Group>().Query().AsNoTracking();
            var membersQuery = _unitOfWork.Repository<Domain.Entities.GroupMember>().Query().AsNoTracking();
            var paymentsQuery = _unitOfWork.Repository<Domain.Entities.Payment>().Query().AsNoTracking();
            var installmentsQuery = _unitOfWork.Repository<Domain.Entities.Installment>().Query().AsNoTracking();
            var payoutsQuery = _unitOfWork.Repository<Domain.Entities.Payout>().Query().AsNoTracking();

            if (scopedGroupIds is not null)
            {
                groupsQuery = groupsQuery.Where(g => scopedGroupIds.Contains(g.Id));
                membersQuery = membersQuery.Where(m => scopedGroupIds.Contains(m.GroupId));
                paymentsQuery = paymentsQuery.Where(p => scopedGroupIds.Contains(p.GroupId));
                installmentsQuery = installmentsQuery.Where(i => scopedGroupIds.Contains(i.GroupId));
                payoutsQuery = payoutsQuery.Where(p => scopedGroupIds.Contains(p.GroupId));
            }

            var groupsCount = await groupsQuery.CountAsync(cancellationToken);

            var activeGroupsCount = await groupsQuery
                .CountAsync(g => g.Status == Status.Active, cancellationToken);

            var membersCount = await membersQuery
                .CountAsync(m => m.Status == GroupMemberStatus.Active, cancellationToken);

            // Grouped by the owning Group's Currency rather than summed
            // into one figure: a caller can belong to groups in different
            // currencies (EGP/USD/EUR/GBP), and adding those together
            // would produce a number with no real meaning.
            var collectedByCurrency = await paymentsQuery
                .Where(p => !p.IsReversed)
                .GroupBy(p => p.Group.Currency)
                .Select(g => new { Currency = g.Key, Total = g.Sum(p => p.Amount) })
                .ToListAsync(cancellationToken);

            var nonCancelledInstallments = installmentsQuery
                .Where(i => i.Status != InstallmentStatus.Cancelled);

            var outstandingByCurrency = await nonCancelledInstallments
                .GroupBy(i => i.Group.Currency)
                .Select(g => new { Currency = g.Key, Total = g.Sum(i => i.Amount - i.PaidAmount) })
                .ToListAsync(cancellationToken);

            var payoutsByCurrency = await payoutsQuery
                .Where(p => p.Status == PayoutStatus.Paid)
                .GroupBy(p => p.Group.Currency)
                .Select(g => new { Currency = g.Key, Total = g.Sum(p => p.Amount) })
                .ToListAsync(cancellationToken);

            var currencies = collectedByCurrency.Select(x => x.Currency)
                .Concat(outstandingByCurrency.Select(x => x.Currency))
                .Concat(payoutsByCurrency.Select(x => x.Currency))
                .Distinct();

            var totals = currencies
                .Select(currency => new CurrencyDashboardTotals(
                    currency.ToString(),
                    collectedByCurrency.FirstOrDefault(x => x.Currency == currency)?.Total ?? 0m,
                    outstandingByCurrency.FirstOrDefault(x => x.Currency == currency)?.Total ?? 0m,
                    payoutsByCurrency.FirstOrDefault(x => x.Currency == currency)?.Total ?? 0m))
                .OrderBy(x => x.Currency)
                .ToList();

            var overdueInstallments = await installmentsQuery
                .CountAsync(i => i.Status == InstallmentStatus.Overdue, cancellationToken);

            var utcNow = DateTime.UtcNow;
            var upcomingCutoff = utcNow.AddDays(UpcomingWindowDays);

            var upcomingInstallments = await installmentsQuery
                .CountAsync(
                    i => i.Status == InstallmentStatus.Pending
                         && i.DueDate >= utcNow
                         && i.DueDate <= upcomingCutoff,
                    cancellationToken);

            return new DashboardResponse(
                groupsCount,
                activeGroupsCount,
                membersCount,
                totals,
                overdueInstallments,
                upcomingInstallments);
        }
    }
}
