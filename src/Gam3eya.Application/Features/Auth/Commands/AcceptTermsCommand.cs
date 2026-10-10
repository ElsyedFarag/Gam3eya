using Gam3eya.Application.Common.Exceptions;
using Gam3eya.Application.Common.Interfaces;
using Gam3eya.Application.Features.Auth.Common;
using Gam3eya.Contracts.Constants;
using Gam3eya.Domain.Entities;
using MediatR;
using Microsoft.AspNetCore.Identity;

namespace Gam3eya.Application.Features.Auth.Commands
{
    public record AcceptTermsCommand : IRequest<AcceptTermsResult>;

    public record AcceptTermsResult(string AcceptedVersion, DateTime AcceptedAt);

    /// <summary>
    /// For an already-authenticated caller catching up on Terms they
    /// haven't accepted yet (see LoginResult.RequiresTermsAcceptance) -
    /// new registrations set AcceptedTermsAt/AcceptedTermsVersion
    /// directly in RegisterCommandHandler instead, since accepting is
    /// mandatory there rather than something to prompt for after the
    /// fact.
    /// </summary>
    public class AcceptTermsCommandHandler : IRequestHandler<AcceptTermsCommand, AcceptTermsResult>
    {
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly ICurrentUserService _currentUser;
        private readonly IUnitOfWork _unitOfWork;

        public AcceptTermsCommandHandler(
            UserManager<ApplicationUser> userManager,
            ICurrentUserService currentUser,
            IUnitOfWork unitOfWork)
        {
            _userManager = userManager;
            _currentUser = currentUser;
            _unitOfWork = unitOfWork;
        }

        public async Task<AcceptTermsResult> Handle(AcceptTermsCommand request, CancellationToken cancellationToken)
        {
            if (_currentUser.UserId is not { } userId)
            {
                throw new UnauthorizedAccessException("Must be signed in to accept the Terms of Service.");
            }

            var user = await _userManager.FindByIdAsync(userId.ToString())
                ?? throw new NotFoundException("User", userId);

            var acceptedAt = DateTime.UtcNow;
            user.AcceptedTermsAt = acceptedAt;
            user.AcceptedTermsVersion = LegalDocuments.CurrentTermsVersion;

            await _userManager.UpdateAsync(user);

            await AuthAuditLogger.LogAsync(
                _unitOfWork,
                _currentUser,
                action: "TermsAccepted",
                userId: userId,
                newValues: new { Version = LegalDocuments.CurrentTermsVersion, AcceptedAt = acceptedAt },
                cancellationToken);

            await _unitOfWork.SaveChangesAsync(cancellationToken);

            return new AcceptTermsResult(LegalDocuments.CurrentTermsVersion, acceptedAt);
        }
    }
}
