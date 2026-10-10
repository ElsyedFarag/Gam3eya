using FluentValidation;
using Gam3eya.Application.Common.Exceptions;
using Gam3eya.Application.Common.Interfaces;
using Gam3eya.Application.Features.Payments.Common;
using Gam3eya.Application.Features.Payments.Dtos;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Gam3eya.Application.Features.Payments.Commands.ReversePayment
{
    public record ReversePaymentCommand(Guid PaymentId, string Reason) : IRequest<PaymentResponse>;

    public class ReversePaymentCommandValidator : AbstractValidator<ReversePaymentCommand>
    {
        public ReversePaymentCommandValidator()
        {
            RuleFor(x => x.PaymentId).NotEmpty().WithMessage("معرّف الدفعة مطلوب.");

            RuleFor(x => x.Reason)
                .NotEmpty().WithMessage("سبب عكس الدفعة مطلوب.")
                .MaximumLength(500).WithMessage("سبب عكس الدفعة طويل جدًا.");
        }
    }

    /// <summary>
    /// Financial corrections happen via Reversal, never Delete. Reversing a
    /// Payment keeps the row (full audit trail) but undoes its effect on
    /// every Installment it was allocated to, recomputing each one's
    /// Status from its (now lower) PaidAmount. All of it - flag flip,
    /// installment rollbacks, AuditLog - goes through one SaveChangesAsync
    /// call, so it commits or rolls back together.
    /// </summary>
    public class ReversePaymentCommandHandler : IRequestHandler<ReversePaymentCommand, PaymentResponse>
    {
        private readonly IUnitOfWork _unitOfWork;
        private readonly ICurrentUserService _currentUser;

        public ReversePaymentCommandHandler(IUnitOfWork unitOfWork, ICurrentUserService currentUser)
        {
            _unitOfWork = unitOfWork;
            _currentUser = currentUser;
        }

        public async Task<PaymentResponse> Handle(ReversePaymentCommand request, CancellationToken cancellationToken)
        {
            var reversedByUserId = _currentUser.UserId
                ?? throw new UnauthorizedAccessException("Authentication is required.");

            var payment = await PaymentLookupGuard.GetByIdAsync(
                _unitOfWork, request.PaymentId, cancellationToken);

            await PaymentAuthorizationGuard.EnsureCanReverseAsync(
                _unitOfWork, _currentUser, payment.GroupId, cancellationToken);

            if (payment.IsReversed)
            {
                throw new ConflictException("هذه الدفعة معكوسة بالفعل ولا يمكن عكسها مرة أخرى.");
            }

            var installmentIds = payment.PaymentAllocations.Select(a => a.InstallmentId).ToList();

            var installments = await _unitOfWork.Repository<Domain.Entities.Installment>()
                .Query()
                .Where(i => installmentIds.Contains(i.Id))
                .ToListAsync(cancellationToken);

            var installmentsById = installments.ToDictionary(i => i.Id);
            var utcNow = DateTime.UtcNow;

            foreach (var allocation in payment.PaymentAllocations)
            {
                if (!installmentsById.TryGetValue(allocation.InstallmentId, out var installment))
                {
                    // The installment row is gone for some other reason;
                    // don't let a stale reference block the reversal of the
                    // rest of the payment's allocations.
                    continue;
                }

                installment.PaidAmount -= allocation.AllocatedAmount;
                if (installment.PaidAmount < 0)
                {
                    installment.PaidAmount = 0;
                }

                InstallmentStatusCalculator.Recalculate(installment, utcNow);
                _unitOfWork.Repository<Domain.Entities.Installment>().Update(installment);
            }

            var oldValues = new { payment.IsReversed };

            payment.IsReversed = true;
            payment.ReversedAt = utcNow;
            payment.ReversedByUserId = reversedByUserId;
            payment.ReversalReason = request.Reason;

            _unitOfWork.Repository<Domain.Entities.Payment>().Update(payment);

            await PaymentAuditLogger.LogAsync(
                _unitOfWork,
                _currentUser,
                action: "PaymentReversed",
                paymentId: payment.Id,
                oldValues,
                newValues: new { payment.IsReversed, payment.ReversedAt, Reason = request.Reason },
                cancellationToken);

            await _unitOfWork.SaveChangesAsync(cancellationToken);

            payment.GroupMember = await _unitOfWork.Repository<Domain.Entities.GroupMember>()
                .Query()
                .Include(m => m.User)
                .AsNoTracking()
                .SingleAsync(m => m.Id == payment.GroupMemberId, cancellationToken);

            payment.RecordedByUser = await _unitOfWork.Repository<Domain.Entities.ApplicationUser>()
                .GetByIdAsync(payment.RecordedByUserId, cancellationToken) ?? payment.RecordedByUser;

            foreach (var allocation in payment.PaymentAllocations)
            {
                if (installmentsById.TryGetValue(allocation.InstallmentId, out var installment))
                {
                    allocation.Installment = installment;
                }
            }

            return payment.ToResponse();
        }
    }
}
