using FluentValidation;
using Gam3eya.Application.Common.Interfaces;
using Gam3eya.Contracts.Constants;
using Gam3eya.Application.Features.Admin.Dtos;
using Gam3eya.Application.Features.Group.Common;
using Gam3eya.Domain.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Gam3eya.Application.Features.Admin.Queries.GetAdminAnalytics
{
    /// <param name="Months">How many calendar months back to report, including the current one (1-24).</param>
    public record GetAdminAnalyticsQuery(int Months = 12) : IRequest<AdminAnalyticsResponse>;

    public class GetAdminAnalyticsQueryValidator : AbstractValidator<GetAdminAnalyticsQuery>
    {
        public GetAdminAnalyticsQueryValidator()
        {
            RuleFor(x => x.Months).InclusiveBetween(1, 24).WithMessage("عدد الشهور بين 1 و24.");
        }
    }

    /// <summary>One calendar month ("yyyy-MM", UTC).</summary>
    public record AdminGrowthPoint(
        string Month,
        int NewUsers,
        int NewGroups,
        IReadOnlyList<AdminCurrencyAmount> Collected);

    /// <summary>
    /// Churn of PAID subscriptions for one month. The free default plan is
    /// excluded: everyone is on it from sign-up, so "churn" there would only
    /// measure account deletions, not revenue loss.
    /// </summary>
    public record AdminChurnPoint(
        string Month,
        int ActiveAtStart,
        int Canceled,
        int Expired,
        decimal ChurnRate);

    /// <summary>
    /// How well one group is collecting what has FALLEN DUE so far (installments
    /// due in the future are not counted against it).
    /// </summary>
    public record AdminGroupPerformance(
        Guid GroupId,
        string Name,
        string Status,
        string Currency,
        int ActiveMembers,
        decimal DueSoFar,
        decimal Collected,
        decimal Overdue,
        decimal CollectionRate);

    public record AdminCollectionSummary(
        string Currency,
        decimal DueSoFar,
        decimal Collected,
        decimal Overdue,
        decimal CollectionRate);

    public record AdminAnalyticsResponse(
        IReadOnlyList<AdminGrowthPoint> Growth,
        IReadOnlyList<AdminChurnPoint> Churn,
        IReadOnlyList<AdminCollectionSummary> CollectionByCurrency,
        IReadOnlyList<AdminGroupPerformance> GroupPerformance,
        DateTime GeneratedAt);

    public class GetAdminAnalyticsQueryHandler : IRequestHandler<GetAdminAnalyticsQuery, AdminAnalyticsResponse>
    {
        // The table is a "who needs attention" list, not an export: the worst
        // groups first, capped so the payload stays small as the platform grows.
        private const int MaxGroups = 100;

        private readonly IUnitOfWork _unitOfWork;
        private readonly ICurrentUserService _currentUser;

        public GetAdminAnalyticsQueryHandler(IUnitOfWork unitOfWork, ICurrentUserService currentUser)
        {
            _unitOfWork = unitOfWork;
            _currentUser = currentUser;
        }

        public async Task<AdminAnalyticsResponse> Handle(
            GetAdminAnalyticsQuery request,
            CancellationToken cancellationToken)
        {
            if (!_currentUser.HasPermission(Permissions.AnalyticsView))
            {
                throw new UnauthorizedAccessException("The admin analytics are restricted to administrators.");
            }

            var now = DateTime.UtcNow;
            var currentMonthStart = new DateTime(now.Year, now.Month, 1, 0, 0, 0, DateTimeKind.Utc);
            var windowStart = currentMonthStart.AddMonths(-(request.Months - 1));

            var months = Enumerable.Range(0, request.Months)
                .Select(i => windowStart.AddMonths(i))
                .ToList();

            var growth = await BuildGrowthAsync(months, windowStart, cancellationToken);
            var churn = await BuildChurnAsync(months, cancellationToken);
            var (summary, groups) = await BuildCollectionAsync(now, cancellationToken);

            return new AdminAnalyticsResponse(growth, churn, summary, groups, now);
        }

        private static string Key(DateTime monthStart) => monthStart.ToString("yyyy-MM");

        private async Task<IReadOnlyList<AdminGrowthPoint>> BuildGrowthAsync(
            List<DateTime> months,
            DateTime windowStart,
            CancellationToken ct)
        {
            // Month bucketing happens in SQL (Year/Month are translated), so
            // only <= 24 small rows per metric come back.
            var users = await _unitOfWork.Repository<Domain.Entities.ApplicationUser>().Query().AsNoTracking()
                .Where(u => u.CreatedAt >= windowStart)
                .GroupBy(u => new { u.CreatedAt.Year, u.CreatedAt.Month })
                .Select(g => new { g.Key.Year, g.Key.Month, Count = g.Count() })
                .ToListAsync(ct);

            var groups = await _unitOfWork.Repository<Domain.Entities.Group>().Query().AsNoTracking()
                .Where(g => g.CreatedAt >= windowStart)
                .GroupBy(g => new { g.CreatedAt.Year, g.CreatedAt.Month })
                .Select(g => new { g.Key.Year, g.Key.Month, Count = g.Count() })
                .ToListAsync(ct);

            // Money is grouped by the owning group's currency and never summed
            // across currencies (same rule as the admin dashboard).
            var collected = await _unitOfWork.Repository<Domain.Entities.Payment>().Query().AsNoTracking()
                .Where(p => !p.IsReversed && p.PaymentDate >= windowStart)
                .GroupBy(p => new { p.PaymentDate.Year, p.PaymentDate.Month, p.Group.Currency })
                .Select(g => new { g.Key.Year, g.Key.Month, g.Key.Currency, Total = g.Sum(p => p.Amount) })
                .ToListAsync(ct);

            return months.Select(m => new AdminGrowthPoint(
                    Key(m),
                    users.FirstOrDefault(x => x.Year == m.Year && x.Month == m.Month)?.Count ?? 0,
                    groups.FirstOrDefault(x => x.Year == m.Year && x.Month == m.Month)?.Count ?? 0,
                    collected
                        .Where(x => x.Year == m.Year && x.Month == m.Month)
                        .OrderBy(x => x.Currency)
                        .Select(x => new AdminCurrencyAmount(x.Currency.ToString(), x.Total))
                        .ToList()))
                .ToList();
        }

        private async Task<IReadOnlyList<AdminChurnPoint>> BuildChurnAsync(
            List<DateTime> months,
            CancellationToken ct)
        {
            // Paid subscriptions only; the minimal columns are pulled once and
            // bucketed in memory (the set is far smaller than users/payments).
            var subs = await _unitOfWork.Repository<Domain.Entities.Subscription>().Query().AsNoTracking()
                .Where(s => !s.Plan.IsDefault)
                .Select(s => new { s.CreatedAt, s.CanceledAt, s.Status, s.CurrentPeriodEnd })
                .ToListAsync(ct);

            return months.Select(start =>
            {
                var end = start.AddMonths(1);

                // Active at the start of the month: it existed by then, had not
                // been cancelled, and had not already lapsed.
                var activeAtStart = subs.Count(s =>
                    s.CreatedAt < start
                    && (s.CanceledAt is null || s.CanceledAt >= start)
                    && !(s.Status == SubscriptionStatus.Expired && s.CurrentPeriodEnd < start));

                var canceled = subs.Count(s => s.CanceledAt >= start && s.CanceledAt < end);

                // Involuntary churn: the period ran out and was not renewed.
                var expired = subs.Count(s =>
                    s.Status == SubscriptionStatus.Expired
                    && s.CanceledAt is null
                    && s.CurrentPeriodEnd >= start && s.CurrentPeriodEnd < end);

                var rate = activeAtStart == 0
                    ? 0m
                    : Math.Round((decimal)(canceled + expired) / activeAtStart, 4);

                return new AdminChurnPoint(Key(start), activeAtStart, canceled, expired, rate);
            }).ToList();
        }

        private async Task<(IReadOnlyList<AdminCollectionSummary>, IReadOnlyList<AdminGroupPerformance>)> BuildCollectionAsync(
            DateTime now,
            CancellationToken ct)
        {
            // Only what has already fallen due, in groups that are (or were)
            // actually running. Cancelled installments never count.
            var perGroup = await _unitOfWork.Repository<Domain.Entities.Installment>().Query().AsNoTracking()
                .Where(i => i.Status != InstallmentStatus.Cancelled
                            && i.DueDate <= now
                            && (i.Group.Status == Status.Active
                                || i.Group.Status == Status.Paused
                                || i.Group.Status == Status.Completed))
                .GroupBy(i => i.GroupId)
                .Select(g => new
                {
                    GroupId = g.Key,
                    Due = g.Sum(i => i.Amount),
                    Paid = g.Sum(i => i.PaidAmount),
                })
                .ToListAsync(ct);

            if (perGroup.Count == 0)
            {
                return (Array.Empty<AdminCollectionSummary>(), Array.Empty<AdminGroupPerformance>());
            }

            var ids = perGroup.Select(x => x.GroupId).ToList();

            var info = await _unitOfWork.Repository<Domain.Entities.Group>().Query().AsNoTracking()
                .Where(g => ids.Contains(g.Id))
                .Select(g => new { g.Id, g.Name, g.Status, g.Currency })
                .ToListAsync(ct);

            var memberCounts = await _unitOfWork.Repository<Domain.Entities.GroupMember>().Query().AsNoTracking()
                .Where(m => ids.Contains(m.GroupId) && m.Status == GroupMemberStatus.Active)
                .GroupBy(m => m.GroupId)
                .Select(g => new { GroupId = g.Key, Count = g.Count() })
                .ToListAsync(ct);

            static decimal Rate(decimal paid, decimal due) =>
                due <= 0 ? 1m : Math.Round(Math.Min(1m, paid / due), 4);

            var rows = perGroup
                .Join(info, p => p.GroupId, g => g.Id, (p, g) => new AdminGroupPerformance(
                    g.Id,
                    g.Name,
                    g.Status.ToString(),
                    g.Currency.ToString(),
                    memberCounts.FirstOrDefault(m => m.GroupId == g.Id)?.Count ?? 0,
                    p.Due,
                    p.Paid,
                    Math.Max(0m, p.Due - p.Paid),
                    Rate(p.Paid, p.Due)))
                .ToList();

            var summary = rows
                .GroupBy(r => r.Currency)
                .Select(g =>
                {
                    var due = g.Sum(r => r.DueSoFar);
                    var paid = g.Sum(r => r.Collected);
                    return new AdminCollectionSummary(g.Key, due, paid, Math.Max(0m, due - paid), Rate(paid, due));
                })
                .OrderBy(s => s.Currency)
                .ToList();

            var worstFirst = rows
                .OrderBy(r => r.CollectionRate)
                .ThenByDescending(r => r.Overdue)
                .Take(MaxGroups)
                .ToList();

            return (summary, worstFirst);
        }
    }
}
