using Gam3eya.API.Common;
using Gam3eya.Application.Features.Users.Commands.RemoveProfilePicture;
using Gam3eya.Application.Features.Users.Commands.RequestAccountDeletion;
using Gam3eya.Application.Features.Users.Commands.UpdateMyProfile;
using Gam3eya.Application.Features.Users.Commands.UploadProfilePicture;
using Gam3eya.Application.Features.Users.Dtos;
using Gam3eya.Application.Features.Users.Queries.GetMyDataExport;
using Gam3eya.Application.Features.Users.Queries.GetMyProfile;
using Gam3eya.Application.Features.Users.Queries.GetUserTrustScore;
using Gam3eya.Application.Features.Users.Queries.LookupUserByContact;
using Gam3eya.Contracts.Responses;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Gam3eya.API.Controllers
{
    [Route("api/users")]
    [Authorize]
    public class UsersController : ApiControllerBase
    {
        private readonly IMediator _mediator;

        public UsersController(IMediator mediator)
        {
            _mediator = mediator;
        }

        /// <summary>
        /// Returns the calling user's own profile - name, contact details
        /// and their confirmation status, 2FA status, and notification
        /// preferences. This is the "me" endpoint a profile screen loads on
        /// mount; unlike <see cref="Lookup"/> it always resolves to the
        /// caller themselves, never an id supplied by the client.
        /// </summary>
        [HttpGet("me")]
        [ProducesResponseType(typeof(ApiResponse<UserProfileResponse>), StatusCodes.Status200OK)]
        [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status401Unauthorized)]
        public async Task<IActionResult> GetMyProfile(CancellationToken cancellationToken)
        {
            var result = await _mediator.Send(new GetMyProfileQuery(), cancellationToken);

            return Success(result, "تم استرجاع بيانات الملف الشخصي بنجاح.");
        }

        /// <summary>
        /// Updates the calling user's own name and notification
        /// preferences. Email is read-only here and PhoneNumber can only
        /// change through <c>POST /auth/phone/request-otp</c> +
        /// <c>POST /auth/phone/verify-otp</c> - see
        /// <see cref="UpdateMyProfileCommand"/> for why.
        /// </summary>
        [HttpPut("me")]
        [ProducesResponseType(typeof(ApiResponse<UserProfileResponse>), StatusCodes.Status200OK)]
        [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status400BadRequest)]
        [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status401Unauthorized)]
        public async Task<IActionResult> UpdateMyProfile(
            [FromBody] UpdateMyProfileDto request,
            CancellationToken cancellationToken)
        {
            var command = new UpdateMyProfileCommand(
                request.FirstName,
                request.LastName,
                request.ExternalNotificationsEnabled,
                request.SmsFallbackEnabled);

            var result = await _mediator.Send(command, cancellationToken);

            return Success(result, "تم تحديث الملف الشخصي بنجاح.");
        }

        /// <summary>
        /// Uploads (or replaces) the calling user's profile picture.
        /// Accepts <c>multipart/form-data</c> with a single <c>file</c>
        /// field - JPG, PNG or WebP, up to
        /// <see cref="UploadProfilePictureCommand.MaxSizeInBytes"/>. The
        /// controller's only job is turning the posted file into bytes;
        /// every actual check (size, allowed type) lives in
        /// <see cref="UploadProfilePictureCommandValidator"/> so it runs
        /// the same way regardless of caller.
        /// </summary>
        [HttpPost("me/avatar")]
        [RequestSizeLimit(UploadProfilePictureCommand.MaxSizeInBytes)]
        [ProducesResponseType(typeof(ApiResponse<UserProfileResponse>), StatusCodes.Status200OK)]
        [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status400BadRequest)]
        [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status401Unauthorized)]
        public async Task<IActionResult> UploadAvatar(
            IFormFile? file,
            CancellationToken cancellationToken)
        {
            await using var stream = new MemoryStream();

            if (file is not null)
            {
                await file.CopyToAsync(stream, cancellationToken);
            }

            var command = new UploadProfilePictureCommand(
                stream.ToArray(),
                file?.FileName ?? string.Empty,
                file?.ContentType);

            var result = await _mediator.Send(command, cancellationToken);

            return Success(result, "تم تحديث الصورة الشخصية بنجاح.");
        }

        /// <summary>
        /// Removes the calling user's profile picture, if any - the
        /// frontend then falls back to an initials avatar.
        /// </summary>
        [HttpDelete("me/avatar")]
        [ProducesResponseType(typeof(ApiResponse<UserProfileResponse>), StatusCodes.Status200OK)]
        [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status401Unauthorized)]
        public async Task<IActionResult> RemoveAvatar(CancellationToken cancellationToken)
        {
            var result = await _mediator.Send(new RemoveProfilePictureCommand(), cancellationToken);

            return Success(result, "تم حذف الصورة الشخصية بنجاح.");
        }

        /// <summary>
        /// Downloads everything this app holds about the calling user as
        /// one JSON file - see GetMyDataExportQuery. A plain file
        /// download (like GetPaymentReceipt's PDF), not wrapped in
        /// ApiResponse, since the point is a self-contained document the
        /// user keeps, not a UI-facing API payload.
        /// </summary>
        [HttpGet("me/data-export")]
        [ProducesResponseType(typeof(FileResult), StatusCodes.Status200OK)]
        [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status401Unauthorized)]
        public async Task<IActionResult> GetMyDataExport(CancellationToken cancellationToken)
        {
            var export = await _mediator.Send(new GetMyDataExportQuery(), cancellationToken);

            var json = System.Text.Json.JsonSerializer.Serialize(
                export,
                new System.Text.Json.JsonSerializerOptions { WriteIndented = true });

            var bytes = System.Text.Encoding.UTF8.GetBytes(json);
            var fileName = $"gam3eya-my-data-{DateTime.UtcNow:yyyyMMdd}.json";

            return File(bytes, "application/json", fileName);
        }

        /// <summary>
        /// Anonymizes the calling account - see
        /// RequestAccountDeletionCommand's doc comment for what this
        /// does and doesn't delete, and why. Fails with 400 (the
        /// blocking reasons, in Arabic, ready to show the user directly)
        /// if any financial obligation is still unresolved.
        /// </summary>
        [HttpPost("me/deletion-request")]
        [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status200OK)]
        [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status400BadRequest)]
        [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status401Unauthorized)]
        public async Task<IActionResult> RequestAccountDeletion(CancellationToken cancellationToken)
        {
            await _mediator.Send(new RequestAccountDeletionCommand(), cancellationToken);

            return Success( message: "تم حذف بيانات حسابك بنجاح.");
        }

        /// <summary>
        /// Aggregated payment-reliability score across every group the
        /// user has ever been a member of. Visible to the user themselves,
        /// a global admin, or an Owner/Manager of a group this user is a
        /// member of (or has a pending invitation to) - i.e. someone with
        /// a legitimate reason to vet them, such as deciding whether to
        /// accept them into a new group.
        /// </summary>
        [HttpGet("{userId:guid}/trust-score")]
        [ProducesResponseType(typeof(ApiResponse<TrustScoreResponse>), StatusCodes.Status200OK)]
        [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status403Forbidden)]
        [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status404NotFound)]
        public async Task<IActionResult> GetTrustScore(Guid userId, CancellationToken cancellationToken)
        {
            var result = await _mediator.Send(new GetUserTrustScoreQuery(userId), cancellationToken);

            return Success(result, "تم استرجاع تقييم الثقة بنجاح.");
        }

        /// <summary>
        /// Looks a user up by their exact email or phone number - used by
        /// the "invite member" flow so an Owner/Manager can find the
        /// invitee's ID from something they'd actually know about that
        /// person, instead of needing their raw account GUID.
        /// </summary>
        [HttpGet("lookup")]
        [ProducesResponseType(typeof(ApiResponse<UserLookupResponse>), StatusCodes.Status200OK)]
        [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status404NotFound)]
        public async Task<IActionResult> Lookup([FromQuery] string contact, CancellationToken cancellationToken)
        {
            var result = await _mediator.Send(new LookupUserByContactQuery(contact), cancellationToken);

            return Success(result, "تم العثور على المستخدم بنجاح.");
        }
    }
}
