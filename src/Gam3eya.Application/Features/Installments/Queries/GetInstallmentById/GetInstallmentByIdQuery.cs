using Gam3eya.Application.Common.Interfaces;
using Gam3eya.Application.Features.Group.Common;
using Gam3eya.Application.Features.Installments.Common;
using Gam3eya.Application.Features.Installments.Dtos;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Gam3eya.Application.Features.Installments.Queries.GetInstallmentById
{
    public record GetInstallmentByIdQuery(Guid InstallmentId) : IRequest<InstallmentResponse>;

    public class GetInstallmentByIdQueryHandler
        : IRequestHandler<GetInstallmentByIdQuery, InstallmentResponse>
    {
        private readonly IUnitOfWork _unitOfWork;
        private readonly ICurrentUserService _currentUser;

        public GetInstallmentByIdQueryHandler(IUnitOfWork unitOfWork, ICurrentUserService currentUser)
        {
            _unitOfWork = unitOfWork;
            _currentUser = currentUser;
        }

        public async Task<InstallmentResponse> Handle(
            GetInstallmentByIdQuery request,
            CancellationToken cancellationToken)
        {
            // Looked up before the group check on purpose: the route has no
            // {groupId} segment, so we must resolve GroupId from the
            // installment itself before we know which group to authorize
            // against.
            var installment = await InstallmentLookupGuard.GetByIdAsync(
                _unitOfWork, request.InstallmentId, cancellationToken);

            await GroupAuthorizationGuard.EnsureCanViewAsync(
                _unitOfWork, _currentUser, installment.GroupId, cancellationToken);

            installment.GroupCycle ??= await _unitOfWork.Repository<Domain.Entities.GroupCycle>()
                .Query()
                .AsNoTracking()
                .SingleAsync(c => c.Id == installment.GroupCycleId, cancellationToken);

            installment.GroupMember ??= await _unitOfWork.Repository<Domain.Entities.GroupMember>()
                .Query()
                .Include(m => m.User)
                .AsNoTracking()
                .SingleAsync(m => m.Id == installment.GroupMemberId, cancellationToken);

            return installment.ToResponse();
        }
    }
}
