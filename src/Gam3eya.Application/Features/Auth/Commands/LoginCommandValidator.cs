using FluentValidation;

namespace Gam3eya.Application.Features.Auth.Commands;

public class LoginCommandValidator : AbstractValidator<LoginCommand>
{
    public LoginCommandValidator()
    {
        // Accepts either a real email address or a phone number - see
        // LoginCommandHandler.ResolveUserAsync, which decides which one
        // this is and looks the account up accordingly. Same "digits,
        // optional leading +" shape RegisterCommandValidator already
        // accepts for PhoneNumber, kept loose here on purpose: this only
        // needs to reject obvious garbage, not fully validate a phone
        // number - ResolveUserAsync's own EgyptianMobileNumber.Normalize
        // call is what actually decides whether it's a number this app
        // can look up.
        RuleFor(x => x.Email)
            .NotEmpty().WithMessage("البريد الإلكتروني أو رقم الموبايل مطلوب.")
            .Must(value => IsValidEmail(value) || IsPhoneNumberShaped(value))
            .WithMessage("أدخل بريد إلكتروني صحيح أو رقم موبايل صحيح.");

        RuleFor(x => x.Password)
            .NotEmpty().WithMessage("Password is required.");
    }

    private static bool IsPhoneNumberShaped(string value) =>
        System.Text.RegularExpressions.Regex.IsMatch(value.Trim(), @"^\+?[0-9]{7,15}$");

    private static bool IsValidEmail(string value)
    {
        try
        {
            _ = new System.Net.Mail.MailAddress(value);
            return true;
        }
        catch (FormatException)
        {
            return false;
        }
    }
}
