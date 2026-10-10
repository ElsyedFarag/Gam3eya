using FluentValidation;
using Gam3eya.Application.Common.Interfaces;
using Gam3eya.Application.Features.Group.Common;
using Gam3eya.Application.Features.Reports.Dtos;
using Gam3eya.Domain.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Gam3eya.Application.Features.Reports.Queries.GetGroupInstallmentsReport
{
    public record GetGroupInstallmentsReportQuery(
        Guid GroupId,
        DateTime? From,
        DateTime? To,
        InstallmentStatus? Status,
        Guid? MemberId) : IRequest<GroupInstallmentsReportResponse>;

    public class GetGroupInstallmentsReportQueryValidator : AbstractValidator<GetGroupInstallmentsReportQuery>
    {
        public GetGroupInstallmentsReportQueryValidator()
        {
            RuleFor(x => x.GroupId).NotEmpty().WithMessage("معرّف الجروب مطلوب.");

            RuleFor(x => x)
                .Must(x => x.From is null || x.To is null || x.From <= x.To)
                .WithMessage("تاريخ البداية يجب ألا يكون بعد تاريخ النهاية.");
        }
    }

    /// <summary>
    /// Installments listing/breakdown for a group, filterable by DueDate
    /// range, status and member. From/To apply to DueDate.
    /// </summary>
    public class GetGroupInstallmentsReportQueryHandler
        : IRequestHandler<GetGroupInstallmentsReportQuery, GroupInstallmentsReportResponse>
    {
        private readonly IUnitOfWork _unitOfWork;
        private readonly ICurrentUserService _currentUser;

        public GetGroupInstallmentsReportQueryHandler(IUnitOfWork unitOfWork, ICurrentUserService currentUser)
        {
            _unitOfWork = unitOfWork;
            _currentUser = currentUser;
        }

        public async Task<GroupInstallmentsReportResponse> Handle(
            GetGroupInstallmentsReportQuery request,
            CancellationToken cancellationToken)
        {
            await GroupAuthorizationGuard.EnsureCanViewAsync(
                _unitOfWork, _currentUser, request.GroupId, cancellationToken);

            var query = _unitOfWork.Repository<Domain.Entities.Installment>()
                .Query()
                .Where(i => i.GroupId == request.GroupId);

            if (request.From is not null)
            {
                query = query.Where(i => i.DueDate >= request.From.Value);
            }

            if (request.To is not null)
            {
                query = query.Where(i => i.DueDate <= request.To.Value);
            }

            if (request.Status is not null)
            {
                query = query.Where(i => i.Status == request.Status.Value);
            }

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

            var items = installments.Select(i => new InstallmentReportLine(
                i.Id,
                i.GroupCycle.CycleNumber,
                i.GroupMemberId,
                i.GroupMember.User?.FirstName,
                i.GroupMember.User?.LastName,
                i.Amount,
                i.PaidAmount,
                i.RemainingAmount,
                i.Status.ToString(),
                i.DueDate,
                i.PaidAt)).ToList();

            var countByStatus = installments
                .GroupBy(i => i.Status.ToString())
                .ToDictionary(g => g.Key, g => g.Count());

            return new GroupInstallmentsReportResponse(
                request.GroupId,
                installments.Sum(i => i.Amount),
                installments.Sum(i => i.PaidAmount),
                installments.Sum(i => i.RemainingAmount),
                countByStatus,
                items);
        }
    }
}
