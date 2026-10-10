using Gam3eya.Application.Common.Interfaces;
using Gam3eya.Application.Features.CashPaymentRequests.Common;
using Gam3eya.Application.Features.CashPaymentRequests.Dtos;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Gam3eya.Application.Features.CashPaymentRequests.Queries.GetMyCashPaymentRequests
{
    /// <summary>Every cash payment request the current user has ever submitted, across every group, most recent first.</summary>
    public record GetMyCashPaymentRequestsQuery : IRequest<IReadOnlyList<CashPaymentRequestResponse>>;

    public class GetMyCashPaymentRequestsQueryHandler
        : IRequestHandler<GetMyCashPaymentRequestsQuery, IReadOnlyList<CashPaymentRequestResponse>>
    {
        private readonly IUnitOfWork _unitOfWork;
        private readonly ICurrentUserService _currentUser;

        public GetMyCashPaymentRequestsQueryHandler(IUnitOfWork unitOfWork, ICurrentUserService currentUser)
        {
            _unitOfWork = unitOfWork;
            _currentUser = currentUser;
        }

        public async Task<IReadOnlyList<CashPaymentRequestResponse>> Handle(
            GetMyCashPaymentRequestsQuery request,
            CancellationToken cancellationToken)
        {
            var userId = _currentUser.UserId
                ?? throw new UnauthorizedAccessException("Authentication is required.");

            var items = await _unitOfWork.Repository<Domain.Entities.CashPaymentRequest>()
                .Query().AsNoTracking()
                .Where(r => r.RequestedByUserId == userId)
                .Include(r => r.Group)
                .Include(r => r.GroupMember).ThenInclude(m => m.User)
                .Include(r => r.RequestedByUser)
                .Include(r => r.ConfirmedByUser)
                .Include(r => r.RejectedByUser)
                .OrderByDescending(r => r.CreatedAt)
                .ToListAsync(cancellationToken);

            return items.Select(r => r.ToResponse()).ToList();
        }
    }
}
