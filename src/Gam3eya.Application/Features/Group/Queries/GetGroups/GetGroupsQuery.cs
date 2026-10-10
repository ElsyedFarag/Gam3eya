using FluentValidation;
using Gam3eya.Application.Common.Interfaces;
using Gam3eya.Application.Features.Group.Common;
using Gam3eya.Application.Features.Group.Dtos;
using Gam3eya.Contracts.Constants;
using Gam3eya.Contracts.Responses;
using Gam3eya.Domain.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Gam3eya.Application.Features.Group.Queries.GetGroups
{
    public record GetGroupsQuery(
        int PageNumber,
        int PageSize,
        string? Search,
        Status? Status,
        Frequency? Frequency) : IRequest<PaginatedResponse<GroupResponse>>;

    public class GetGroupsQueryValidator : AbstractValidator<GetGroupsQuery>
    {
        public GetGroupsQueryValidator()
        {
            RuleFor(x => x.PageNumber)
                .GreaterThanOrEqualTo(1).WithMessage("رقم الصفحة يجب أن يكون 1 على الأقل.");

            RuleFor(x => x.PageSize)
                .GreaterThanOrEqualTo(1).WithMessage("حجم الصفحة يجب أن يكون 1 على الأقل.")
                .LessThanOrEqualTo(PaginationDefaults.MaxPageSize)
                .WithMessage($"حجم الصفحة يجب ألا يتجاوز {PaginationDefaults.MaxPageSize}.");
        }
    }

    public class GetGroupsQueryHandler
        : IRequestHandler<GetGroupsQuery, PaginatedResponse<GroupResponse>>
    {
        private readonly IUnitOfWork _unitOfWork;
        private readonly ICurrentUserService _currentUser;

        public GetGroupsQueryHandler(IUnitOfWork unitOfWork, ICurrentUserService currentUser)
        {
            _unitOfWork = unitOfWork;
            _currentUser = currentUser;
        }

        public async Task<PaginatedResponse<GroupResponse>> Handle(
            GetGroupsQuery request,
            CancellationToken cancellationToken)
        {
            var query = _unitOfWork.Repository<Domain.Entities.Group>().Query().AsNoTracking();

            // Non-admins only ever see groups they actually belong to.
            if (!GroupAuthorizationGuard.IsGlobalAdmin(_currentUser))
            {
                var userId = _currentUser.UserId
                    ?? throw new UnauthorizedAccessException("Authentication is required.");

                query = query.Where(g => g.Members.Any(
                    m => m.UserId == userId && m.Status == GroupMemberStatus.Active));
            }

            if (!string.IsNullOrWhiteSpace(request.Search))
            {
                var search = request.Search.Trim();
                query = query.Where(g => EF.Functions.Like(g.Name, $"%{search}%"));
            }

            if (request.Status is not null)
            {
                query = query.Where(g => g.Status == request.Status);
            }

            if (request.Frequency is not null)
            {
                query = query.Where(g => g.Frequency == request.Frequency);
            }

            var totalCount = await query.CountAsync(cancellationToken);

            var pageSize = Math.Min(request.PageSize, PaginationDefaults.MaxPageSize);
            var pageNumber = Math.Max(request.PageNumber, 1);

            var groups = await query
                .OrderByDescending(g => g.CreatedAt)
                .Skip((pageNumber - 1) * pageSize)
                .Take(pageSize)
                .Select(g => new
                {
                    Group = g,
                    ActiveMembersCount = g.Members.Count(m => m.Status == GroupMemberStatus.Active)
                })
                .ToListAsync(cancellationToken);

            var items = groups
                .Select(x => new GroupResponse(
                    x.Group.Id,
                    x.Group.Name,
                    x.Group.Description,
                    x.Group.ContributionAmount,
                    x.Group.Frequency.ToString(),
                    x.Group.StartDate,
                    x.Group.EndDate,
                    x.Group.Currency.ToString(),
                    x.Group.Status.ToString(),
                    x.ActiveMembersCount,
                    x.Group.CreatedAt,
                    x.Group.CreatedBy,
                    x.Group.UpdatedAt))
                .ToList();

            return PaginatedResponse<GroupResponse>.Create(
                items,
                pageNumber,
                pageSize,
                totalCount);
        }
    }
}
