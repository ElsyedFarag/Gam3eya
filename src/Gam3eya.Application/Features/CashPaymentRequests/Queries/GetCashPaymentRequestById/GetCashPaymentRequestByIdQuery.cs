using Gam3eya.Application.Common.Exceptions;
using Gam3eya.Application.Common.Interfaces;
using Gam3eya.Application.Features.CashPaymentRequests.Common;
using Gam3eya.Application.Features.CashPaymentRequests.Dtos;
using Gam3eya.Application.Features.Group.Common;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Gam3eya.Application.Features.CashPaymentRequests.Queries.GetCashPaymentRequestById
{
    public record GetCashPaymentRequestByIdQuery(Guid CashPaymentRequestId) : IRequest<CashPaymentRequestResponse>;

    public class GetCashPaymentRequestByIdQueryHandler
        : IRequestHandler<GetCashPaymentRequestByIdQuery, CashPaymentRequestResponse>
    {
        private readonly IUnitOfWork _unitOfWork;
        private readonly ICurrentUserService _currentUser;

        public GetCashPaymentRequestByIdQueryHandler(IUnitOfWork unitOfWork, ICurrentUserService currentUser)
        {
            _unitOfWork = unitOfWork;
            _currentUser = currentUser;
        }

        public async Task<CashPaymentRequestResponse> Handle(
            GetCashPaymentRequestByIdQuery request,
            CancellationToken cancellationToken)
        {
            var cashRequest = await _unitOfWork.Repository<Domain.Entities.CashPaymentRequest>()
                .Query().AsNoTracking()
                .Include(r => r.Group)
                .Include(r => r.GroupMember).ThenInclude(m => m.User)
                .Include(r => r.RequestedByUser)
                .Include(r => r.ConfirmedByUser)
                .Include(r => r.RejectedByUser)
                .SingleOrDefaultAsync(r => r.Id == request.CashPaymentRequestId, cancellationToken)
                ?? throw new NotFoundException("CashPaymentRequest", request.CashPaymentRequestId);

            await GroupAuthorizationGuard.EnsureCanViewAsync(
                _unitOfWork, _currentUser, cashRequest.GroupId, cancellationToken);

            return cashRequest.ToResponse();
        }
    }
}
