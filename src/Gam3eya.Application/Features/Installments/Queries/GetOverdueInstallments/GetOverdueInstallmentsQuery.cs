using FluentValidation;
using Gam3eya.Application.Common.Interfaces;
using Gam3eya.Application.Features.Group.Common;
using Gam3eya.Application.Features.Installments.Dtos;
using Gam3eya.Contracts.Constants;
using Gam3eya.Contracts.Responses;
using Gam3eya.Domain.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Gam3eya.Application.Features.Installments.Queries.GetOverdueInstallments
{
    public record GetOverdueInstallmentsQuery(
        int PageNumber,
        int PageSize,
        Guid? GroupId) : IRequest<PaginatedResponse<InstallmentResponse>>;

    public class GetOverdueInstallmentsQueryValidator : AbstractValidator<GetOverdueInstallmentsQuery>
    {
        public GetOverdueInstallmentsQueryValidator()
        {
            RuleFor(x => x.PageNumber)
                .GreaterThanOrEqualTo(1).WithMessage("رقم الصفحة يجب أن يكون 1 على الأقل.");

            RuleFor(x => x.PageSize)
                .GreaterThanOrEqualTo(1).WithMessage("حجم الصفحة يجب أن يكون 1 على الأقل.")
                .LessThanOrEqualTo(PaginationDefaults.MaxPageSize)
                .WithMessage($"حجم الصفحة يجب ألا يتجاوز {PaginationDefaults.MaxPageSize}.");
        }
    }

    /// <summary>
    /// No {groupId} in the route, so scope is resolved by role: a GroupId
    /// filter is honored only after the caller's access to that specific
    /// group is confirmed; a global admin with no GroupId sees the whole
    /// system; anyone else with no GroupId only ever sees installments tied
    /// to their own membership, never another member's.
    /// </summary>
    public class GetOverdueInstallmentsQueryHandler
        : IRequestHandler<GetOverdueInstallmentsQuery, PaginatedResponse<InstallmentResponse>>
    {
        private readonly IUnitOfWork _unitOfWork;
        private readonly ICurrentUserService _currentUser;

        public GetOverdueInstallmentsQueryHandler(IUnitOfWork unitOfWork, ICurrentUserService currentUser)
        {
            _unitOfWork = unitOfWork;
            _currentUser = currentUser;
        }

        public async Task<PaginatedResponse<InstallmentResponse>> Handle(
            GetOverdueInstallmentsQuery request,
            CancellationToken cancellationToken)
        {
            var query = _unitOfWork.Repository<Domain.Entities.Installment>()
                .Query().AsNoTracking()
                .Where(i => i.Status == InstallmentStatus.Overdue);

            if (request.GroupId is not null)
            {
                await GroupAuthorizationGuard.EnsureCanViewAsync(
                    _unitOfWork, _currentUser, request.GroupId.Value, cancellationToken);

                query = query.Where(i => i.GroupId == request.GroupId.Value);
            }
            else if (!GroupAuthorizationGuard.IsGlobalAdmin(_currentUser))
            {
                var userId = _currentUser.UserId
                    ?? throw new UnauthorizedAccessException("Authentication is required.");

                query = query.Where(i => i.GroupMember.UserId == userId);
            }

            var totalCount = await query.CountAsync(cancellationToken);

            var pageSize = Math.Min(request.PageSize, PaginationDefaults.MaxPageSize);
            var pageNumber = Math.Max(request.PageNumber, 1);

            var installments = await query
                .OrderBy(i => i.DueDate)
                .Skip((pageNumber - 1) * pageSize)
                .Take(pageSize)
                .Include(i => i.GroupCycle)
                .Include(i => i.GroupMember)
                    .ThenInclude(m => m.User)
                .ToListAsync(cancellationToken);

            var items = installments
                .Select(Common.InstallmentMappingExtensions.ToResponse)
                .ToList();

            return PaginatedResponse<InstallmentResponse>.Create(
                items,
                pageNumber,
                pageSize,
                totalCount);
        }
    }
}
