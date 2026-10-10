using FluentValidation;
using Gam3eya.Application.Common.Interfaces;
using Gam3eya.Application.Features.Admin.Dtos;
using Gam3eya.Application.Features.Group.Common;
using Gam3eya.Contracts.Constants;
using Gam3eya.Contracts.Responses;
using Gam3eya.Domain.Entities;
using Gam3eya.Domain.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Gam3eya.Application.Features.Admin.Queries.GetAdminGroups
{
    public record GetAdminGroupsQuery(
        int PageNumber,
        int PageSize,
        string? Search,
        Status? Status) : IRequest<PaginatedResponse<AdminGroupListItem>>;

    public class GetAdminGroupsQueryValidator : AbstractValidator<GetAdminGroupsQuery>
    {
        public GetAdminGroupsQueryValidator()
        {
            RuleFor(x => x.PageNumber).GreaterThanOrEqualTo(1);
            RuleFor(x => x.PageSize).GreaterThanOrEqualTo(1).LessThanOrEqualTo(PaginationDefaults.MaxPageSize);
        }
    }

    /// <summary>
    /// Every group platform-wide, regardless of whether the caller
    /// belongs to it - the group-scoped endpoints elsewhere
    /// (GroupsController) deliberately never expose this, since a regular
    /// Owner/Manager has no business seeing other people's groups. This
    /// is the one place that view exists, and it's admin-only.
    /// </summary>
    public class GetAdminGroupsQueryHandler : IRequestHandler<GetAdminGroupsQuery, PaginatedResponse<AdminGroupListItem>>
    {
        private readonly IUnitOfWork _unitOfWork;
        private readonly ICurrentUserService _currentUser;

        public GetAdminGroupsQueryHandler(IUnitOfWork unitOfWork, ICurrentUserService currentUser)
        {
            _unitOfWork = unitOfWork;
            _currentUser = currentUser;
        }

        public async Task<PaginatedResponse<AdminGroupListItem>> Handle(
            GetAdminGroupsQuery request,
            CancellationToken cancellationToken)
        {
            if (!_currentUser.HasPermission(Permissions.GroupsView))
            {
                throw new UnauthorizedAccessException("The admin group list is restricted to administrators.");
            }

            var query = _unitOfWork.Repository<Gam3eya.Domain.Entities.Group>().Query().AsNoTracking();

            if (!string.IsNullOrWhiteSpace(request.Search))
            {
                var term = request.Search.Trim().ToLowerInvariant();
                query = query.Where(g => g.Name.ToLower().Contains(term));
            }

            if (request.Status is not null)
            {
                query = query.Where(g => g.Status == request.Status.Value);
            }

            var totalCount = await query.CountAsync(cancellationToken);

            var pageSize = Math.Min(request.PageSize, PaginationDefaults.MaxPageSize);
            var pageNumber = Math.Max(request.PageNumber, 1);

            var pageGroups = await query
                .OrderByDescending(g => g.CreatedAt)
                .Skip((pageNumber - 1) * pageSize)
                .Take(pageSize)
                .Select(g => new
                {
                    g.Id,
                    g.Name,
                    g.Status,
                    g.Currency,
                    g.ContributionAmount,
                    g.Frequency,
                    g.StartDate,
                    g.CreatedAt,
                    MembersCount = g.Members.Count(m => m.Status == GroupMemberStatus.Active),
                    OwnerName = g.Members
                        .Where(m => m.Role == GroupMemberRole.Owner && m.Status == GroupMemberStatus.Active)
                        .Select(m => m.User.FirstName + " " + m.User.LastName)
                        .FirstOrDefault(),
                })
                .ToListAsync(cancellationToken);

            var items = pageGroups
                .Select(g => new AdminGroupListItem(
                    g.Id,
                    g.Name,
                    g.Status.ToString(),
                    g.Currency.ToString(),
                    g.ContributionAmount,
                    g.Frequency.ToString(),
                    g.MembersCount,
                    g.OwnerName,
                    g.StartDate,
                    g.CreatedAt))
                .ToList();

            return PaginatedResponse<AdminGroupListItem>.Create(items, pageNumber, pageSize, totalCount);
        }
    }
}
