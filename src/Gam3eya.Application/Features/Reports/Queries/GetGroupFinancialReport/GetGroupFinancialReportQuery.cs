using FluentValidation;
using Gam3eya.Application.Common.Interfaces;
using Gam3eya.Application.Features.Group.Common;
using Gam3eya.Application.Features.Reports.Dtos;
using Gam3eya.Domain.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Gam3eya.Application.Features.Reports.Queries.GetGroupFinancialReport
{
    public record GetGroupFinancialReportQuery(
        Guid GroupId,
        DateTime? From,
        DateTime? To) : IRequest<GroupFinancialReportResponse>;

    public class GetGroupFinancialReportQueryValidator : AbstractValidator<GetGroupFinancialReportQuery>
    {
        public GetGroupFinancialReportQueryValidator()
        {
            RuleFor(x => x.GroupId).NotEmpty().WithMessage("معرّف الجروب مطلوب.");

            RuleFor(x => x)
                .Must(x => x.From is null || x.To is null || x.From <= x.To)
                .WithMessage("تاريخ البداية يجب ألا يكون بعد تاريخ النهاية.");
        }
    }

    /// <summary>
    /// Money-focused breakdown for a group, optionally windowed by
    /// PaymentDate/PayoutDate via From/To. TotalOutstanding is always a
    /// current snapshot (a date range on "how much is still owed today"
    /// wouldn't mean anything), everything else respects the window.
    /// </summary>
    public class GetGroupFinancialReportQueryHandler
        : IRequestHandler<GetGroupFinancialReportQuery, GroupFinancialReportResponse>
    {
        private readonly IUnitOfWork _unitOfWork;
        private readonly ICurrentUserService _currentUser;

        public GetGroupFinancialReportQueryHandler(IUnitOfWork unitOfWork, ICurrentUserService currentUser)
        {
            _unitOfWork = unitOfWork;
            _currentUser = currentUser;
        }

        public async Task<GroupFinancialReportResponse> Handle(
            GetGroupFinancialReportQuery request,
            CancellationToken cancellationToken)
        {
            await GroupAuthorizationGuard.EnsureCanViewAsync(
                _unitOfWork, _currentUser, request.GroupId, cancellationToken);

            var paymentsQuery = _unitOfWork.Repository<Domain.Entities.Payment>()
                .Query().AsNoTracking()
                .Where(p => p.GroupId == request.GroupId);

            if (request.From is not null)
            {
                paymentsQuery = paymentsQuery.Where(p => p.PaymentDate >= request.From.Value);
            }

            if (request.To is not null)
            {
                paymentsQuery = paymentsQuery.Where(p => p.PaymentDate <= request.To.Value);
            }

            var payments = await paymentsQuery
                .Select(p => new { p.Amount, p.IsReversed, p.PaymentMethod })
                .ToListAsync(cancellationToken);

            var validPayments = payments.Where(p => !p.IsReversed).ToList();
            var reversedPayments = payments.Where(p => p.IsReversed).ToList();

            var totalCollected = validPayments.Sum(p => p.Amount);
            var totalReversed = reversedPayments.Sum(p => p.Amount);

            var collectedByMethod = validPayments
                .GroupBy(p => p.PaymentMethod)
                .ToDictionary(g => g.Key.ToString(), g => g.Sum(p => p.Amount));

            var installmentTotals = await _unitOfWork.Repository<Domain.Entities.Installment>()
                .Query().AsNoTracking()
                .Where(i => i.GroupId == request.GroupId && i.Status != InstallmentStatus.Cancelled)
                .Select(i => new { i.Amount, i.PaidAmount })
                .ToListAsync(cancellationToken);

            var totalExpected = installmentTotals.Sum(i => i.Amount);
            var totalOutstanding = totalExpected - installmentTotals.Sum(i => i.PaidAmount);

            var payoutsQuery = _unitOfWork.Repository<Domain.Entities.Payout>()
                .Query().AsNoTracking()
                .Where(p => p.GroupId == request.GroupId && p.Status == PayoutStatus.Paid);

            if (request.From is not null)
            {
                payoutsQuery = payoutsQuery.Where(p => p.PayoutDate >= request.From.Value);
            }

            if (request.To is not null)
            {
                payoutsQuery = payoutsQuery.Where(p => p.PayoutDate <= request.To.Value);
            }

            var payouts = await payoutsQuery.Select(p => p.Amount).ToListAsync(cancellationToken);

            var collectionRate = totalExpected > 0
                ? Math.Round((totalExpected - totalOutstanding) / totalExpected * 100m, 2)
                : 0m;

            return new GroupFinancialReportResponse(
                request.GroupId,
                request.From,
                request.To,
                totalCollected,
                validPayments.Count,
                totalReversed,
                reversedPayments.Count,
                totalOutstanding,
                payouts.Sum(),
                payouts.Count,
                collectionRate,
                collectedByMethod);
        }
    }
}
