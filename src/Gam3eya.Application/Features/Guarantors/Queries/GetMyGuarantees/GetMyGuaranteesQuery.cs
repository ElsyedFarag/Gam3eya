using Gam3eya.Application.Common.Interfaces;
using Gam3eya.Application.Features.Guarantors.Common;
using Gam3eya.Application.Features.Guarantors.Dtos;
using Gam3eya.Domain.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Gam3eya.Application.Features.Guarantors.Queries.GetMyGuarantees
{
    /// <summary>Members the current user is actively vouching for, across every group - their outstanding obligations.</summary>
    public record GetMyGuaranteesQuery : IRequest<IReadOnlyList<GuarantorResponse>>;

    public class GetMyGuaranteesQueryHandler : IRequestHandler<GetMyGuaranteesQuery, IReadOnlyList<GuarantorResponse>>
    {
        private readonly IUnitOfWork _unitOfWork;
        private readonly ICurrentUserService _currentUser;

        public GetMyGuaranteesQueryHandler(IUnitOfWork unitOfWork, ICurrentUserService currentUser)
        {
            _unitOfWork = unitOfWork;
            _currentUser = currentUser;
        }

        public async Task<IReadOnlyList<GuarantorResponse>> Handle(
            GetMyGuaranteesQuery request,
            CancellationToken cancellationToken)
        {
            var userId = _currentUser.UserId
                ?? throw new UnauthorizedAccessException("Authentication is required.");

            var guarantees = await _unitOfWork.Repository<Domain.Entities.Guarantor>()
                .Query().AsNoTracking()
                .Where(g => g.GuarantorUserId == userId && g.Status == GuarantorStatus.Active)
                .Include(g => g.Group)
                .Include(g => g.GroupMember).ThenInclude(m => m.User)
                .Include(g => g.GuarantorUser)
                .Include(g => g.RequestedByUser)
                .OrderByDescending(g => g.CreatedAt)
                .ToListAsync(cancellationToken);

            return guarantees.Select(g => g.ToResponse()).ToList();
        }
    }
}
