using FluentValidation;
using Gam3eya.Application.Common.Exceptions;
using Gam3eya.Application.Common.Interfaces;
using Gam3eya.Application.Features.CashPaymentRequests.Common;
using Gam3eya.Application.Features.CashPaymentRequests.Dtos;
using Gam3eya.Domain.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Gam3eya.Application.Features.CashPaymentRequests.Commands.CancelCashPaymentRequest
{
    public record CancelCashPaymentRequestCommand(Guid CashPaymentRequestId) : IRequest<CashPaymentRequestResponse>;

    public class CancelCashPaymentRequestCommandValidator : AbstractValidator<CancelCashPaymentRequestCommand>
    {
        public CancelCashPaymentRequestCommandValidator()
        {
            RuleFor(x => x.CashPaymentRequestId).NotEmpty().WithMessage("معرّف طلب الدفع مطلوب.");
        }
    }

    /// <summary>
    /// Lets the requester withdraw their own claim while it's still
    /// PendingConfirmation - e.g. they picked the wrong installments.
    /// Only the original requester may cancel; an Owner/Manager/Collector
    /// wanting to decline someone else's claim uses Reject instead (which
    /// requires a reason, for the audit trail).
    /// </summary>
    public class CancelCashPaymentRequestCommandHandler
        : IRequestHandler<CancelCashPaymentRequestCommand, CashPaymentRequestResponse>
    {
        private readonly IUnitOfWork _unitOfWork;
        private readonly ICurrentUserService _currentUser;

        public CancelCashPaymentRequestCommandHandler(IUnitOfWork unitOfWork, ICurrentUserService currentUser)
        {
            _unitOfWork = unitOfWork;
            _currentUser = currentUser;
        }

        public async Task<CashPaymentRequestResponse> Handle(
            CancelCashPaymentRequestCommand request,
            CancellationToken cancellationToken)
        {
            var userId = _currentUser.UserId
                ?? throw new UnauthorizedAccessException("Authentication is required.");

            var cashRequest = await _unitOfWork.Repository<Domain.Entities.CashPaymentRequest>()
                .Query()
                .Include(r => r.Group)
                .Include(r => r.GroupMember).ThenInclude(m => m.User)
                .Include(r => r.RequestedByUser)
                .SingleOrDefaultAsync(r => r.Id == request.CashPaymentRequestId, cancellationToken)
                ?? throw new NotFoundException("CashPaymentRequest", request.CashPaymentRequestId);

            if (cashRequest.RequestedByUserId != userId)
            {
                // Hides whether the request exists from anyone but its
                // original requester - same IDOR-avoidance shape used
                // throughout this project (e.g. RespondToGuarantorRequest).
                throw new NotFoundException("CashPaymentRequest", request.CashPaymentRequestId);
            }

            if (cashRequest.Status != CashPaymentRequestStatus.PendingConfirmation)
            {
                throw new ConflictException(
                    $"لا يمكن إلغاء طلب تم التعامل معه بالفعل (الحالة الحالية: {cashRequest.Status}).");
            }

            cashRequest.Status = CashPaymentRequestStatus.Cancelled;
            cashRequest.CancelledAt = DateTime.UtcNow;

            _unitOfWork.Repository<Domain.Entities.CashPaymentRequest>().Update(cashRequest);

            await CashPaymentRequestAuditLogger.LogAsync(
                _unitOfWork,
                _currentUser,
                action: "CashPaymentRequestCancelled",
                cashPaymentRequestId: cashRequest.Id,
                oldValues: new { Status = CashPaymentRequestStatus.PendingConfirmation },
                newValues: new { Status = CashPaymentRequestStatus.Cancelled },
                cancellationToken);

            await _unitOfWork.SaveChangesAsync(cancellationToken);

            return cashRequest.ToResponse();
        }
    }
}
