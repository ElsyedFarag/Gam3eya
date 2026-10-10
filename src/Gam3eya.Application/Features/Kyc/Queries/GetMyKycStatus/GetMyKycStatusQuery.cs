using Gam3eya.Application.Common.Interfaces;
using Gam3eya.Application.Features.Kyc.Dtos;
using Gam3eya.Domain.Entities;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Gam3eya.Application.Features.Kyc.Queries.GetMyKycStatus
{
    public record GetMyKycStatusQuery : IRequest<MyKycStatusResponse>;

    public class GetMyKycStatusQueryHandler : IRequestHandler<GetMyKycStatusQuery, MyKycStatusResponse>
    {
        private readonly IUnitOfWork _unitOfWork;
        private readonly ICurrentUserService _currentUser;

        public GetMyKycStatusQueryHandler(IUnitOfWork unitOfWork, ICurrentUserService currentUser)
        {
            _unitOfWork = unitOfWork;
            _currentUser = currentUser;
        }

        public async Task<MyKycStatusResponse> Handle(
            GetMyKycStatusQuery request,
            CancellationToken cancellationToken)
        {
            var userId = _currentUser.UserId
                ?? throw new UnauthorizedAccessException("Authentication is required.");

            // Latest submission only - a user who was Rejected and then
            // re-submitted should see their new Pending attempt, not the
            // old rejection reason sitting underneath it.
            var latest = await _unitOfWork.Repository<KycVerification>()
                .Query().AsNoTracking()
                .Where(k => k.UserId == userId)
                .OrderByDescending(k => k.SubmittedAt)
                .Select(k => new MyKycStatusResponse(
                    k.Id,
                    k.Status.ToString(),
                    k.SubmittedAt,
                    k.ReviewedAt,
                    k.RejectionReason))
                .FirstOrDefaultAsync(cancellationToken);

            return latest ?? new MyKycStatusResponse(null, "NotSubmitted", null, null, null);
        }
    }
}
