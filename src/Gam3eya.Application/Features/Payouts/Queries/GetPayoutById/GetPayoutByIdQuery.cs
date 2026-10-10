using Gam3eya.Application.Common.Interfaces;
using Gam3eya.Application.Features.Group.Common;
using Gam3eya.Application.Features.Payouts.Common;
using Gam3eya.Application.Features.Payouts.Dtos;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Gam3eya.Application.Features.Payouts.Queries.GetPayoutById
{
    public record GetPayoutByIdQuery(Guid PayoutId) : IRequest<PayoutResponse>;

    public class GetPayoutByIdQueryHandler : IRequestHandler<GetPayoutByIdQuery, PayoutResponse>
    {
        private readonly IUnitOfWork _unitOfWork;
        private readonly ICurrentUserService _currentUser;

        public GetPayoutByIdQueryHandler(IUnitOfWork unitOfWork, ICurrentUserService currentUser)
        {
            _unitOfWork = unitOfWork;
            _currentUser = currentUser;
        }

        public async Task<PayoutResponse> Handle(GetPayoutByIdQuery request, CancellationToken cancellationToken)
        {
            // Looked up before the group check on purpose: the route has no
            // {groupId} segment, so GroupId must be resolved from the
            // payout itself before we know which group to authorize
            // against.
            var payout = await PayoutLookupGuard.GetByIdAsync(
                _unitOfWork, request.PayoutId, cancellationToken);

            await GroupAuthorizationGuard.EnsureCanViewAsync(
                _unitOfWork, _currentUser, payout.GroupId, cancellationToken);

            // Assign only when the lookup actually found a row: this is a
            // non-nullable EF navigation property, and the old `?? payout.GroupCycle`
            // fallback could only ever be null anyway (`??=` runs precisely
            // when it is null) - which is what CS8601 was pointing at.
            if (payout.GroupCycle is null)
            {
                var loadedGroupCycle = await _unitOfWork.Repository<Domain.Entities.GroupCycle>()
                    .GetByIdAsync(payout.GroupCycleId, cancellationToken);

                if (loadedGroupCycle is not null)
                {
                    payout.GroupCycle = loadedGroupCycle;
                }
            }

            payout.BeneficiaryMember ??= await _unitOfWork.Repository<Domain.Entities.GroupMember>()
                .Query()
                .Include(m => m.User)
                .AsNoTracking()
                .SingleAsync(m => m.Id == payout.BeneficiaryMemberId, cancellationToken);

            if (payout.RecordedByUserId is not null)
            {
                payout.RecordedByUser ??= await _unitOfWork.Repository<Domain.Entities.ApplicationUser>()
                    .GetByIdAsync(payout.RecordedByUserId.Value, cancellationToken) ?? payout.RecordedByUser;
            }

            return payout.ToResponse();
        }
    }
}
