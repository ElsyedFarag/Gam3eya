using Gam3eya.API.Common;
using Gam3eya.Application.Features.Kyc.Commands.SubmitKycVerification;
using Gam3eya.Application.Features.Kyc.Dtos;
using Gam3eya.Application.Features.Kyc.Queries.GetKycDocument;
using Gam3eya.Application.Features.Kyc.Queries.GetMyKycStatus;
using Gam3eya.Contracts.Responses;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Gam3eya.API.Controllers
{
    /// <summary>
    /// Identity verification (national ID front/back photos). Admin
    /// review of these same submissions lives in AdminController
    /// instead, alongside the rest of the back-office surface - this
    /// controller is only ever the submitter's own view of their own
    /// KYC status/documents (or, for GetDocument, an admin looking at
    /// someone else's - see that action's own authorization check,
    /// which is why it isn't [Authorize(Roles=...)]-restricted itself).
    /// </summary>
    [Route("api/kyc")]
    [Authorize]
    public class KycController : ApiControllerBase
    {
        private readonly IMediator _mediator;

        public KycController(IMediator mediator)
        {
            _mediator = mediator;
        }

        [HttpGet("me/status")]
        [ProducesResponseType(typeof(ApiResponse<MyKycStatusResponse>), StatusCodes.Status200OK)]
        public async Task<IActionResult> GetMyStatus(CancellationToken cancellationToken)
        {
            var result = await _mediator.Send(new GetMyKycStatusQuery(), cancellationToken);

            return Success(result);
        }

        /// <summary>
        /// Multipart upload with two files ("front" and "back") plus an
        /// optional "fullNameOnId" text field - the controller's only
        /// job is turning both posted files into bytes; every actual
        /// check (size, allowed type, duplicate-pending-submission)
        /// lives in SubmitKycVerificationCommandValidator/Handler.
        /// </summary>
        [HttpPost("me/submit")]
        [RequestSizeLimit(2 * SubmitKycVerificationCommand.MaxSizeInBytes)]
        [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status200OK)]
        [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status400BadRequest)]
        public async Task<IActionResult> Submit(
            IFormFile? front,
            IFormFile? back,
            [FromForm] string? fullNameOnId,
            CancellationToken cancellationToken)
        {
            byte[] ReadAll(IFormFile? file)
            {
                if (file is null) return Array.Empty<byte>();
                using var stream = new MemoryStream();
                file.CopyTo(stream);
                return stream.ToArray();
            }

            var command = new SubmitKycVerificationCommand(
                ReadAll(front),
                front?.ContentType,
                ReadAll(back),
                back?.ContentType,
                fullNameOnId);

            await _mediator.Send(command, cancellationToken);

            return Success(message: "تم إرسال طلب توثيق الهوية للمراجعة.");
        }

        /// <summary>
        /// Streams one of the two ID photos for a submission - see
        /// GetKycDocumentQuery for the owner-or-admin authorization
        /// check that makes this safe to leave under plain [Authorize]
        /// rather than an admin-only role restriction.
        /// </summary>
        [HttpGet("{verificationId:guid}/documents/{side}")]
        [ProducesResponseType(typeof(FileResult), StatusCodes.Status200OK)]
        [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status404NotFound)]
        public async Task<IActionResult> GetDocument(
            Guid verificationId,
            KycDocumentSide side,
            CancellationToken cancellationToken)
        {
            var result = await _mediator.Send(new GetKycDocumentQuery(verificationId, side), cancellationToken);

            return File(result.Content, result.ContentType);
        }
    }
}
