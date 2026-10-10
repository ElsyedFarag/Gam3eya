using Gam3eya.Application.Common.Interfaces;
using Gam3eya.Application.Features.Subscriptions.Common;
using Gam3eya.Application.Features.Subscriptions.Dtos;
using Gam3eya.Domain.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Gam3eya.Application.Features.Subscriptions.Queries.GetMySubscription
{
    public record GetMySubscriptionQuery : IRequest<SubscriptionResponse>;

    public class GetMySubscriptionQueryHandler : IRequestHandler<GetMySubscriptionQuery, SubscriptionResponse>
    {
        private static readonly Status[] TerminalGroupStatuses = [Status.Completed, Status.Cancelled];

        private readonly IUnitOfWork _unitOfWork;
        private readonly ICurrentUserService _currentUser;

        public GetMySubscriptionQueryHandler(IUnitOfWork unitOfWork, ICurrentUserService currentUser)
        {
            _unitOfWork = unitOfWork;
            _currentUser = currentUser;
        }

        public async Task<SubscriptionResponse> Handle(GetMySubscriptionQuery request, CancellationToken cancellationToken)
        {
            var userId = _currentUser.UserId
                ?? throw new UnauthorizedAccessException("Authentication is required.");

            var subscription = await SubscriptionLimitGuard.GetOrCreateAsync(_unitOfWork, userId, cancellationToken);

            var activeGroupsCount = await _unitOfWork.Repository<Domain.Entities.GroupMember>()
                .Query().AsNoTracking()
                .Where(m => m.UserId == userId
                            && m.Role == GroupMemberRole.Owner
                            && m.Status != GroupMemberStatus.Withdrawn
                            && !TerminalGroupStatuses.Contains(m.Group.Status))
                .Select(m => m.GroupId)
                .Distinct()
                .CountAsync(cancellationToken);

            return subscription.ToResponse(activeGroupsCount);
        }
    }
}
