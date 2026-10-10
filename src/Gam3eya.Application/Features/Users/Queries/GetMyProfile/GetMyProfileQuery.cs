using Gam3eya.Application.Common.Exceptions;
using Gam3eya.Application.Common.Interfaces;
using Gam3eya.Application.Features.Users.Dtos;
using Gam3eya.Domain.Entities;
using MediatR;
using Microsoft.AspNetCore.Identity;

namespace Gam3eya.Application.Features.Users.Queries.GetMyProfile
{
    /// <summary>
    /// Fetches the calling user's own profile - the "who am I" screen a
    /// frontend profile page loads on mount. Takes no parameters since the
    /// target is always resolved from <see cref="ICurrentUserService"/>,
    /// never a route/body-supplied id, so there's no way to accidentally
    /// (or deliberately) fetch someone else's account through this query.
    /// </summary>
    public record GetMyProfileQuery : IRequest<UserProfileResponse>;

    public class GetMyProfileQueryHandler
        : IRequestHandler<GetMyProfileQuery, UserProfileResponse>
    {
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly ICurrentUserService _currentUser;

        public GetMyProfileQueryHandler(
            UserManager<ApplicationUser> userManager,
            ICurrentUserService currentUser)
        {
            _userManager = userManager;
            _currentUser = currentUser;
        }

        public async Task<UserProfileResponse> Handle(
            GetMyProfileQuery request,
            CancellationToken cancellationToken)
        {
            var userId = _currentUser.UserId
                ?? throw new UnauthorizedAccessException("Authentication is required.");

            var user = await _userManager.FindByIdAsync(userId.ToString())
                ?? throw new NotFoundException("User", userId);

            return new UserProfileResponse(
                user.Id,
                user.FirstName,
                user.LastName,
                user.Email!,
                user.EmailConfirmed,
                user.PhoneNumber,
                user.PhoneNumberConfirmed,
                user.TwoFactorEnabled,
                user.ExternalNotificationsEnabled,
                user.SmsFallbackEnabled,
                user.CreatedAt,
                user.ProfilePictureUrl);
        }
    }
}
