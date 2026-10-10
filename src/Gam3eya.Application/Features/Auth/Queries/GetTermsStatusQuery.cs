using Gam3eya.Application.Common.Exceptions;
using Gam3eya.Application.Common.Interfaces;
using Gam3eya.Contracts.Constants;
using Gam3eya.Domain.Entities;
using MediatR;
using Microsoft.AspNetCore.Identity;

namespace Gam3eya.Application.Features.Auth.Queries
{
    public record GetTermsStatusQuery : IRequest<TermsStatusResponse>;

    public record TermsStatusResponse(
        bool RequiresAcceptance,
        string CurrentVersion,
        string? AcceptedVersion,
        DateTime? AcceptedAt);

    /// <summary>
    /// Lets an already-logged-in session (token still valid, no fresh
    /// /auth/login call happening) find out it needs to show the Terms
    /// prompt - e.g. right after the app boots from a stored token, or
    /// right after CurrentTermsVersion gets bumped while the person is
    /// mid-session. LoginResult/VerifyLoginTwoFactorCommand's
    /// RequiresTermsAcceptance covers the moment of signing in; this
    /// covers everything after that moment.
    /// </summary>
    public class GetTermsStatusQueryHandler : IRequestHandler<GetTermsStatusQuery, TermsStatusResponse>
    {
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly ICurrentUserService _currentUser;

        public GetTermsStatusQueryHandler(UserManager<ApplicationUser> userManager, ICurrentUserService currentUser)
        {
            _userManager = userManager;
            _currentUser = currentUser;
        }

        public async Task<TermsStatusResponse> Handle(GetTermsStatusQuery request, CancellationToken cancellationToken)
        {
            if (_currentUser.UserId is not { } userId)
            {
                throw new UnauthorizedAccessException("Must be signed in to check Terms status.");
            }

            var user = await _userManager.FindByIdAsync(userId.ToString())
                ?? throw new NotFoundException("User", userId);

            var requiresAcceptance = !string.Equals(
                user.AcceptedTermsVersion,
                LegalDocuments.CurrentTermsVersion,
                StringComparison.Ordinal);

            return new TermsStatusResponse(
                requiresAcceptance,
                LegalDocuments.CurrentTermsVersion,
                user.AcceptedTermsVersion,
                user.AcceptedTermsAt);
        }
    }
}
