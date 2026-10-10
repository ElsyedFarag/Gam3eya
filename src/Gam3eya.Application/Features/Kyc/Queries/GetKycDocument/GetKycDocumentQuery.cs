using Gam3eya.Application.Common.Exceptions;
using Gam3eya.Application.Common.Interfaces;
using Gam3eya.Contracts.Constants;
using Gam3eya.Application.Features.Group.Common;
using Gam3eya.Domain.Entities;
using MediatR;

namespace Gam3eya.Application.Features.Kyc.Queries.GetKycDocument
{
    public enum KycDocumentSide
    {
        Front,
        Back
    }

    public record KycDocumentResult(byte[] Content, string ContentType);

    /// <summary>
    /// The only path by which a KYC document's bytes ever leave storage -
    /// see IKycDocumentStorageService's doc comment on why these are
    /// never a public URL the way avatars are. Authorization here is the
    /// entire point of routing every read through this query instead of
    /// just handing back a link: only the submitter themselves or a
    /// global admin (see GroupAuthorizationGuard.IsGlobalAdmin) may ever
    /// see a government ID photo.
    /// </summary>
    public record GetKycDocumentQuery(Guid VerificationId, KycDocumentSide Side) : IRequest<KycDocumentResult>;

    public class GetKycDocumentQueryHandler : IRequestHandler<GetKycDocumentQuery, KycDocumentResult>
    {
        private readonly IUnitOfWork _unitOfWork;
        private readonly ICurrentUserService _currentUser;
        private readonly IKycDocumentStorageService _documentStorage;

        public GetKycDocumentQueryHandler(
            IUnitOfWork unitOfWork,
            ICurrentUserService currentUser,
            IKycDocumentStorageService documentStorage)
        {
            _unitOfWork = unitOfWork;
            _currentUser = currentUser;
            _documentStorage = documentStorage;
        }

        public async Task<KycDocumentResult> Handle(
            GetKycDocumentQuery request,
            CancellationToken cancellationToken)
        {
            var callerId = _currentUser.UserId
                ?? throw new UnauthorizedAccessException("Authentication is required.");

            var verification = await _unitOfWork.Repository<KycVerification>()
                .GetByIdAsync(request.VerificationId, cancellationToken)
                ?? throw new NotFoundException("KycVerification", request.VerificationId);

            var isOwner = verification.UserId == callerId;
            var isAdmin = _currentUser.HasPermission(Permissions.KycReview);

            if (!isOwner && !isAdmin)
            {
                // NotFoundException, not ForbiddenException - same IDOR
                // reasoning as GroupAuthorizationGuard: a caller with no
                // legitimate relationship to this submission shouldn't
                // be able to tell "exists but I can't see it" apart from
                // "doesn't exist" by probing IDs.
                throw new NotFoundException("KycVerification", request.VerificationId);
            }

            var documentKey = request.Side == KycDocumentSide.Front
                ? verification.FrontDocumentKey
                : verification.BackDocumentKey;

            var content = await _documentStorage.ReadAsync(documentKey, cancellationToken)
                ?? throw new NotFoundException("KycDocument", documentKey);

            // Every accepted document was validated as one of these
            // three formats at submission time (see
            // SubmitKycVerificationCommand.AllowedContentTypes) and the
            // key's own extension records which one - sniffed back from
            // that rather than stored redundantly as its own column.
            var contentType = Path.GetExtension(documentKey).ToLowerInvariant() switch
            {
                ".png" => "image/png",
                ".webp" => "image/webp",
                _ => "image/jpeg",
            };

            return new KycDocumentResult(content, contentType);
        }
    }
}
