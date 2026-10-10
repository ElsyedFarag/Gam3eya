using Gam3eya.Application.Common.Exceptions;
using Gam3eya.Application.Common.Interfaces;
using Gam3eya.Application.Features.Group.Common;
using Gam3eya.Application.Features.Reports.Dtos;
using Gam3eya.Domain.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Gam3eya.Application.Features.Reports.Queries.GetMemberReport
{
    public record GetMemberReportQuery(Guid MemberId) : IRequest<MemberReportResponse>;

    /// <summary>
    /// Deep single-member report: installment breakdown, payment history
    /// totals and payout status. The route only carries {memberId}, so the
    /// member's group is resolved first and the caller is authorized
    /// against that group.
    /// </summary>
    public class GetMemberReportQueryHandler : IRequestHandler<GetMemberReportQuery, MemberReportResponse>
    {
        private readonly IUnitOfWork _unitOfWork;
        private readonly ICurrentUserService _currentUser;

        public GetMemberReportQueryHandler(IUnitOfWork unitOfWork, ICurrentUserService currentUser)
        {
            _unitOfWork = unitOfWork;
            _currentUser = currentUser;
        }

        public async Task<MemberReportResponse> Handle(
            GetMemberReportQuery request,
            CancellationToken cancellationToken)
        {
            var member = await _unitOfWork.Repository<Domain.Entities.GroupMember>()
                .Query()
                .Include(m => m.User)
                .Include(m => m.Group)
                .AsNoTracking()
                .SingleOrDefaultAsync(m => m.Id == request.MemberId, cancellationToken);

            if (member is null)
            {
                throw new NotFoundException("GroupMember", request.MemberId);
            }

            await GroupAuthorizationGuard.EnsureCanViewAsync(
                _unitOfWork, _currentUser, member.GroupId, cancellationToken);

            var installments = await _unitOfWork.Repository<Domain.Entities.Installment>()
                .Query()
                .Where(i => i.GroupMemberId == request.MemberId && i.Status != InstallmentStatus.Cancelled)
                .Select(i => new { i.Amount, i.PaidAmount, i.Status })
                .ToListAsync(cancellationToken);

            var payments = await _unitOfWork.Repository<Domain.Entities.Payment>()
                .Query()
                .Where(p => p.GroupMemberId == request.MemberId && !p.IsReversed)
                .Select(p => p.Amount)
                .ToListAsync(cancellationToken);

            var payout = await _unitOfWork.Repository<Domain.Entities.Payout>()
                .Query()
                .Where(p => p.BeneficiaryMemberId == request.MemberId && p.Status == PayoutStatus.Paid)
                .OrderByDescending(p => p.PayoutDate)
                .Select(p => new { p.Amount, p.PayoutDate })
                .FirstOrDefaultAsync(cancellationToken);

            var totalDue = installments.Sum(i => i.Amount);
            var totalPaid = installments.Sum(i => i.PaidAmount);

            return new MemberReportResponse(
                member.Id,
                member.GroupId,
                member.Group.Name,
                member.User?.FirstName,
                member.User?.LastName,
                member.Role.ToString(),
                member.Status.ToString(),
                member.CollectionOrder,
                member.JoinDate,
                member.ContributionAmount,
                installments.Count,
                installments.Count(i => i.Status == InstallmentStatus.Paid),
                installments.Count(i => i.Status == InstallmentStatus.PartiallyPaid),
                installments.Count(i => i.Status == InstallmentStatus.Overdue),
                installments.Count(i => i.Status == InstallmentStatus.Pending),
                totalDue,
                totalPaid,
                totalDue - totalPaid,
                payments.Count,
                payments.Sum(),
                payout is not null,
                payout?.Amount,
                payout?.PayoutDate);
        }
    }
}
