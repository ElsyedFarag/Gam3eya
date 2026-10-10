using FluentValidation;
using Gam3eya.Application.Common.Exceptions;
using Gam3eya.Application.Common.Interfaces;
using Gam3eya.Domain.Common;
using Gam3eya.Domain.Entities;
using Gam3eya.Domain.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Gam3eya.Application.Features.Kyc.Commands.SubmitKycVerification
{
    /// <summary>
    /// Submits (or re-submits, after a Rejected outcome) national ID
    /// front/back photos for review. The controller reads both
    /// multipart files into byte arrays before dispatching this -
    /// same "IFormFile has no place in the Application layer" reasoning
    /// as UploadProfilePictureCommand, which this closely mirrors.
    /// </summary>
    public record SubmitKycVerificationCommand(
        byte[] FrontContent,
        string? FrontContentType,
        byte[] BackContent,
        string? BackContentType,
        string? FullNameOnId
    ) : IRequest
    {
        /// <summary>Same allow-list reasoning as UploadProfilePictureCommand - no SVG/GIF, nothing that can carry embedded script.</summary>
        public static readonly IReadOnlyDictionary<string, string> AllowedContentTypes =
            new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                ["image/jpeg"] = ".jpg",
                ["image/png"] = ".png",
                ["image/webp"] = ".webp",
            };

        /// <summary>Higher than a profile picture's 2 MiB cap - an ID's printed text needs to stay legible, which needs more resolution than an avatar does.</summary>
        public const int MaxSizeInBytes = 5 * 1024 * 1024;
    }

    public class SubmitKycVerificationCommandValidator : AbstractValidator<SubmitKycVerificationCommand>
    {
        public SubmitKycVerificationCommandValidator()
        {
            RuleFor(x => x.FrontContent)
                .Must(c => c is { Length: > 0 })
                .WithMessage("يرجى رفع صورة الوجه الأمامي للبطاقة.");

            RuleFor(x => x.FrontContent)
                .Must(c => c.Length <= SubmitKycVerificationCommand.MaxSizeInBytes)
                .When(x => x.FrontContent is { Length: > 0 })
                .WithMessage("حجم صورة الوجه الأمامي يجب ألا يتجاوز 5 ميجابايت.");

            RuleFor(x => x.FrontContentType)
                .Must(ct => ct is not null && SubmitKycVerificationCommand.AllowedContentTypes.ContainsKey(ct))
                .WithMessage("صيغة صورة الوجه الأمامي غير مدعومة. الصيغ المسموحة: JPG وPNG وWEBP.");

            RuleFor(x => x.FrontContent)
                .Must((command, content) => ImageFileSignature.MatchesDeclaredType(content, command.FrontContentType))
                .When(x => x.FrontContent is { Length: > 0 } && SubmitKycVerificationCommand.AllowedContentTypes.ContainsKey(x.FrontContentType ?? string.Empty))
                .WithMessage("صورة الوجه الأمامي تالفة أو ليست صورة فعلية بالصيغة المحددة.");

            RuleFor(x => x.BackContent)
                .Must(c => c is { Length: > 0 })
                .WithMessage("يرجى رفع صورة الوجه الخلفي للبطاقة.");

            RuleFor(x => x.BackContent)
                .Must(c => c.Length <= SubmitKycVerificationCommand.MaxSizeInBytes)
                .When(x => x.BackContent is { Length: > 0 })
                .WithMessage("حجم صورة الوجه الخلفي يجب ألا يتجاوز 5 ميجابايت.");

            RuleFor(x => x.BackContentType)
                .Must(ct => ct is not null && SubmitKycVerificationCommand.AllowedContentTypes.ContainsKey(ct))
                .WithMessage("صيغة صورة الوجه الخلفي غير مدعومة. الصيغ المسموحة: JPG وPNG وWEBP.");

            RuleFor(x => x.BackContent)
                .Must((command, content) => ImageFileSignature.MatchesDeclaredType(content, command.BackContentType))
                .When(x => x.BackContent is { Length: > 0 } && SubmitKycVerificationCommand.AllowedContentTypes.ContainsKey(x.BackContentType ?? string.Empty))
                .WithMessage("صورة الوجه الخلفي تالفة أو ليست صورة فعلية بالصيغة المحددة.");

            RuleFor(x => x.FullNameOnId)
                .MaximumLength(200);
        }
    }

    public class SubmitKycVerificationCommandHandler : IRequestHandler<SubmitKycVerificationCommand>
    {
        private readonly IUnitOfWork _unitOfWork;
        private readonly ICurrentUserService _currentUser;
        private readonly IKycDocumentStorageService _documentStorage;

        public SubmitKycVerificationCommandHandler(
            IUnitOfWork unitOfWork,
            ICurrentUserService currentUser,
            IKycDocumentStorageService documentStorage)
        {
            _unitOfWork = unitOfWork;
            _currentUser = currentUser;
            _documentStorage = documentStorage;
        }

        public async Task Handle(SubmitKycVerificationCommand request, CancellationToken cancellationToken)
        {
            var userId = _currentUser.UserId
                ?? throw new UnauthorizedAccessException("Authentication is required.");

            var hasPendingSubmission = await _unitOfWork.Repository<KycVerification>()
                .Query()
                .AnyAsync(k => k.UserId == userId && k.Status == KycStatus.Pending, cancellationToken);

            if (hasPendingSubmission)
            {
                throw new Application.Common.Exceptions.ValidationException(
                    new Dictionary<string, string[]>
                    {
                        ["submission"] = new[] { "عندك طلب توثيق هوية لسه قيد المراجعة." },
                    });
            }

            var user = await _unitOfWork.Repository<ApplicationUser>()
                .GetByIdAsync(userId, cancellationToken)
                ?? throw new NotFoundException("User", userId);

            if (user.KycStatus == KycStatus.Approved)
            {
                throw new Application.Common.Exceptions.ValidationException(
                    new Dictionary<string, string[]>
                    {
                        ["submission"] = new[] { "تم توثيق هويتك بالفعل." },
                    });
            }

            var frontExtension = SubmitKycVerificationCommand.AllowedContentTypes[request.FrontContentType!];
            var backExtension = SubmitKycVerificationCommand.AllowedContentTypes[request.BackContentType!];

            var frontKey = await _documentStorage.SaveAsync(userId, request.FrontContent, frontExtension, cancellationToken);
            var backKey = await _documentStorage.SaveAsync(userId, request.BackContent, backExtension, cancellationToken);

            var verification = new KycVerification
            {
                UserId = userId,
                Status = KycStatus.Pending,
                FrontDocumentKey = frontKey,
                BackDocumentKey = backKey,
                FullNameOnId = request.FullNameOnId,
                SubmittedAt = DateTime.UtcNow,
            };

            await _unitOfWork.Repository<KycVerification>().AddAsync(verification, cancellationToken);

            user.KycStatus = KycStatus.Pending;
            _unitOfWork.Repository<ApplicationUser>().Update(user);

            await _unitOfWork.SaveChangesAsync(cancellationToken);
        }
    }
}
