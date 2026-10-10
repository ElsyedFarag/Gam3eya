using System.Security.Cryptography;
using FluentValidation;
using Gam3eya.Application.Common.Exceptions;
using Gam3eya.Application.Common.Interfaces;
using Gam3eya.Application.Features.Admin.Common;
using Gam3eya.Application.Features.StaffAccounts.Dtos;
using Gam3eya.Contracts.Constants;
using Gam3eya.Domain.Entities;
using MediatR;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Logging;

// FluentValidation also defines a ValidationException; we mean the application one.
using ValidationException = Gam3eya.Application.Common.Exceptions.ValidationException;

namespace Gam3eya.Application.Features.StaffAccounts.Commands;

public record CreateStaffCommand(CreateStaffRequest Request) : IRequest<CreateStaffResult>;

public class CreateStaffCommandValidator : AbstractValidator<CreateStaffCommand>
{
    public CreateStaffCommandValidator()
    {
        RuleFor(x => x.Request.Email).NotEmpty().EmailAddress().MaximumLength(256);
        RuleFor(x => x.Request.FirstName).NotEmpty().MaximumLength(50);
        RuleFor(x => x.Request.LastName).NotEmpty().MaximumLength(50);
        RuleFor(x => x.Request.PhoneNumber).MaximumLength(20);
        RuleFor(x => x.Request.Roles)
            .NotEmpty().WithMessage("لازم تختار دور واحد على الأقل.");
        RuleForEach(x => x.Request.Roles)
            .Must(StaffAccess.IsStaffRole)
            .WithMessage("دور غير معروف: {PropertyValue}");
    }
}

/// <summary>
/// SuperAdmin creates a back-office account. The new person chooses their OWN
/// password through an emailed one-time link - the SuperAdmin never sees it,
/// and the throwaway random password set here is never shown, logged or stored
/// anywhere else. The account also gets the ordinary "User" role like every
/// account, so staff can use the member-facing app normally.
/// </summary>
public class CreateStaffCommandHandler : IRequestHandler<CreateStaffCommand, CreateStaffResult>
{
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly IUnitOfWork _unitOfWork;
    private readonly ICurrentUserService _currentUser;
    private readonly IEmailService _emailService;
    private readonly ILogger<CreateStaffCommandHandler> _logger;

    public CreateStaffCommandHandler(
        UserManager<ApplicationUser> userManager,
        IUnitOfWork unitOfWork,
        ICurrentUserService currentUser,
        IEmailService emailService,
        ILogger<CreateStaffCommandHandler> logger)
    {
        _userManager = userManager;
        _unitOfWork = unitOfWork;
        _currentUser = currentUser;
        _emailService = emailService;
        _logger = logger;
    }

    public async Task<CreateStaffResult> Handle(CreateStaffCommand command, CancellationToken cancellationToken)
    {
        if (!_currentUser.HasPermission(Permissions.StaffManage))
        {
            throw new UnauthorizedAccessException("Creating staff accounts is restricted to the SuperAdmin.");
        }

        var request = command.Request;
        var email = request.Email.Trim().ToLowerInvariant();

        if (await _userManager.FindByEmailAsync(email) is not null)
        {
            throw new ConflictException("يوجد حساب بهذا البريد الإلكتروني بالفعل. لإعطائه دورًا إداريًا استخدم تعديل الأدوار من قائمة الموظفين أو المستخدمين.");
        }

        var roles = request.Roles.Distinct().ToList();

        var user = new ApplicationUser
        {
            Id = Guid.NewGuid(),
            FirstName = request.FirstName.Trim(),
            LastName = request.LastName.Trim(),
            Email = email,
            UserName = email,
            PhoneNumber = string.IsNullOrWhiteSpace(request.PhoneNumber) ? null : request.PhoneNumber.Trim(),
            // The SuperAdmin vouches for this address; the one-time link below is what proves
            // the person controls it. AcceptedTermsAt stays null so the normal terms gate
            // shows on their first login.
            EmailConfirmed = true,
            IsActive = true,
        };

        // Meets the password policy (8+, upper, lower, digit) and is thrown away - see class doc.
        var throwawayPassword = Convert.ToBase64String(RandomNumberGenerator.GetBytes(24)) + "aA1";

        var create = await _userManager.CreateAsync(user, throwawayPassword);
        if (!create.Succeeded)
        {
            throw new ValidationException(create.Errors
                .GroupBy(e => e.Code)
                .ToDictionary(g => g.Key, g => g.Select(e => e.Description).ToArray()));
        }

        var addRoles = await _userManager.AddToRolesAsync(user, [.. roles, Roles.User]);
        if (!addRoles.Succeeded)
        {
            // Don't leave a half-configured account behind (nobody knows its password anyway).
            await _userManager.DeleteAsync(user);
            throw new ValidationException(addRoles.Errors
                .GroupBy(e => e.Code)
                .ToDictionary(g => g.Key, g => g.Select(e => e.Description).ToArray()));
        }

        await AdminAuditLogger.LogAsync(
            _unitOfWork, _currentUser,
            action: "StaffCreated",
            entityName: nameof(ApplicationUser),
            entityId: user.Id,
            oldValues: null,
            newValues: new { user.Email, Roles = roles },
            cancellationToken);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        var emailSent = await TrySendInvitationAsync(user, roles, cancellationToken);
        return new CreateStaffResult(user.Id, emailSent);
    }

    private async Task<bool> TrySendInvitationAsync(ApplicationUser user, IReadOnlyList<string> roles, CancellationToken cancellationToken)
    {
        try
        {
            var token = await _userManager.GeneratePasswordResetTokenAsync(user);
            await _emailService.SendStaffInvitationAsync(
                user.Email!, user.FirstName, user.Id.ToString(), token,
                roles.Select(StaffRoleCatalog.LabelOf).ToList(), cancellationToken);
            return true;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // The account is already created and committed: an SMTP hiccup must not turn that into
            // a 500 that reads as "nothing happened". The caller is told, and can resend.
            _logger.LogWarning(ex, "Staff account {UserId} was created but the invitation email failed.", user.Id);
            return false;
        }
    }
}
