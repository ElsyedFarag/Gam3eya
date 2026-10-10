using Gam3eya.Application.Common.Interfaces;
using Gam3eya.Contracts.Constants;
using Gam3eya.Application.Features.Admin.Dtos;
using Gam3eya.Application.Features.Group.Common;
using Gam3eya.Domain.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Gam3eya.Application.Features.Admin.Queries.GetAdminDashboard
{
    public record GetAdminDashboardQuery : IRequest<AdminDashboardResponse>;

    /// <summary>
    /// Platform-wide stats across every group/user, restricted to
    /// SuperAdmin/Admin (see AdminController's [Authorize(Roles=...)],
    /// which is the actual enforcement - the IsGlobalAdmin check here is
    /// defense in depth, same reasoning as GetAuditLogsQueryHandler).
    /// Unlike Features.Dashboard.GetDashboardQuery (a regular member's
    /// "my groups" view that happens to also unscope itself for admins),
    /// this one always aggregates everything and additionally surfaces
    /// user-account stats that only make sense from a back-office
    /// perspective.
    /// </summary>
    public class GetAdminDashboardQueryHandler : IRequestHandler<GetAdminDashboardQuery, AdminDashboardResponse>
    {
        private readonly IUnitOfWork _unitOfWork;
        private readonly ICurrentUserService _currentUser;

        public GetAdminDashboardQueryHandler(IUnitOfWork unitOfWork, ICurrentUserService currentUser)
        {
            _unitOfWork = unitOfWork;
            _currentUser = currentUser;
        }

        public async Task<AdminDashboardResponse> Handle(
            GetAdminDashboardQuery request,
            CancellationToken cancellationToken)
        {
            if (!_currentUser.HasPermission(Permissions.DashboardView))
            {
                throw new UnauthorizedAccessException("The admin dashboard is restricted to administrators.");
            }

            var usersQuery = _unitOfWork.Repository<Domain.Entities.ApplicationUser>().Query().AsNoTracking();
            var groupsQuery = _unitOfWork.Repository<Domain.Entities.Group>().Query().AsNoTracking();
            var membersQuery = _unitOfWork.Repository<Domain.Entities.GroupMember>().Query().AsNoTracking();
            var paymentsQuery = _unitOfWork.Repository<Domain.Entities.Payment>().Query().AsNoTracking();
            var installmentsQuery = _unitOfWork.Repository<Domain.Entities.Installment>().Query().AsNoTracking();
            var payoutsQuery = _unitOfWork.Repository<Domain.Entities.Payout>().Query().AsNoTracking();

            var totalUsers = await usersQuery.CountAsync(cancellationToken);
            var activeUsers = await usersQuery.CountAsync(u => u.IsActive, cancellationToken);

            var sevenDaysAgo = DateTime.UtcNow.AddDays(-7);
            var newUsersLast7Days = await usersQuery
                .CountAsync(u => u.CreatedAt >= sevenDaysAgo, cancellationToken);

            var totalGroups = await groupsQuery.CountAsync(cancellationToken);
            var activeGroups = await groupsQuery.CountAsync(g => g.Status == Status.Active, cancellationToken);
            var pausedGroups = await groupsQuery.CountAsync(g => g.Status == Status.Paused, cancellationToken);
            var completedGroups = await groupsQuery.CountAsync(g => g.Status == Status.Completed, cancellationToken);
            var cancelledGroups = await groupsQuery.CountAsync(g => g.Status == Status.Cancelled, cancellationToken);

            var totalMembers = await membersQuery
                .CountAsync(m => m.Status == GroupMemberStatus.Active, cancellationToken);

            // Same "group by owning Group's Currency, never sum across
            // currencies" rule as Features.Dashboard.GetDashboardQuery -
            // see that handler's comments for why.
            var collectedByCurrency = await paymentsQuery
                .Where(p => !p.IsReversed)
                .GroupBy(p => p.Group.Currency)
                .Select(g => new { Currency = g.Key, Total = g.Sum(p => p.Amount) })
                .ToListAsync(cancellationToken);

            var outstandingByCurrency = await installmentsQuery
                .Where(i => i.Status != InstallmentStatus.Cancelled)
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
                .Select(currency => new AdminCurrencyTotals(
                    currency.ToString(),
                    collectedByCurrency.FirstOrDefault(x => x.Currency == currency)?.Total ?? 0m,
                    outstandingByCurrency.FirstOrDefault(x => x.Currency == currency)?.Total ?? 0m,
                    payoutsByCurrency.FirstOrDefault(x => x.Currency == currency)?.Total ?? 0m))
                .OrderBy(x => x.Currency)
                .ToList();

            return new AdminDashboardResponse(
                TotalUsers: totalUsers,
                ActiveUsers: activeUsers,
                InactiveUsers: totalUsers - activeUsers,
                NewUsersLast7Days: newUsersLast7Days,
                TotalGroups: totalGroups,
                ActiveGroups: activeGroups,
                PausedGroups: pausedGroups,
                CompletedGroups: completedGroups,
                CancelledGroups: cancelledGroups,
                TotalMembers: totalMembers,
                Totals: totals);
        }
    }
}
