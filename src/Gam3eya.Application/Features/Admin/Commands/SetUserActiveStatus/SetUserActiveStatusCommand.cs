using Gam3eya.Application.Features.Admin.Common;
using FluentValidation;
using Gam3eya.Application.Common.Exceptions;
using Gam3eya.Application.Common.Interfaces;
using Gam3eya.Application.Features.Group.Common;
using Gam3eya.Contracts.Constants;
using Gam3eya.Domain.Entities;
using MediatR;
using Microsoft.AspNetCore.Identity;

namespace Gam3eya.Application.Features.Admin.Commands.SetUserActiveStatus
{
    public record SetUserActiveStatusCommand(Guid UserId, bool IsActive) : IRequest;

    public class SetUserActiveStatusCommandValidator : AbstractValidator<SetUserActiveStatusCommand>
    {
        public SetUserActiveStatusCommandValidator()
        {
            RuleFor(x => x.UserId).NotEmpty();
        }
    }

    /// <summary>
    /// Deactivating a user (IsActive = false) blocks future logins
    /// (LoginCommandHandler already checks this) and immediately revokes
    /// every active session, the same "cut access now, not just going
    /// forward" behavior as ChangePasswordCommand/ResetPasswordCommand -
    /// otherwise an already-issued access token would keep working for up
    /// to its remaining lifetime despite the account being deactivated.
    /// </summary>
    public class SetUserActiveStatusCommandHandler : IRequestHandler<SetUserActiveStatusCommand>
    {
        private readonly IUnitOfWork _unitOfWork;
        private readonly ICurrentUserService _currentUser;
        private readonly IRefreshTokenService _refreshTokenService;
        private readonly UserManager<ApplicationUser> _userManager;

        public SetUserActiveStatusCommandHandler(
            IUnitOfWork unitOfWork,
            ICurrentUserService currentUser,
            IRefreshTokenService refreshTokenService,
            UserManager<ApplicationUser> userManager)
        {
            _unitOfWork = unitOfWork;
            _currentUser = currentUser;
            _refreshTokenService = refreshTokenService;
            _userManager = userManager;
        }

        public async Task Handle(SetUserActiveStatusCommand request, CancellationToken cancellationToken)
        {
            if (!_currentUser.HasPermission(Permissions.UsersManage))
            {
                throw new UnauthorizedAccessException("Managing user accounts is restricted to administrators.");
            }

            if (_currentUser.UserId == request.UserId)
            {
                // Otherwise an admin could accidentally lock themselves
                // out of the back-office with no other admin around to
                // undo it - same class of guard as
                // MemberLookupGuard.IsLastActiveOwnerAsync elsewhere.
                throw new ConflictException("لا يمكنك تعطيل حسابك الخاص من هنا.");
            }

            var user = await _unitOfWork.Repository<ApplicationUser>()
                .GetByIdAsync(request.UserId, cancellationToken)
                ?? throw new NotFoundException("User", request.UserId);

            if (!GroupAuthorizationGuard.IsSuperAdmin(_currentUser))
            {
                var targetRoles = await _userManager.GetRolesAsync(user);

                if (targetRoles.Any(StaffAccess.IsStaffRole))
                {
                    // Any staff account (Admin, Finance, Support, Compliance,
                    // Auditor, SuperAdmin) can only be suspended or restored by
                    // the SuperAdmin. A plain Admin may only act on regular
                    // Users - otherwise one staff member could switch off
                    // their peers or their superiors.
                    throw new UnauthorizedAccessException(
                        "تعطيل أو تفعيل حساب موظف إداري مقصور على مسئول النظام (SuperAdmin).");
                }
            }

            var wasActive = user.IsActive;

            user.IsActive = request.IsActive;
            _unitOfWork.Repository<ApplicationUser>().Update(user);

            if (!request.IsActive)
            {
                await _refreshTokenService.RevokeAllActiveForUserAsync(
                    request.UserId,
                    _currentUser.IpAddress,
                    "Account deactivated by administrator",
                    cancellationToken);
            }

            await AdminAuditLogger.LogAsync(
                _unitOfWork, _currentUser,
                action: request.IsActive ? "UserActivated" : "UserDeactivated",
                entityName: nameof(ApplicationUser),
                entityId: user.Id,
                oldValues: new { IsActive = wasActive },
                newValues: new { IsActive = request.IsActive },
                cancellationToken);

            await _unitOfWork.SaveChangesAsync(cancellationToken);
        }
    }
}
