using FluentValidation;
using Gam3eya.Application.Common.Exceptions;
using Gam3eya.Application.Common.Interfaces;
using Gam3eya.Application.Features.Admin.Common;
using Gam3eya.Application.Features.StaffAccounts.Dtos;
using Gam3eya.Contracts.Constants;
using Gam3eya.Domain.Entities;
using MediatR;
using Microsoft.AspNetCore.Identity;

namespace Gam3eya.Application.Features.StaffAccounts.Commands;

public record ResendStaffInvitationCommand(Guid UserId) : IRequest;

public class ResendStaffInvitationCommandValidator : AbstractValidator<ResendStaffInvitationCommand>
{
    public ResendStaffInvitationCommandValidator() => RuleFor(x => x.UserId).NotEmpty();
}

/// <summary>
/// Sends a fresh "choose your password" link to a staff account that has never signed in
/// (the first email was lost, expired, or SMTP was down). Deliberately limited to accounts
/// that never logged in: for anyone who has, the normal "forgot password" flow applies and
/// this endpoint can't be used to trigger resets for active colleagues.
/// Unlike creation, a failed send IS an error here - sending is the whole point of the call.
/// </summary>
public class ResendStaffInvitationCommandHandler : IRequestHandler<ResendStaffInvitationCommand>
{
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly IUnitOfWork _unitOfWork;
    private readonly ICurrentUserService _currentUser;
    private readonly IEmailService _emailService;

    public ResendStaffInvitationCommandHandler(
        UserManager<ApplicationUser> userManager,
        IUnitOfWork unitOfWork,
        ICurrentUserService currentUser,
        IEmailService emailService)
    {
        _userManager = userManager;
        _unitOfWork = unitOfWork;
        _currentUser = currentUser;
        _emailService = emailService;
    }

    public async Task Handle(ResendStaffInvitationCommand command, CancellationToken cancellationToken)
    {
        if (!_currentUser.HasPermission(Permissions.StaffManage))
        {
            throw new UnauthorizedAccessException("Managing staff accounts is restricted to the SuperAdmin.");
        }

        var user = await _userManager.FindByIdAsync(command.UserId.ToString())
            ?? throw new NotFoundException("User", command.UserId);

        var staffRoles = (await _userManager.GetRolesAsync(user)).Where(StaffAccess.IsStaffRole).ToList();
        if (staffRoles.Count == 0)
        {
            throw new NotFoundException("User", command.UserId); // not a staff account: same answer as "no such user"
        }

        if (user.LastLoginAt is not null)
        {
            throw new ConflictException("هذا الموظف سجّل دخوله بالفعل. لو نسي كلمة المرور يستخدم \"نسيت كلمة المرور\" من صفحة الدخول.");
        }

        if (!user.IsActive)
        {
            throw new ConflictException("الحساب معطّل. فعّله أولاً.");
        }

        var token = await _userManager.GeneratePasswordResetTokenAsync(user);
        await _emailService.SendStaffInvitationAsync(
            user.Email!, user.FirstName, user.Id.ToString(), token,
            staffRoles.Select(StaffRoleCatalog.LabelOf).ToList(), cancellationToken);

        await AdminAuditLogger.LogAsync(
            _unitOfWork, _currentUser,
            action: "StaffInvitationResent",
            entityName: nameof(ApplicationUser),
            entityId: user.Id,
            oldValues: null,
            newValues: new { user.Email },
            cancellationToken);
        await _unitOfWork.SaveChangesAsync(cancellationToken);
    }
}
