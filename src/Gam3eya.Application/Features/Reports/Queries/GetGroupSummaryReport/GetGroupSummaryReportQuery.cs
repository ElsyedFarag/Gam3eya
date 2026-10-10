using Gam3eya.Application.Common.Exceptions;
using Gam3eya.Application.Common.Interfaces;
using Gam3eya.Application.Features.Group.Common;
using Gam3eya.Application.Features.Reports.Dtos;
using Gam3eya.Domain.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Gam3eya.Application.Features.Reports.Queries.GetGroupSummaryReport
{
    public record GetGroupSummaryReportQuery(Guid GroupId) : IRequest<GroupSummaryReportResponse>;

    /// <summary>
    /// High-level snapshot of a group: membership, cycle progress and the
    /// same collected/outstanding/payout totals used across the other
    /// reports, all computed server-side straight from the current data -
    /// never trusted from the client.
    /// </summary>
    public class GetGroupSummaryReportQueryHandler
        : IRequestHandler<GetGroupSummaryReportQuery, GroupSummaryReportResponse>
    {
        private readonly IUnitOfWork _unitOfWork;
        private readonly ICurrentUserService _currentUser;

        public GetGroupSummaryReportQueryHandler(IUnitOfWork unitOfWork, ICurrentUserService currentUser)
        {
            _unitOfWork = unitOfWork;
            _currentUser = currentUser;
        }

        public async Task<GroupSummaryReportResponse> Handle(
            GetGroupSummaryReportQuery request,
            CancellationToken cancellationToken)
        {
            await GroupAuthorizationGuard.EnsureCanViewAsync(
                _unitOfWork, _currentUser, request.GroupId, cancellationToken);

            var group = await _unitOfWork.Repository<Domain.Entities.Group>()
                .GetByIdAsync(request.GroupId, cancellationToken)
                ?? throw new NotFoundException("Group", request.GroupId);

            var totalMembers = await _unitOfWork.Repository<Domain.Entities.GroupMember>()
                .CountAsync(m => m.GroupId == request.GroupId, cancellationToken);

            var activeMembers = await _unitOfWork.Repository<Domain.Entities.GroupMember>()
                .CountAsync(
                    m => m.GroupId == request.GroupId && m.Status == GroupMemberStatus.Active,
                    cancellationToken);

            var totalCycles = await _unitOfWork.Repository<Domain.Entities.GroupCycle>()
                .CountAsync(c => c.GroupId == request.GroupId, cancellationToken);

            var completedCycles = await _unitOfWork.Repository<Domain.Entities.GroupCycle>()
                .CountAsync(
                    c => c.GroupId == request.GroupId && c.Status == GroupCycleStatus.Completed,
                    cancellationToken);

            var totalCollected = await _unitOfWork.Repository<Domain.Entities.Payment>()
                .Query().AsNoTracking()
                .Where(p => p.GroupId == request.GroupId && !p.IsReversed)
                .SumAsync(p => (decimal?)p.Amount, cancellationToken) ?? 0m;

            var installmentTotals = await _unitOfWork.Repository<Domain.Entities.Installment>()
                .Query().AsNoTracking()
                .Where(i => i.GroupId == request.GroupId && i.Status != InstallmentStatus.Cancelled)
                .Select(i => new { i.Amount, i.PaidAmount })
                .ToListAsync(cancellationToken);

            var totalExpected = installmentTotals.Sum(i => i.Amount);
            var totalPaidOnInstallments = installmentTotals.Sum(i => i.PaidAmount);
            var totalOutstanding = totalExpected - totalPaidOnInstallments;

            var totalPayouts = await _unitOfWork.Repository<Domain.Entities.Payout>()
                .Query().AsNoTracking()
                .Where(p => p.GroupId == request.GroupId && p.Status == PayoutStatus.Paid)
                .SumAsync(p => (decimal?)p.Amount, cancellationToken) ?? 0m;

            var overdueCount = await _unitOfWork.Repository<Domain.Entities.Installment>()
                .CountAsync(
                    i => i.GroupId == request.GroupId && i.Status == InstallmentStatus.Overdue,
                    cancellationToken);

            var completionPercentage = totalExpected > 0
                ? Math.Round(totalPaidOnInstallments / totalExpected * 100m, 2)
                : 0m;

            return new GroupSummaryReportResponse(
                group.Id,
                group.Name,
                group.Status.ToString(),
                group.ContributionAmount,
                group.Frequency.ToString(),
                group.Currency.ToString(),
                group.StartDate,
                group.EndDate,
                totalMembers,
                activeMembers,
                totalCycles,
                completedCycles,
                totalCollected,
                totalOutstanding,
                totalPayouts,
                overdueCount,
                completionPercentage);
        }
    }
}
