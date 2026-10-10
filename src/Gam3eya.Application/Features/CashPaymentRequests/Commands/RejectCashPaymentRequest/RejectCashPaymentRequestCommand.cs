using FluentValidation;
using Gam3eya.Application.Common.Exceptions;
using Gam3eya.Application.Common.Interfaces;
using Gam3eya.Application.Features.CashPaymentRequests.Common;
using Gam3eya.Application.Features.CashPaymentRequests.Dtos;
using Gam3eya.Application.Features.Notifications.Common;
using Gam3eya.Application.Features.Payments.Common;
using Gam3eya.Domain.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Gam3eya.Application.Features.CashPaymentRequests.Commands.RejectCashPaymentRequest
{
    public record RejectCashPaymentRequestCommand(
        Guid CashPaymentRequestId,
        string Reason) : IRequest<CashPaymentRequestResponse>;

    public class RejectCashPaymentRequestCommandValidator : AbstractValidator<RejectCashPaymentRequestCommand>
    {
        public RejectCashPaymentRequestCommandValidator()
        {
            RuleFor(x => x.CashPaymentRequestId).NotEmpty().WithMessage("معرّف طلب الدفع مطلوب.");

            RuleFor(x => x.Reason)
                .NotEmpty().WithMessage("سبب الرفض مطلوب.")
                .MaximumLength(500).WithMessage("سبب الرفض طويل جدًا.");
        }
    }

    /// <summary>
    /// Declines a pending cash claim - e.g. the cash never arrived, or the
    /// amount doesn't match. No Payment ever existed for a
    /// PendingConfirmation request, so there is nothing to undo; this only
    /// changes the request's own Status and keeps it in the audit trail
    /// (never deleted), same rule as everywhere else money-adjacent in
    /// this project.
    /// </summary>
    public class RejectCashPaymentRequestCommandHandler
        : IRequestHandler<RejectCashPaymentRequestCommand, CashPaymentRequestResponse>
    {
        private readonly IUnitOfWork _unitOfWork;
        private readonly ICurrentUserService _currentUser;

        public RejectCashPaymentRequestCommandHandler(IUnitOfWork unitOfWork, ICurrentUserService currentUser)
        {
            _unitOfWork = unitOfWork;
            _currentUser = currentUser;
        }

        public async Task<CashPaymentRequestResponse> Handle(
            RejectCashPaymentRequestCommand request,
            CancellationToken cancellationToken)
        {
            var rejectedByUserId = _currentUser.UserId
                ?? throw new UnauthorizedAccessException("Authentication is required.");

            var cashRequest = await _unitOfWork.Repository<Domain.Entities.CashPaymentRequest>()
                .Query()
                .Include(r => r.Group)
                .Include(r => r.GroupMember).ThenInclude(m => m.User)
                .Include(r => r.RequestedByUser)
                .SingleOrDefaultAsync(r => r.Id == request.CashPaymentRequestId, cancellationToken)
                ?? throw new NotFoundException("CashPaymentRequest", request.CashPaymentRequestId);

            await PaymentAuthorizationGuard.EnsureCanRecordAsync(
                _unitOfWork, _currentUser, cashRequest.GroupId, cancellationToken);

            if (cashRequest.Status != CashPaymentRequestStatus.PendingConfirmation)
            {
                throw new ConflictException(
                    $"تم التعامل مع طلب الدفع هذا بالفعل (الحالة الحالية: {cashRequest.Status}).");
            }

            var utcNow = DateTime.UtcNow;
            cashRequest.Status = CashPaymentRequestStatus.Rejected;
            cashRequest.RejectedByUserId = rejectedByUserId;
            cashRequest.RejectedAt = utcNow;
            cashRequest.RejectionReason = request.Reason;
            // Same reasoning as ConfirmCashPaymentRequestCommandHandler -
            // not Included above since it's always null before rejection.
            cashRequest.RejectedByUser = await _unitOfWork.Repository<Domain.Entities.ApplicationUser>()
                .GetByIdAsync(rejectedByUserId, cancellationToken);

            _unitOfWork.Repository<Domain.Entities.CashPaymentRequest>().Update(cashRequest);

            await CashPaymentRequestAuditLogger.LogAsync(
                _unitOfWork,
                _currentUser,
                action: "CashPaymentRejected",
                cashPaymentRequestId: cashRequest.Id,
                oldValues: new { Status = CashPaymentRequestStatus.PendingConfirmation },
                newValues: new { Status = CashPaymentRequestStatus.Rejected, request.Reason },
                cancellationToken);

            await NotificationDispatcher.NotifyAsync(
                _unitOfWork,
                cashRequest.RequestedByUserId,
                title: "تم رفض طلب دفعتك الكاش",
                message: $"تم رفض طلب دفعتك بقيمة {cashRequest.Amount} في جمعية \"{cashRequest.Group.Name}\": {request.Reason}",
                type: NotificationType.Payment,
                cancellationToken);

            await _unitOfWork.SaveChangesAsync(cancellationToken);

            return cashRequest.ToResponse();
        }
    }
}
