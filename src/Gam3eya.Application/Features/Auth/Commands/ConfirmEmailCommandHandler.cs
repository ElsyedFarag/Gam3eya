using Gam3eya.Application.Common.Exceptions;
using Gam3eya.Domain.Entities;
using MediatR;
using Microsoft.AspNetCore.Identity;

namespace Gam3eya.Application.Features.Auth.Commands;

public record ConfirmEmailCommand(
    string UserId,
    string Token
) : IRequest<ConfirmEmailResult>;

public record ConfirmEmailResult(bool Success);

public class ConfirmEmailCommandHandler
    : IRequestHandler<ConfirmEmailCommand, ConfirmEmailResult>
{
    private readonly UserManager<ApplicationUser> _userManager;

    public ConfirmEmailCommandHandler(UserManager<ApplicationUser> userManager)
    {
        _userManager = userManager;
    }

    public async Task<ConfirmEmailResult> Handle(
        ConfirmEmailCommand request,
        CancellationToken cancellationToken)
    {
        var user = await _userManager.FindByIdAsync(request.UserId);

        if (user is null)
        {
            throw new NotFoundException("User", request.UserId);
        }

        if (user.EmailConfirmed)
        {
            return new ConfirmEmailResult(true);
        }

        var result = await _userManager.ConfirmEmailAsync(user, request.Token);

        if (!result.Succeeded)
        {
            throw new ValidationException(
                "The confirmation link is invalid or has expired.");
        }

        return new ConfirmEmailResult(true);
    }
}
