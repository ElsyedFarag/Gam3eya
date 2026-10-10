using FluentValidation;
using Gam3eya.Application.Common.Interfaces;
using Gam3eya.Application.Features.Group.Common;
using Gam3eya.Application.Features.Payouts.Dtos;
using Gam3eya.Contracts.Constants;
using Gam3eya.Contracts.Responses;
using Gam3eya.Domain.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Gam3eya.Application.Features.Payouts.Queries.GetGroupPayouts
{
    public record GetGroupPayoutsQuery(
        Guid GroupId,
        int PageNumber,
        int PageSize,
        PayoutStatus? Status,
        Guid? CycleId,
        Guid? BeneficiaryMemberId) : IRequest<PaginatedResponse<PayoutResponse>>;

    public class GetGroupPayoutsQueryValidator : AbstractValidator<GetGroupPayoutsQuery>
    {
        public GetGroupPayoutsQueryValidator()
        {
            RuleFor(x => x.GroupId).NotEmpty().WithMessage("معرّف الجروب مطلوب.");

            RuleFor(x => x.PageNumber)
                .GreaterThanOrEqualTo(1).WithMessage("رقم الصفحة يجب أن يكون 1 على الأقل.");

            RuleFor(x => x.PageSize)
                .GreaterThanOrEqualTo(1).WithMessage("حجم الصفحة يجب أن يكون 1 على الأقل.")
                .LessThanOrEqualTo(PaginationDefaults.MaxPageSize)
                .WithMessage($"حجم الصفحة يجب ألا يتجاوز {PaginationDefaults.MaxPageSize}.");
        }
    }

    public class GetGroupPayoutsQueryHandler
        : IRequestHandler<GetGroupPayoutsQuery, PaginatedResponse<PayoutResponse>>
    {
        private readonly IUnitOfWork _unitOfWork;
        private readonly ICurrentUserService _currentUser;

        public GetGroupPayoutsQueryHandler(IUnitOfWork unitOfWork, ICurrentUserService currentUser)
        {
            _unitOfWork = unitOfWork;
            _currentUser = currentUser;
        }

        public async Task<PaginatedResponse<PayoutResponse>> Handle(
            GetGroupPayoutsQuery request,
            CancellationToken cancellationToken)
        {
            await GroupAuthorizationGuard.EnsureCanViewAsync(
                _unitOfWork, _currentUser, request.GroupId, cancellationToken);

            var query = _unitOfWork.Repository<Domain.Entities.Payout>()
                .Query().AsNoTracking()
                .Where(p => p.GroupId == request.GroupId);

            if (request.Status is not null)
            {
                query = query.Where(p => p.Status == request.Status.Value);
            }

            if (request.CycleId is not null)
            {
                query = query.Where(p => p.GroupCycleId == request.CycleId.Value);
            }

            if (request.BeneficiaryMemberId is not null)
            {
                query = query.Where(p => p.BeneficiaryMemberId == request.BeneficiaryMemberId.Value);
            }

            var totalCount = await query.CountAsync(cancellationToken);

            var pageSize = Math.Min(request.PageSize, PaginationDefaults.MaxPageSize);
            var pageNumber = Math.Max(request.PageNumber, 1);

            var payouts = await query
                .OrderByDescending(p => p.PayoutDate)
                .Skip((pageNumber - 1) * pageSize)
                .Take(pageSize)
                .Include(p => p.GroupCycle)
                .Include(p => p.BeneficiaryMember)
                    .ThenInclude(m => m.User)
                .Include(p => p.RecordedByUser)
                .ToListAsync(cancellationToken);

            var items = payouts
                .Select(Common.PayoutMappingExtensions.ToResponse)
                .ToList();

            return PaginatedResponse<PayoutResponse>.Create(
                items,
                pageNumber,
                pageSize,
                totalCount);
        }
    }
}
