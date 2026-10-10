using Gam3eya.Application.Common.Interfaces;
using Gam3eya.Application.Features.Guarantors.Common;
using Gam3eya.Application.Features.Guarantors.Dtos;
using Gam3eya.Domain.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Gam3eya.Application.Features.Guarantors.Queries.GetMyGuarantorRequests
{
    /// <summary>Pending requests asking the current user to become a guarantor - what they need to respond to.</summary>
    public record GetMyGuarantorRequestsQuery : IRequest<IReadOnlyList<GuarantorResponse>>;

    public class GetMyGuarantorRequestsQueryHandler
        : IRequestHandler<GetMyGuarantorRequestsQuery, IReadOnlyList<GuarantorResponse>>
    {
        private readonly IUnitOfWork _unitOfWork;
        private readonly ICurrentUserService _currentUser;

        public GetMyGuarantorRequestsQueryHandler(IUnitOfWork unitOfWork, ICurrentUserService currentUser)
        {
            _unitOfWork = unitOfWork;
            _currentUser = currentUser;
        }

        public async Task<IReadOnlyList<GuarantorResponse>> Handle(
            GetMyGuarantorRequestsQuery request,
            CancellationToken cancellationToken)
        {
            var userId = _currentUser.UserId
                ?? throw new UnauthorizedAccessException("Authentication is required.");

            var requests = await _unitOfWork.Repository<Domain.Entities.Guarantor>()
                .Query().AsNoTracking()
                .Where(g => g.GuarantorUserId == userId && g.Status == GuarantorStatus.PendingConsent)
                .Include(g => g.Group)
                .Include(g => g.GroupMember).ThenInclude(m => m.User)
                .Include(g => g.GuarantorUser)
                .Include(g => g.RequestedByUser)
                .OrderByDescending(g => g.CreatedAt)
                .ToListAsync(cancellationToken);

            return requests.Select(g => g.ToResponse()).ToList();
        }
    }
}
