using FluentValidation;
using Gam3eya.Application.Common.Exceptions;
using Gam3eya.Application.Common.Interfaces;
using Gam3eya.Application.Features.Users.Dtos;
using Gam3eya.Domain.Entities;
using MediatR;
using Microsoft.AspNetCore.Identity;

namespace Gam3eya.Application.Features.Users.Commands.UpdateMyProfile
{
    /// <summary>
    /// Edits the calling user's own profile. Deliberately limited to fields
    /// that don't need their own verification step - Email is read-only
    /// here (changing it would need a re-confirmation flow of its own, like
    /// registration), and PhoneNumber can only change through the existing
    /// phone/request-otp + phone/verify-otp flow, since a phone number isn't
    /// trusted (e.g. for 2FA) until it's actually been proven reachable.
    /// </summary>
    public record UpdateMyProfileCommand(
        string FirstName,
        string LastName,
        bool ExternalNotificationsEnabled,
        bool SmsFallbackEnabled
    ) : IRequest<UserProfileResponse>;

    public class UpdateMyProfileCommandValidator : AbstractValidator<UpdateMyProfileCommand>
    {
        public UpdateMyProfileCommandValidator()
        {
            // Same shape as RegisterCommandValidator, kept consistent since
            // both ultimately populate the same FirstName/LastName columns.
            RuleFor(x => x.FirstName)
                .NotEmpty().WithMessage("الاسم الأول مطلوب.")
                .MaximumLength(50).WithMessage("الاسم الأول يجب ألا يتجاوز 50 حرفًا.");

            RuleFor(x => x.LastName)
                .NotEmpty().WithMessage("اسم العائلة مطلوب.")
                .MaximumLength(50).WithMessage("اسم العائلة يجب ألا يتجاوز 50 حرفًا.");
        }
    }

    public class UpdateMyProfileCommandHandler
        : IRequestHandler<UpdateMyProfileCommand, UserProfileResponse>
    {
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly ICurrentUserService _currentUser;

        public UpdateMyProfileCommandHandler(
            UserManager<ApplicationUser> userManager,
            ICurrentUserService currentUser)
        {
            _userManager = userManager;
            _currentUser = currentUser;
        }

        public async Task<UserProfileResponse> Handle(
            UpdateMyProfileCommand request,
            CancellationToken cancellationToken)
        {
            var userId = _currentUser.UserId
                ?? throw new UnauthorizedAccessException("Authentication is required.");

            var user = await _userManager.FindByIdAsync(userId.ToString())
                ?? throw new NotFoundException("User", userId);

            user.FirstName = request.FirstName.Trim();
            user.LastName = request.LastName.Trim();
            user.ExternalNotificationsEnabled = request.ExternalNotificationsEnabled;

            // SMS fallback only makes sense once external (WhatsApp/SMS)
            // notifications are on in the first place - silently drop it
            // rather than rejecting the request, since a client toggling
            // both switches in the same save is a normal, valid case.
            user.SmsFallbackEnabled = request.ExternalNotificationsEnabled
                && request.SmsFallbackEnabled;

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
