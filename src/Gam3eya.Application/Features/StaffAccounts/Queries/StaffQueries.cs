using Gam3eya.Application.Common.Interfaces;
using Gam3eya.Application.Features.StaffAccounts.Dtos;
using Gam3eya.Contracts.Constants;
using Gam3eya.Domain.Entities;
using MediatR;
using Microsoft.AspNetCore.Identity;

namespace Gam3eya.Application.Features.StaffAccounts.Queries;

/// <summary>Every account that holds at least one staff role, SuperAdmin only.</summary>
public record GetStaffMembersQuery : IRequest<IReadOnlyList<StaffMemberDto>>;

public class GetStaffMembersQueryHandler : IRequestHandler<GetStaffMembersQuery, IReadOnlyList<StaffMemberDto>>
{
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly ICurrentUserService _currentUser;

    public GetStaffMembersQueryHandler(UserManager<ApplicationUser> userManager, ICurrentUserService currentUser)
    {
        _userManager = userManager;
        _currentUser = currentUser;
    }

    public async Task<IReadOnlyList<StaffMemberDto>> Handle(GetStaffMembersQuery request, CancellationToken cancellationToken)
    {
        if (!_currentUser.HasPermission(Permissions.StaffManage))
        {
            throw new UnauthorizedAccessException("Managing staff accounts is restricted to the SuperAdmin.");
        }

        // A person can hold several staff roles; collect distinct users first.
        var users = new Dictionary<Guid, ApplicationUser>();
        foreach (var role in StaffAccess.StaffRoles)
        {
            foreach (var user in await _userManager.GetUsersInRoleAsync(role))
            {
                users.TryAdd(user.Id, user);
            }
        }

        var order = StaffAccess.StaffRoles.ToList();
        var result = new List<StaffMemberDto>(users.Count);
        foreach (var user in users.Values.OrderBy(u => u.FirstName).ThenBy(u => u.LastName))
        {
            var staffRoles = (await _userManager.GetRolesAsync(user))
                .Where(StaffAccess.IsStaffRole)
                .OrderBy(r => order.IndexOf(r))
                .ToList();

            result.Add(new StaffMemberDto(
                user.Id,
                $"{user.FirstName} {user.LastName}".Trim(),
                user.FirstName,
                user.LastName,
                user.Email ?? string.Empty,
                user.PhoneNumber,
                user.IsActive,
                user.EmailConfirmed,
                staffRoles,
                StaffAccess.PermissionsOf(staffRoles),
                user.CreatedAt,
                user.LastLoginAt));
        }

        return result;
    }
}

/// <summary>The caller's own staff roles and effective permissions (any staff role may ask).</summary>
public record GetMyStaffAccessQuery : IRequest<StaffAccessResponse>;

public class GetMyStaffAccessQueryHandler : IRequestHandler<GetMyStaffAccessQuery, StaffAccessResponse>
{
    private readonly ICurrentUserService _currentUser;

    public GetMyStaffAccessQueryHandler(ICurrentUserService currentUser) => _currentUser = currentUser;

    public Task<StaffAccessResponse> Handle(GetMyStaffAccessQuery request, CancellationToken cancellationToken)
    {
        var roles = _currentUser.Roles.Where(StaffAccess.IsStaffRole).ToList();
        return Task.FromResult(new StaffAccessResponse(roles, StaffAccess.PermissionsOf(roles)));
    }
}
