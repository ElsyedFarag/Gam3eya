using Gam3eya.Application.Common.Interfaces;
using Gam3eya.Application.Features.Group.Common;
using Gam3eya.Application.Features.Reports.Dtos;
using Gam3eya.Domain.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Gam3eya.Application.Features.Reports.Queries.GetGroupOverdueReport
{
    public record GetGroupOverdueReportQuery(Guid GroupId, Guid? MemberId)
        : IRequest<GroupOverdueReportResponse>;

    /// <summary>
    /// Dedicated overdue-only view - the same data is reachable through the
    /// general installments report with Status=Overdue, but collectors need
    /// this as its own quick-access endpoint with DaysOverdue precomputed.
    /// </summary>
    public class GetGroupOverdueReportQueryHandler
        : IRequestHandler<GetGroupOverdueReportQuery, GroupOverdueReportResponse>
    {
        private readonly IUnitOfWork _unitOfWork;
        private readonly ICurrentUserService _currentUser;

        public GetGroupOverdueReportQueryHandler(IUnitOfWork unitOfWork, ICurrentUserService currentUser)
        {
            _unitOfWork = unitOfWork;
            _currentUser = currentUser;
        }

        public async Task<GroupOverdueReportResponse> Handle(
            GetGroupOverdueReportQuery request,
            CancellationToken cancellationToken)
        {
            await GroupAuthorizationGuard.EnsureCanViewAsync(
                _unitOfWork, _currentUser, request.GroupId, cancellationToken);

            var query = _unitOfWork.Repository<Domain.Entities.Installment>()
                .Query()
                .Where(i => i.GroupId == request.GroupId && i.Status == InstallmentStatus.Overdue);

            if (request.MemberId is not null)
            {
                query = query.Where(i => i.GroupMemberId == request.MemberId.Value);
            }

            var installments = await query
                .Include(i => i.GroupCycle)
                .Include(i => i.GroupMember)
                    .ThenInclude(m => m.User)
                .OrderBy(i => i.DueDate)
                .AsNoTracking()
                .ToListAsync(cancellationToken);

            var utcNow = DateTime.UtcNow;

            var items = installments.Select(i => new OverdueInstallmentReportLine(
                i.Id,
                i.GroupCycle.CycleNumber,
                i.GroupMemberId,
                i.GroupMember.User?.FirstName,
                i.GroupMember.User?.LastName,
                i.Amount,
                i.PaidAmount,
                i.RemainingAmount,
                i.DueDate,
                Math.Max(0, (int)(utcNow - i.DueDate).TotalDays))).ToList();

            return new GroupOverdueReportResponse(
                request.GroupId,
                items.Count,
                items.Select(i => i.MemberId).Distinct().Count(),
                items.Sum(i => i.RemainingAmount),
                items);
        }
    }
}
