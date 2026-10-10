using Gam3eya.Application.Common.Interfaces;
using Gam3eya.Application.Features.Group.Common;
using Gam3eya.Application.Features.Reports.Dtos;
using Gam3eya.Domain.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Gam3eya.Application.Features.Reports.Queries.GetGroupMembersReport
{
    public record GetGroupMembersReportQuery(
        Guid GroupId,
        Guid? MemberId,
        GroupMemberStatus? Status) : IRequest<GroupMembersReportResponse>;

    /// <summary>
    /// Per-member standing inside a group: how much each member owes vs.
    /// has paid, their overdue count, and whether they've already
    /// received their payout. Every total is computed from Installments
    /// (not trusted from any client-supplied figure).
    /// </summary>
    public class GetGroupMembersReportQueryHandler
        : IRequestHandler<GetGroupMembersReportQuery, GroupMembersReportResponse>
    {
        private readonly IUnitOfWork _unitOfWork;
        private readonly ICurrentUserService _currentUser;

        public GetGroupMembersReportQueryHandler(IUnitOfWork unitOfWork, ICurrentUserService currentUser)
        {
            _unitOfWork = unitOfWork;
            _currentUser = currentUser;
        }

        public async Task<GroupMembersReportResponse> Handle(
            GetGroupMembersReportQuery request,
            CancellationToken cancellationToken)
        {
            await GroupAuthorizationGuard.EnsureCanViewAsync(
                _unitOfWork, _currentUser, request.GroupId, cancellationToken);

            var membersQuery = _unitOfWork.Repository<Domain.Entities.GroupMember>()
                .Query()
                .Where(m => m.GroupId == request.GroupId);

            if (request.MemberId is not null)
            {
                membersQuery = membersQuery.Where(m => m.Id == request.MemberId.Value);
            }

            if (request.Status is not null)
            {
                membersQuery = membersQuery.Where(m => m.Status == request.Status.Value);
            }

            var members = await membersQuery
                .Include(m => m.User)
                .OrderBy(m => m.CollectionOrder)
                .AsNoTracking()
                .ToListAsync(cancellationToken);

            var memberIds = members.Select(m => m.Id).ToList();

            var installmentTotals = await _unitOfWork.Repository<Domain.Entities.Installment>()
                .Query()
                .Where(i => memberIds.Contains(i.GroupMemberId) && i.Status != InstallmentStatus.Cancelled)
                .GroupBy(i => i.GroupMemberId)
                .Select(g => new
                {
                    GroupMemberId = g.Key,
                    TotalDue = g.Sum(i => i.Amount),
                    TotalPaid = g.Sum(i => i.PaidAmount),
                    OverdueCount = g.Count(i => i.Status == InstallmentStatus.Overdue),
                })
                .ToDictionaryAsync(x => x.GroupMemberId, cancellationToken);

            var membersWithPayout = await _unitOfWork.Repository<Domain.Entities.Payout>()
                .Query()
                .Where(p => memberIds.Contains(p.BeneficiaryMemberId) && p.Status == PayoutStatus.Paid)
                .Select(p => p.BeneficiaryMemberId)
                .Distinct()
                .ToListAsync(cancellationToken);

            var payoutRecipients = membersWithPayout.ToHashSet();

            var lines = members.Select(m =>
            {
                var totals = installmentTotals.GetValueOrDefault(m.Id);

                return new MemberReportLine(
                    m.Id,
                    m.User?.FirstName,
                    m.User?.LastName,
                    m.Role.ToString(),
                    m.Status.ToString(),
                    m.CollectionOrder,
                    m.JoinDate,
                    m.ContributionAmount,
                    totals?.TotalDue ?? 0m,
                    totals?.TotalPaid ?? 0m,
                    (totals?.TotalDue ?? 0m) - (totals?.TotalPaid ?? 0m),
                    totals?.OverdueCount ?? 0,
                    payoutRecipients.Contains(m.Id));
            }).ToList();

            return new GroupMembersReportResponse(request.GroupId, lines.Count, lines);
        }
    }
}
