using Gam3eya.Application.Common.Interfaces;
using Gam3eya.Application.Features.Cycles.Common;
using Gam3eya.Application.Features.Cycles.Dtos;
using Gam3eya.Application.Features.Group.Common;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Gam3eya.Application.Features.Cycles.Queries.GetCycleById
{
    public record GetCycleByIdQuery(Guid GroupId, Guid CycleId) : IRequest<GroupCycleResponse>;

    public class GetCycleByIdQueryHandler : IRequestHandler<GetCycleByIdQuery, GroupCycleResponse>
    {
        private readonly IUnitOfWork _unitOfWork;
        private readonly ICurrentUserService _currentUser;

        public GetCycleByIdQueryHandler(IUnitOfWork unitOfWork, ICurrentUserService currentUser)
        {
            _unitOfWork = unitOfWork;
            _currentUser = currentUser;
        }

        public async Task<GroupCycleResponse> Handle(
            GetCycleByIdQuery request,
            CancellationToken cancellationToken)
        {
            await GroupAuthorizationGuard.EnsureCanViewAsync(
                _unitOfWork, _currentUser, request.GroupId, cancellationToken);

            var cycle = await CycleLookupGuard.GetScopedCycleAsync(
                _unitOfWork, request.GroupId, request.CycleId, cancellationToken);

            cycle.BeneficiaryMember ??= await _unitOfWork.Repository<Domain.Entities.GroupMember>()
                .Query()
                .Include(m => m.User)
                .AsNoTracking()
                .SingleAsync(m => m.Id == cycle.BeneficiaryMemberId, cancellationToken);

            return cycle.ToResponse();
        }
    }
}
