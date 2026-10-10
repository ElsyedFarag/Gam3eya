using Gam3eya.Application.Common.Exceptions;
using Gam3eya.Application.Common.Interfaces;
using Gam3eya.Application.Features.Users.Dtos;
using Gam3eya.Domain.Entities;
using MediatR;
using Microsoft.AspNetCore.Identity;

namespace Gam3eya.Application.Features.Users.Commands.RemoveProfilePicture
{
    /// <summary>
    /// Removes the calling user's profile picture, reverting the frontend
    /// to its initials-avatar fallback. Idempotent - calling this with no
    /// picture currently set just returns the profile unchanged rather
    /// than throwing, since "no picture" is already the desired end state.
    /// </summary>
    public record RemoveProfilePictureCommand : IRequest<UserProfileResponse>;

    public class RemoveProfilePictureCommandHandler
        : IRequestHandler<RemoveProfilePictureCommand, UserProfileResponse>
    {
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly ICurrentUserService _currentUser;
        private readonly IAvatarStorageService _avatarStorage;

        public RemoveProfilePictureCommandHandler(
            UserManager<ApplicationUser> userManager,
            ICurrentUserService currentUser,
            IAvatarStorageService avatarStorage)
        {
            _userManager = userManager;
            _currentUser = currentUser;
            _avatarStorage = avatarStorage;
        }

        public async Task<UserProfileResponse> Handle(
            RemoveProfilePictureCommand request,
            CancellationToken cancellationToken)
        {
            var userId = _currentUser.UserId
                ?? throw new UnauthorizedAccessException("Authentication is required.");

            var user = await _userManager.FindByIdAsync(userId.ToString())
                ?? throw new NotFoundException("User", userId);

            if (user.ProfilePictureUrl is not null)
            {
                _avatarStorage.Delete(user.ProfilePictureUrl);
                user.ProfilePictureUrl = null;

                var updateResult = await _userManager.UpdateAsync(user);

                if (!updateResult.Succeeded)
                {
                    var errors = updateResult.Errors
                        .GroupBy(x => x.Code)
                        .ToDictionary(
                            x => x.Key,
                            x => x
                                .Select(e => e.Description)
                                .ToArray());

                    throw new Common.Exceptions.ValidationException(errors);
                }
            }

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
