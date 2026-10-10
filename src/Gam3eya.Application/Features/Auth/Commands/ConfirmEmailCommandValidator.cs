using FluentValidation;

namespace Gam3eya.Application.Features.Auth.Commands;

public class ConfirmEmailCommandValidator : AbstractValidator<ConfirmEmailCommand>
{
    public ConfirmEmailCommandValidator()
    {
        RuleFor(x => x.UserId)
            .NotEmpty().WithMessage("User id is required.")
            .Must(id => Guid.TryParse(id, out _))
            .WithMessage("User id must be a valid GUID.");

        RuleFor(x => x.Token)
            .NotEmpty().WithMessage("Confirmation token is required.");
    }
}
