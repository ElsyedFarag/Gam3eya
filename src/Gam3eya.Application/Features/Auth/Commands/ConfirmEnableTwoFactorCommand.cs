using FluentValidation;
using Gam3eya.Application.Common.Exceptions;
using Gam3eya.Application.Common.Interfaces;
using Gam3eya.Domain.Entities;
using MediatR;
using Microsoft.AspNetCore.Identity;

namespace Gam3eya.Application.Features.Auth.Commands;

public record ConfirmEnableTwoFactorCommand(string Code) : IRequest<TwoFactorStatusResult>;

public record TwoFactorStatusResult(bool TwoFactorEnabled);

public class ConfirmEnableTwoFactorCommandValidator : AbstractValidator<ConfirmEnableTwoFactorCommand>
{
    public ConfirmEnableTwoFactorCommandValidator()
    {
        RuleFor(x => x.Code).NotEmpty().WithMessage("كود التحقق مطلوب.");
    }
}

public class ConfirmEnableTwoFactorCommandHandler
    : IRequestHandler<ConfirmEnableTwoFactorCommand, TwoFactorStatusResult>
{
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly ICurrentUserService _currentUser;

    public ConfirmEnableTwoFactorCommandHandler(
        UserManager<ApplicationUser> userManager,
        ICurrentUserService currentUser)
    {
        _userManager = userManager;
        _currentUser = currentUser;
    }

    public async Task<TwoFactorStatusResult> Handle(
        ConfirmEnableTwoFactorCommand request,
        CancellationToken cancellationToken)
    {
        var userId = _currentUser.UserId
            ?? throw new UnauthorizedAccessException("Authentication is required.");

        var user = await _userManager.FindByIdAsync(userId.ToString())
            ?? throw new NotFoundException("User", userId);

        if (user.TwoFactorEnabled)
        {
            return new TwoFactorStatusResult(true);
        }

        var isValidCode = await _userManager.VerifyTwoFactorTokenAsync(
            user,
            TokenOptions.DefaultPhoneProvider,
            request.Code);

        if (!isValidCode)
        {
            throw new UnauthorizedAccessException("كود التحقق غير صحيح أو منتهي الصلاحية.");
        }

        user.TwoFactorEnabled = true;
        await _userManager.UpdateAsync(user);

        return new TwoFactorStatusResult(true);
    }
}
