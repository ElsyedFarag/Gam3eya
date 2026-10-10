using FluentValidation;
using Gam3eya.Application.Common.Exceptions;
using Gam3eya.Application.Common.Interfaces;
using Gam3eya.Application.Features.Admin.Common;
using Gam3eya.Application.Features.StaffAccounts.Dtos;
using Gam3eya.Contracts.Constants;
using Gam3eya.Domain.Entities;
using MediatR;
using Microsoft.AspNetCore.Identity;

// FluentValidation also defines a ValidationException; we mean the application one.
using ValidationException = Gam3eya.Application.Common.Exceptions.ValidationException;

namespace Gam3eya.Application.Features.StaffAccounts.Commands;

/// <summary>An empty list removes every staff role: the person becomes an ordinary user again.</summary>
public record SetStaffRolesCommand(Guid UserId, SetStaffRolesRequest Request) : IRequest;

public class SetStaffRolesCommandValidator : AbstractValidator<SetStaffRolesCommand>
{
    public SetStaffRolesCommandValidator()
    {
        RuleFor(x => x.UserId).NotEmpty();
        RuleFor(x => x.Request.Roles).NotNull();
        RuleForEach(x => x.Request.Roles)
            .Must(StaffAccess.IsStaffRole)
            .WithMessage("دور غير معروف: {PropertyValue}");
    }
}

/// <summary>
/// Replaces the target's STAFF roles with the requested set; the ordinary "User" role is never touched.
///
/// Guards:
///  - SuperAdmin only (StaffManage).
///  - You cannot change your own roles. That also makes "removed the last SuperAdmin" impossible:
///    the caller is a SuperAdmin and is never the target, so at least one always remains.
///  - The target's refresh tokens are revoked so the change is not just "going forward" - their next
///    token refresh picks up the new roles. An access token already issued keeps its old roles until it
///    expires (JwtSettings:ExpiryMinutes; 15 in the production example config) - the same window that
///    already applies to deactivating an account.
/// </summary>
public class SetStaffRolesCommandHandler : IRequestHandler<SetStaffRolesCommand>
{
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly IUnitOfWork _unitOfWork;
    private readonly ICurrentUserService _currentUser;
    private readonly IRefreshTokenService _refreshTokenService;

    public SetStaffRolesCommandHandler(
        UserManager<ApplicationUser> userManager,
        IUnitOfWork unitOfWork,
        ICurrentUserService currentUser,
        IRefreshTokenService refreshTokenService)
    {
        _userManager = userManager;
        _unitOfWork = unitOfWork;
        _currentUser = currentUser;
        _refreshTokenService = refreshTokenService;
    }

    public async Task Handle(SetStaffRolesCommand command, CancellationToken cancellationToken)
    {
        if (!_currentUser.HasPermission(Permissions.StaffManage))
        {
            throw new UnauthorizedAccessException("Changing staff roles is restricted to the SuperAdmin.");
        }

        if (_currentUser.UserId == command.UserId)
        {
            throw new ConflictException("لا يمكنك تعديل أدوارك بنفسك. اطلب من مسئول نظام آخر.");
        }

        var user = await _userManager.FindByIdAsync(command.UserId.ToString())
            ?? throw new NotFoundException("User", command.UserId);

        var wanted = command.Request.Roles.Distinct().ToHashSet();
        var current = (await _userManager.GetRolesAsync(user)).Where(StaffAccess.IsStaffRole).ToHashSet();

        var toAdd = wanted.Except(current).ToList();
        var toRemove = current.Except(wanted).ToList();

        if (toAdd.Count == 0 && toRemove.Count == 0)
        {
            return; // nothing to change: no audit noise, no needless session revocation
        }

        if (toRemove.Count > 0)
        {
            Check(await _userManager.RemoveFromRolesAsync(user, toRemove));
        }

        if (toAdd.Count > 0)
        {
            Check(await _userManager.AddToRolesAsync(user, toAdd));
        }

        await _refreshTokenService.RevokeAllActiveForUserAsync(
            user.Id,
            _currentUser.IpAddress,
            "Staff roles changed by administrator",
            cancellationToken);

        await AdminAuditLogger.LogAsync(
            _unitOfWork, _currentUser,
            action: "StaffRolesChanged",
            entityName: nameof(ApplicationUser),
            entityId: user.Id,
            oldValues: new { Roles = current.OrderBy(r => r).ToList() },
            newValues: new { Roles = wanted.OrderBy(r => r).ToList() },
            cancellationToken);

        await _unitOfWork.SaveChangesAsync(cancellationToken);
    }

    private static void Check(IdentityResult result)
    {
        if (!result.Succeeded)
        {
            throw new ValidationException(result.Errors
                .GroupBy(e => e.Code)
                .ToDictionary(g => g.Key, g => g.Select(e => e.Description).ToArray()));
        }
    }
}
