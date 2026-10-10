using FluentValidation;
using Gam3eya.Application.Common.Interfaces;
using Gam3eya.Application.Features.Group.Common;
using Gam3eya.Application.Features.Reports.Dtos;
using Gam3eya.Domain.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Gam3eya.Application.Features.Reports.Queries.GetGroupPayoutsReport
{
    public record GetGroupPayoutsReportQuery(
        Guid GroupId,
        DateTime? From,
        DateTime? To,
        PayoutStatus? Status) : IRequest<GroupPayoutsReportResponse>;

    public class GetGroupPayoutsReportQueryValidator : AbstractValidator<GetGroupPayoutsReportQuery>
    {
        public GetGroupPayoutsReportQueryValidator()
        {
            RuleFor(x => x.GroupId).NotEmpty().WithMessage("معرّف الجروب مطلوب.");

            RuleFor(x => x)
                .Must(x => x.From is null || x.To is null || x.From <= x.To)
                .WithMessage("تاريخ البداية يجب ألا يكون بعد تاريخ النهاية.");
        }
    }

    /// <summary>Payouts listing/breakdown for a group. From/To apply to PayoutDate.</summary>
    public class GetGroupPayoutsReportQueryHandler
        : IRequestHandler<GetGroupPayoutsReportQuery, GroupPayoutsReportResponse>
    {
        private readonly IUnitOfWork _unitOfWork;
        private readonly ICurrentUserService _currentUser;

        public GetGroupPayoutsReportQueryHandler(IUnitOfWork unitOfWork, ICurrentUserService currentUser)
        {
            _unitOfWork = unitOfWork;
            _currentUser = currentUser;
        }

        public async Task<GroupPayoutsReportResponse> Handle(
            GetGroupPayoutsReportQuery request,
            CancellationToken cancellationToken)
        {
            await GroupAuthorizationGuard.EnsureCanViewAsync(
                _unitOfWork, _currentUser, request.GroupId, cancellationToken);

            var query = _unitOfWork.Repository<Domain.Entities.Payout>()
                .Query()
                .Where(p => p.GroupId == request.GroupId);

            if (request.From is not null)
            {
                query = query.Where(p => p.PayoutDate >= request.From.Value);
            }

            if (request.To is not null)
            {
                query = query.Where(p => p.PayoutDate <= request.To.Value);
            }

            if (request.Status is not null)
            {
                query = query.Where(p => p.Status == request.Status.Value);
            }

            var payouts = await query
                .Include(p => p.GroupCycle)
                .Include(p => p.BeneficiaryMember)
                    .ThenInclude(m => m.User)
                .OrderByDescending(p => p.PayoutDate)
                .AsNoTracking()
                .ToListAsync(cancellationToken);

            var items = payouts.Select(p => new PayoutReportLine(
                p.Id,
                p.GroupCycle.CycleNumber,
                p.BeneficiaryMemberId,
                p.BeneficiaryMember.User?.FirstName,
                p.BeneficiaryMember.User?.LastName,
                p.Amount,
                p.Status.ToString(),
                p.PayoutDate)).ToList();

            var paid = payouts.Where(p => p.Status == PayoutStatus.Paid).ToList();
            var pending = payouts.Where(p => p.Status == PayoutStatus.Pending).ToList();
            var cancelled = payouts.Where(p => p.Status == PayoutStatus.Cancelled).ToList();

            return new GroupPayoutsReportResponse(
                request.GroupId,
                paid.Sum(p => p.Amount),
                paid.Count,
                pending.Sum(p => p.Amount),
                pending.Count,
                cancelled.Sum(p => p.Amount),
                cancelled.Count,
                items);
        }
    }
}
