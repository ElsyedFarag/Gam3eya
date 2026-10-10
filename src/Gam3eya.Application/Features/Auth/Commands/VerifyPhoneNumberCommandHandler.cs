using FluentValidation;
using Gam3eya.Application.Common.Exceptions;
using Gam3eya.Application.Common.Interfaces;
using Gam3eya.Domain.Entities;
using MediatR;
using Microsoft.AspNetCore.Identity;

namespace Gam3eya.Application.Features.Auth.Commands;

public record VerifyPhoneNumberCommand(string PhoneNumber, string Code) : IRequest<VerifyPhoneNumberResult>;

public record VerifyPhoneNumberResult(bool Success);

public class VerifyPhoneNumberCommandValidator : AbstractValidator<VerifyPhoneNumberCommand>
{
    public VerifyPhoneNumberCommandValidator()
    {
        RuleFor(x => x.PhoneNumber)
            .NotEmpty().WithMessage("رقم الهاتف مطلوب.")
            .Matches(@"^\+?[0-9]{7,15}$")
            .WithMessage("Phone number must be a valid number (7-15 digits, optional leading +).");

        RuleFor(x => x.Code)
            .NotEmpty().WithMessage("كود التحقق مطلوب.");
    }
}

/// <summary>
/// Confirms the OTP sent by <see cref="RequestPhoneVerificationCommandHandler"/>.
/// <see cref="VerifyPhoneNumberCommand.PhoneNumber"/> must exactly match
/// what the code was generated for (Identity's phone token is bound to the
/// target number, not just the user, precisely so a code requested for a
/// new number can't be replayed to confirm a different one).
/// <see cref="UserManager{TUser}.ChangePhoneNumberAsync"/> does the actual
/// verification and, only on success, atomically sets both PhoneNumber and
/// PhoneNumberConfirmed - there is no separate "confirm without changing"
/// Identity API, but that's fine here since the request step always
/// targets a specific number anyway (the user's own unchanged number, most
/// of the time).
/// </summary>
public class VerifyPhoneNumberCommandHandler : IRequestHandler<VerifyPhoneNumberCommand, VerifyPhoneNumberResult>
{
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly ICurrentUserService _currentUser;

    public VerifyPhoneNumberCommandHandler(
        UserManager<ApplicationUser> userManager,
        ICurrentUserService currentUser)
    {
        _userManager = userManager;
        _currentUser = currentUser;
    }

    public async Task<VerifyPhoneNumberResult> Handle(
        VerifyPhoneNumberCommand request,
        CancellationToken cancellationToken)
    {
        var userId = _currentUser.UserId
            ?? throw new UnauthorizedAccessException("Authentication is required.");

        var user = await _userManager.FindByIdAsync(userId.ToString())
            ?? throw new NotFoundException("User", userId);

        var phoneNumber = request.PhoneNumber.Trim();

        if (user.PhoneNumberConfirmed && string.Equals(user.PhoneNumber, phoneNumber, StringComparison.Ordinal))
        {
            return new VerifyPhoneNumberResult(true);
        }

        var result = await _userManager.ChangePhoneNumberAsync(user, phoneNumber, request.Code);

        if (!result.Succeeded)
        {
            throw new System.ComponentModel.DataAnnotations.ValidationException("كود التحقق غير صحيح أو منتهي الصلاحية.");
        }

        return new VerifyPhoneNumberResult(true);
    }
}
