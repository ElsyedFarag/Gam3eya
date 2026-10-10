using Gam3eya.Application.Common.Interfaces;
using Gam3eya.Application.Features.Group.Common;
using Gam3eya.Application.Features.Payments.Common;
using Gam3eya.Application.Features.Payments.Dtos;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Gam3eya.Application.Features.Payments.Queries.GetPaymentById
{
    public record GetPaymentByIdQuery(Guid PaymentId) : IRequest<PaymentResponse>;

    public class GetPaymentByIdQueryHandler : IRequestHandler<GetPaymentByIdQuery, PaymentResponse>
    {
        private readonly IUnitOfWork _unitOfWork;
        private readonly ICurrentUserService _currentUser;

        public GetPaymentByIdQueryHandler(IUnitOfWork unitOfWork, ICurrentUserService currentUser)
        {
            _unitOfWork = unitOfWork;
            _currentUser = currentUser;
        }

        public async Task<PaymentResponse> Handle(GetPaymentByIdQuery request, CancellationToken cancellationToken)
        {
            // Looked up before the group check on purpose: the route has no
            // {groupId} segment, so GroupId must be resolved from the
            // payment itself before we know which group to authorize
            // against.
            var payment = await PaymentLookupGuard.GetByIdAsync(
                _unitOfWork, request.PaymentId, cancellationToken);

            await GroupAuthorizationGuard.EnsureCanViewAsync(
                _unitOfWork, _currentUser, payment.GroupId, cancellationToken);

            payment.GroupMember ??= await _unitOfWork.Repository<Domain.Entities.GroupMember>()
                .Query()
                .Include(m => m.User)
                .AsNoTracking()
                .SingleAsync(m => m.Id == payment.GroupMemberId, cancellationToken);

            // Assign only when the lookup actually found a row: this is a
            // non-nullable EF navigation property, and the old `?? payment.RecordedByUser`
            // fallback could only ever be null anyway (`??=` runs precisely
            // when it is null) - which is what CS8601 was pointing at.
            if (payment.RecordedByUser is null)
            {
                var loadedRecordedByUser = await _unitOfWork.Repository<Domain.Entities.ApplicationUser>()
                    .GetByIdAsync(payment.RecordedByUserId, cancellationToken);

                if (loadedRecordedByUser is not null)
                {
                    payment.RecordedByUser = loadedRecordedByUser;
                }
            }

            if (payment.PaymentAllocations.Count > 0)
            {
                var installmentIds = payment.PaymentAllocations.Select(a => a.InstallmentId).ToList();

                var installments = await _unitOfWork.Repository<Domain.Entities.Installment>()
                    .Query()
                    .Include(i => i.GroupCycle)
                    .Where(i => installmentIds.Contains(i.Id))
                    .AsNoTracking()
                    .ToDictionaryAsync(i => i.Id, cancellationToken);

                foreach (var allocation in payment.PaymentAllocations)
                {
                    if (installments.TryGetValue(allocation.InstallmentId, out var installment))
                    {
                        allocation.Installment = installment;
                    }
                }
            }

            return payment.ToResponse();
        }
    }
}
