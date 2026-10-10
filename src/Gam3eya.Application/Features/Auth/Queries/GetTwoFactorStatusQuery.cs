using Gam3eya.Application.Common.Exceptions;
using Gam3eya.Application.Common.Interfaces;
using Gam3eya.Domain.Entities;
using MediatR;
using Microsoft.AspNetCore.Identity;

namespace Gam3eya.Application.Features.Auth.Queries;

public record GetTwoFactorStatusQuery : IRequest<TwoFactorStatusDetailsResult>;

public record TwoFactorStatusDetailsResult(
    bool TwoFactorEnabled,
    bool PhoneNumberConfirmed,
    bool AuthenticatorEnabled = false,
    int RecoveryCodesLeft = 0);

public class GetTwoFactorStatusQueryHandler
    : IRequestHandler<GetTwoFactorStatusQuery, TwoFactorStatusDetailsResult>
{
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly ICurrentUserService _currentUser;

    public GetTwoFactorStatusQueryHandler(
        UserManager<ApplicationUser> userManager,
        ICurrentUserService currentUser)
    {
        _userManager = userManager;
        _currentUser = currentUser;
    }

    public async Task<TwoFactorStatusDetailsResult> Handle(
        GetTwoFactorStatusQuery request,
        CancellationToken cancellationToken)
    {
        var userId = _currentUser.UserId
            ?? throw new UnauthorizedAccessException("Authentication is required.");

        var user = await _userManager.FindByIdAsync(userId.ToString())
            ?? throw new NotFoundException("User", userId);

        var recoveryCodesLeft = user.AuthenticatorEnabled
            ? await _userManager.CountRecoveryCodesAsync(user)
            : 0;

        return new TwoFactorStatusDetailsResult(
            user.TwoFactorEnabled,
            user.PhoneNumberConfirmed,
            user.AuthenticatorEnabled,
            recoveryCodesLeft);
    }
}
