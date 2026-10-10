using FluentValidation;
using Gam3eya.Application.Common.Interfaces;
using Gam3eya.Application.Features.Admin.Dtos;
using Gam3eya.Application.Features.Group.Common;
using Gam3eya.Contracts.Constants;
using Gam3eya.Contracts.Responses;
using Gam3eya.Domain.Entities;
using MediatR;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace Gam3eya.Application.Features.Admin.Queries.GetAdminUsers
{
    public record GetAdminUsersQuery(
        int PageNumber,
        int PageSize,
        string? Search,
        bool? IsActive) : IRequest<PaginatedResponse<AdminUserListItem>>;

    public class GetAdminUsersQueryValidator : AbstractValidator<GetAdminUsersQuery>
    {
        public GetAdminUsersQueryValidator()
        {
            RuleFor(x => x.PageNumber).GreaterThanOrEqualTo(1);
            RuleFor(x => x.PageSize).GreaterThanOrEqualTo(1).LessThanOrEqualTo(PaginationDefaults.MaxPageSize);
        }
    }

    /// <summary>
    /// Search is a plain case-insensitive "contains" over name/email/phone
    /// - unlike Features.Users.Queries.LookupUserByContact (exact-match
    /// only, by design, to stop a regular member enumerating other
    /// users' accounts), this is an admin-only tool where broader search
    /// is the actual point.
    /// </summary>
    public class GetAdminUsersQueryHandler : IRequestHandler<GetAdminUsersQuery, PaginatedResponse<AdminUserListItem>>
    {
        private readonly IUnitOfWork _unitOfWork;
        private readonly ICurrentUserService _currentUser;
        private readonly UserManager<ApplicationUser> _userManager;

        public GetAdminUsersQueryHandler(
            IUnitOfWork unitOfWork,
            ICurrentUserService currentUser,
            UserManager<ApplicationUser> userManager)
        {
            _unitOfWork = unitOfWork;
            _currentUser = currentUser;
            _userManager = userManager;
        }

        public async Task<PaginatedResponse<AdminUserListItem>> Handle(
            GetAdminUsersQuery request,
            CancellationToken cancellationToken)
        {
            if (!_currentUser.HasPermission(Permissions.UsersView))
            {
                throw new UnauthorizedAccessException("The admin user list is restricted to administrators.");
            }

            var query = _unitOfWork.Repository<ApplicationUser>().Query().AsNoTracking();

            if (!string.IsNullOrWhiteSpace(request.Search))
            {
                var term = request.Search.Trim().ToLowerInvariant();
                query = query.Where(u =>
                    u.FirstName.ToLower().Contains(term)
                    || u.LastName.ToLower().Contains(term)
                    || (u.Email != null && u.Email.ToLower().Contains(term))
                    || (u.PhoneNumber != null && u.PhoneNumber.Contains(term)));
            }

            if (request.IsActive is not null)
            {
                query = query.Where(u => u.IsActive == request.IsActive.Value);
            }

            var totalCount = await query.CountAsync(cancellationToken);

            var pageSize = Math.Min(request.PageSize, PaginationDefaults.MaxPageSize);
            var pageNumber = Math.Max(request.PageNumber, 1);

            var pageUsers = await query
                .OrderByDescending(u => u.CreatedAt)
                .Skip((pageNumber - 1) * pageSize)
                .Take(pageSize)
                .ToListAsync(cancellationToken);

            var pageUserIds = pageUsers.Select(u => u.Id).ToList();

            var groupCounts = await _unitOfWork.Repository<GroupMember>()
                .Query().AsNoTracking()
                .Where(m => pageUserIds.Contains(m.UserId))
                .GroupBy(m => m.UserId)
                .Select(g => new { UserId = g.Key, Count = g.Count() })
                .ToListAsync(cancellationToken);

            var items = new List<AdminUserListItem>(pageUsers.Count);
            foreach (var user in pageUsers)
            {
                // One GetRolesAsync call per row: page size is capped at
                // PaginationDefaults.MaxPageSize (100) and this is an
                // internal admin tool with light traffic, so the extra
                // round-trips are an acceptable trade for reusing
                // UserManager directly rather than hand-rolling a join
                // against AspNetUserRoles/AspNetRoles.
                var roles = await _userManager.GetRolesAsync(user);

                items.Add(new AdminUserListItem(
                    user.Id,
                    $"{user.FirstName} {user.LastName}".Trim(),
                    user.Email ?? string.Empty,
                    user.PhoneNumber,
                    user.EmailConfirmed,
                    user.PhoneNumberConfirmed,
                    user.IsActive,
                    roles.ToList(),
                    groupCounts.FirstOrDefault(g => g.UserId == user.Id)?.Count ?? 0,
                    user.CreatedAt,
                    user.LastLoginAt));
            }

            return PaginatedResponse<AdminUserListItem>.Create(items, pageNumber, pageSize, totalCount);
        }
    }
}
