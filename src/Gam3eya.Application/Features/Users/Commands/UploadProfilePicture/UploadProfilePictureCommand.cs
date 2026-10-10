using FluentValidation;
using Gam3eya.Application.Common.Exceptions;
using Gam3eya.Application.Common.Interfaces;
using Gam3eya.Application.Features.Users.Dtos;
using Gam3eya.Domain.Common;
using Gam3eya.Domain.Entities;
using MediatR;
using Microsoft.AspNetCore.Identity;

namespace Gam3eya.Application.Features.Users.Commands.UploadProfilePicture
{
    /// <summary>
    /// Uploads (or replaces) the calling user's own profile picture. The
    /// controller reads the multipart <c>IFormFile</c> into a byte array
    /// before dispatching this command - <c>IFormFile</c> itself is an
    /// ASP.NET Core type and has no place in the Application layer.
    /// </summary>
    public record UploadProfilePictureCommand(
        byte[] Content,
        string FileName,
        string? ContentType
    ) : IRequest<UserProfileResponse>
    {
        /// <summary>
        /// Content-types this endpoint accepts, mapped to the extension the
        /// file is stored under. Deliberately narrow (no SVG/GIF/etc.) -
        /// SVG in particular can carry embedded script, and none of these
        /// are things a profile picture legitimately needs to be.
        /// </summary>
        public static readonly IReadOnlyDictionary<string, string> AllowedContentTypes =
            new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                ["image/jpeg"] = ".jpg",
                ["image/png"] = ".png",
                ["image/webp"] = ".webp",
            };

        /// <summary>Hard cap on upload size - 2 MiB is generous for a profile picture.</summary>
        public const int MaxSizeInBytes = 2 * 1024 * 1024;
    }

    public class UploadProfilePictureCommandValidator : AbstractValidator<UploadProfilePictureCommand>
    {
        public UploadProfilePictureCommandValidator()
        {
            RuleFor(x => x.Content)
                .Must(c => c is { Length: > 0 })
                .WithMessage("يرجى اختيار صورة لرفعها.");

            RuleFor(x => x.Content)
                .Must(c => c.Length <= UploadProfilePictureCommand.MaxSizeInBytes)
                .When(x => x.Content is { Length: > 0 })
                .WithMessage("حجم الصورة يجب ألا يتجاوز 2 ميجابايت.");

            RuleFor(x => x.ContentType)
                .Must(ct => ct is not null && UploadProfilePictureCommand.AllowedContentTypes.ContainsKey(ct))
                .WithMessage("صيغة الصورة غير مدعومة. الصيغ المسموحة: JPG وPNG وWEBP.");

            // Only meaningful once the content-type rule above already
            // passed - an unrecognized content type would always fail
            // ImageFileSignature too, which would otherwise report the
            // more confusing "file is corrupted" message for what's really
            // just an unsupported format.
            RuleFor(x => x.Content)
                .Must((command, content) => ImageFileSignature.MatchesDeclaredType(content, command.ContentType))
                .When(x => x.Content is { Length: > 0 } && UploadProfilePictureCommand.AllowedContentTypes.ContainsKey(x.ContentType ?? string.Empty))
                .WithMessage("الملف المرفوع تالف أو ليس صورة فعلية بالصيغة المحددة.");
        }
    }

    public class UploadProfilePictureCommandHandler
        : IRequestHandler<UploadProfilePictureCommand, UserProfileResponse>
    {
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly ICurrentUserService _currentUser;
        private readonly IAvatarStorageService _avatarStorage;

        public UploadProfilePictureCommandHandler(
            UserManager<ApplicationUser> userManager,
            ICurrentUserService currentUser,
            IAvatarStorageService avatarStorage)
        {
            _userManager = userManager;
            _currentUser = currentUser;
            _avatarStorage = avatarStorage;
        }

        public async Task<UserProfileResponse> Handle(
            UploadProfilePictureCommand request,
            CancellationToken cancellationToken)
        {
            var userId = _currentUser.UserId
                ?? throw new UnauthorizedAccessException("Authentication is required.");

            var user = await _userManager.FindByIdAsync(userId.ToString())
                ?? throw new NotFoundException("User", userId);

            // ContentType/its presence in AllowedContentTypes is already
            // guaranteed by the validator above, which runs before this
            // handler via ValidationBehaviour.
            var extension = UploadProfilePictureCommand.AllowedContentTypes[request.ContentType!];

            var url = await _avatarStorage.SaveAsync(user.Id, request.Content, extension, cancellationToken);

            user.ProfilePictureUrl = url;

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
