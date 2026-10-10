using FluentValidation;
using Gam3eya.Application.Common.Interfaces;
using Gam3eya.Application.Features.Cycles.Dtos;
using Gam3eya.Application.Features.Group.Common;
using Gam3eya.Contracts.Constants;
using Gam3eya.Contracts.Responses;
using Gam3eya.Domain.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Gam3eya.Application.Features.Cycles.Queries.GetGroupCycles
{
    public record GetGroupCyclesQuery(
        Guid GroupId,
        int PageNumber,
        int PageSize,
        GroupCycleStatus? Status) : IRequest<PaginatedResponse<GroupCycleResponse>>;

    public class GetGroupCyclesQueryValidator : AbstractValidator<GetGroupCyclesQuery>
    {
        public GetGroupCyclesQueryValidator()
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

    public class GetGroupCyclesQueryHandler
        : IRequestHandler<GetGroupCyclesQuery, PaginatedResponse<GroupCycleResponse>>
    {
        private readonly IUnitOfWork _unitOfWork;
        private readonly ICurrentUserService _currentUser;

        public GetGroupCyclesQueryHandler(IUnitOfWork unitOfWork, ICurrentUserService currentUser)
        {
            _unitOfWork = unitOfWork;
            _currentUser = currentUser;
        }

        public async Task<PaginatedResponse<GroupCycleResponse>> Handle(
            GetGroupCyclesQuery request,
            CancellationToken cancellationToken)
        {
            await GroupAuthorizationGuard.EnsureCanViewAsync(
                _unitOfWork, _currentUser, request.GroupId, cancellationToken);

            var query = _unitOfWork.Repository<Domain.Entities.GroupCycle>()
                .Query().AsNoTracking()
                .Where(c => c.GroupId == request.GroupId);

            if (request.Status is not null)
            {
                query = query.Where(c => c.Status == request.Status);
            }

            var totalCount = await query.CountAsync(cancellationToken);

            var pageSize = Math.Min(request.PageSize, PaginationDefaults.MaxPageSize);
            var pageNumber = Math.Max(request.PageNumber, 1);

            var cycles = await query
                .OrderBy(c => c.CycleNumber)
                .Skip((pageNumber - 1) * pageSize)
                .Take(pageSize)
                .Include(c => c.BeneficiaryMember)
                    .ThenInclude(m => m.User)
                .ToListAsync(cancellationToken);

            var items = cycles
                .Select(Common.CycleMappingExtensions.ToResponse)
                .ToList();

            return PaginatedResponse<GroupCycleResponse>.Create(
                items,
                pageNumber,
                pageSize,
                totalCount);
        }
    }
}
