using FluentValidation;
using Gam3eya.Application.Common.Exceptions;
using Gam3eya.Domain.Entities;
using MediatR;
using Microsoft.AspNetCore.Identity;
using ValidationException = FluentValidation.ValidationException;

namespace Gam3eya.Application.Features.Auth.Commands;

/// <summary>
/// Confirms the OTP sent by RegisterCommandHandler (or re-sent by
/// ResendRegistrationPhoneOtpCommand) right from the registration page's
/// inline second step - deliberately unauthenticated, the same way
/// ConfirmEmailCommand identifies its target by <see cref="UserId"/>
/// rather than a signed-in caller, since no session exists yet at this
/// point in the flow (see RegisterCommandHandler's RegisterResult, which
/// no longer carries tokens). Once a session exists, phone
/// verification/changes go through the authenticated
/// RequestPhoneVerificationCommand/VerifyPhoneNumberCommand pair instead
/// (used by the profile page's "change number" action).
/// </summary>
public record VerifyRegistrationPhoneCommand(
    Guid UserId,
    string PhoneNumber,
    string Code
) : IRequest<VerifyPhoneNumberResult>;

public class VerifyRegistrationPhoneCommandValidator
    : AbstractValidator<VerifyRegistrationPhoneCommand>
{
    public VerifyRegistrationPhoneCommandValidator()
    {
        RuleFor(x => x.PhoneNumber)
            .NotEmpty().WithMessage("رقم الهاتف مطلوب.")
            .Matches(@"^\+?[0-9]{7,15}$")
            .WithMessage("Phone number must be a valid number (7-15 digits, optional leading +).");

        RuleFor(x => x.Code)
            .NotEmpty().WithMessage("كود التحقق مطلوب.");
    }
}

public class VerifyRegistrationPhoneCommandHandler
    : IRequestHandler<VerifyRegistrationPhoneCommand, VerifyPhoneNumberResult>
{
    private readonly UserManager<ApplicationUser> _userManager;

    public VerifyRegistrationPhoneCommandHandler(
        UserManager<ApplicationUser> userManager)
    {
        _userManager = userManager;
    }

    public async Task<VerifyPhoneNumberResult> Handle(
        VerifyRegistrationPhoneCommand request,
        CancellationToken cancellationToken)
    {
        var user = await _userManager.FindByIdAsync(request.UserId.ToString())
            ?? throw new NotFoundException("User", request.UserId);

        var phoneNumber = request.PhoneNumber.Trim();

        if (user.PhoneNumberConfirmed
            && string.Equals(user.PhoneNumber, phoneNumber, StringComparison.Ordinal))
        {
            return new VerifyPhoneNumberResult(true);
        }

        var result = await _userManager.ChangePhoneNumberAsync(
            user,
            phoneNumber,
            request.Code);

        if (!result.Succeeded)
        {
            throw new ValidationException(
                "كود التحقق غير صحيح أو منتهي الصلاحية.");
        }

        return new VerifyPhoneNumberResult(true);
    }
}
