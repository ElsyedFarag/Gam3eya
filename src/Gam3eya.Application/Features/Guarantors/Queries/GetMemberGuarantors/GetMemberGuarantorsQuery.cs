using Gam3eya.Application.Common.Interfaces;
using Gam3eya.Application.Features.Group.Common;
using Gam3eya.Application.Features.Guarantors.Common;
using Gam3eya.Application.Features.Guarantors.Dtos;
using Gam3eya.Application.Features.Payments.Common;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Gam3eya.Application.Features.Guarantors.Queries.GetMemberGuarantors
{
    public record GetMemberGuarantorsQuery(Guid GroupId, Guid GroupMemberId) : IRequest<IReadOnlyList<GuarantorResponse>>;

    /// <summary>
    /// All guarantor rows for one member, every status included (Rejected/
    /// Revoked kept as visible history, not hidden) - viewable by anyone
    /// who can view the group, same as the rest of a member's profile.
    /// </summary>
    public class GetMemberGuarantorsQueryHandler
        : IRequestHandler<GetMemberGuarantorsQuery, IReadOnlyList<GuarantorResponse>>
    {
        private readonly IUnitOfWork _unitOfWork;
        private readonly ICurrentUserService _currentUser;

        public GetMemberGuarantorsQueryHandler(IUnitOfWork unitOfWork, ICurrentUserService currentUser)
        {
            _unitOfWork = unitOfWork;
            _currentUser = currentUser;
        }

        public async Task<IReadOnlyList<GuarantorResponse>> Handle(
            GetMemberGuarantorsQuery request,
            CancellationToken cancellationToken)
        {
            await GroupAuthorizationGuard.EnsureCanViewAsync(
                _unitOfWork, _currentUser, request.GroupId, cancellationToken);

            // Confirms the member actually belongs to this group before
            // returning anything scoped to it.
            await PaymentLookupGuard.GetScopedMemberAsync(
                _unitOfWork, request.GroupId, request.GroupMemberId, cancellationToken);

            var guarantors = await _unitOfWork.Repository<Domain.Entities.Guarantor>()
                .Query().AsNoTracking()
                .Where(g => g.GroupId == request.GroupId && g.GroupMemberId == request.GroupMemberId)
                .Include(g => g.Group)
                .Include(g => g.GroupMember).ThenInclude(m => m.User)
                .Include(g => g.GuarantorUser)
                .Include(g => g.RequestedByUser)
                .OrderByDescending(g => g.CreatedAt)
                .ToListAsync(cancellationToken);

            return guarantors.Select(g => g.ToResponse()).ToList();
        }
    }
}
