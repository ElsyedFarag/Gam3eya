using Gam3eya.Application.Features.FeatureFlags.Common;
using Gam3eya.Application.Common.Validation;
using FluentValidation;
using Gam3eya.Application.Common.Exceptions;
using Gam3eya.Application.Common.Interfaces;
using Gam3eya.Application.Features.Group.Common;
using Gam3eya.Application.Features.Payments.Common;
using Gam3eya.Application.Features.Payments.Dtos;
using Gam3eya.Domain.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Gam3eya.Application.Features.Wallet.Commands.PayInstallmentFromWallet
{
    public record PayInstallmentFromWalletCommand(
        Guid GroupId,
        Guid GroupMemberId,
        decimal Amount,
        IReadOnlyList<PaymentAllocationRequestItem> Allocations) : IRequest<PaymentResponse>;

    public class PayInstallmentFromWalletCommandValidator : AbstractValidator<PayInstallmentFromWalletCommand>
    {
        public PayInstallmentFromWalletCommandValidator()
        {
            RuleFor(x => x.GroupId).NotEmpty();
            RuleFor(x => x.GroupMemberId).NotEmpty();
            RuleFor(x => x.Amount).GreaterThan(0).WithMessage("قيمة الدفعة يجب أن تكون أكبر من صفر.")
                .HasMoneyPrecision();
            RuleFor(x => x.Allocations).NotEmpty().WithMessage("يجب تحديد توزيع الدفعة على قسط واحد على الأقل.");

            RuleForEach(x => x.Allocations).ChildRules(allocation =>
            {
                allocation.RuleFor(a => a.InstallmentId).NotEmpty();
                allocation.RuleFor(a => a.Amount).GreaterThan(0).HasMoneyPrecision();
            });

            RuleFor(x => x)
                .Must(x => x.Allocations.Select(a => a.InstallmentId).Distinct().Count() == x.Allocations.Count)
                .WithMessage("لا يمكن تكرار نفس القسط أكثر من مرة في توزيع الدفعة.")
                .When(x => x.Allocations.Count > 0);

            RuleFor(x => x)
                .Must(x => x.Allocations.Sum(a => a.Amount) == x.Amount)
                .WithMessage("إجمالي توزيع الدفعة يجب أن يساوي قيمة الدفعة بالكامل.")
                .When(x => x.Allocations.Count > 0);
        }
    }

    /// <summary>
    /// Unlike InitiateGatewayPaymentCommand (checkout now, Payment later
    /// from a webhook) this is immediate end to end - the wallet balance
    /// is already this app's own money, there's no external provider
    /// round-trip to wait for. Debit and Payment creation happen in one
    /// handler, one SaveChangesAsync: WalletLedger.ApplyAsync throws
    /// before anything else is staged if the balance doesn't cover it,
    /// so there's no scenario where a debit succeeds without producing a
    /// Payment or vice versa.
    ///
    /// Authorization/validation shape deliberately mirrors
    /// InitiateGatewayPaymentCommandHandler (self-service: a member can
    /// always pay their own installments; allocations are validated
    /// against each installment's current remaining balance up front).
    /// </summary>
    public class PayInstallmentFromWalletCommandHandler
        : IRequestHandler<PayInstallmentFromWalletCommand, PaymentResponse>
    {
        private readonly IUnitOfWork _unitOfWork;
        private readonly ICurrentUserService _currentUser;
        private readonly IFeatureFlagService _featureFlags;

        public PayInstallmentFromWalletCommandHandler(IUnitOfWork unitOfWork, ICurrentUserService currentUser, IFeatureFlagService featureFlags)
        {
            _unitOfWork = unitOfWork;
            _currentUser = currentUser;
            _featureFlags = featureFlags;
        }

        public async Task<PaymentResponse> Handle(
            PayInstallmentFromWalletCommand request,
            CancellationToken cancellationToken)
        {
            var payerUserId = _currentUser.UserId
                ?? throw new UnauthorizedAccessException("Authentication is required.");

            await _featureFlags.EnsureNotPausedAsync(
                EmergencyControls.PauseWalletPayments,
                "الدفع من المحفظة متوقف مؤقتًا لأعمال صيانة. حاول مرة أخرى لاحقًا أو أرسل طلب دفع كاش.",
                cancellationToken);

            var group = await _unitOfWork.Repository<Domain.Entities.Group>()
                .GetByIdAsync(request.GroupId, cancellationToken)
                ?? throw new NotFoundException("Group", request.GroupId);

            var member = await PaymentLookupGuard.GetScopedMemberAsync(
                _unitOfWork, request.GroupId, request.GroupMemberId, cancellationToken);

            await EnsureCanPayAsync(request.GroupId, member, cancellationToken);

            if (group.Status is Status.Completed or Status.Cancelled)
            {
                throw new ConflictException($"لا يمكن تسجيل دفعات لجمعية في حالة '{group.Status}'.");
            }

            if (member.Status == GroupMemberStatus.Withdrawn)
            {
                throw new ConflictException("لا يمكن تسجيل دفعة لعضو منسحب من الجمعية.");
            }

            // Wallet debit is always against the *payer's own* wallet
            // (the person authenticated right now), not the target
            // member's - matches how a real wallet works: a Manager
            // paying on behalf of a member spends their own money doing
            // so, exactly like they would handing over physical cash.
            var installmentIds = request.Allocations.Select(a => a.InstallmentId).ToList();

            var installments = await _unitOfWork.Repository<Domain.Entities.Installment>()
                .Query()
                .Where(i => installmentIds.Contains(i.Id))
                .ToListAsync(cancellationToken);

            var installmentsById = installments.ToDictionary(i => i.Id);

            foreach (var allocation in request.Allocations)
            {
                if (!installmentsById.TryGetValue(allocation.InstallmentId, out var installment))
                {
                    throw new NotFoundException("Installment", allocation.InstallmentId);
                }

                if (installment.GroupId != request.GroupId || installment.GroupMemberId != request.GroupMemberId)
                {
                    throw new NotFoundException("Installment", allocation.InstallmentId);
                }

                if (installment.Status == InstallmentStatus.Cancelled)
                {
                    throw new ConflictException($"القسط {installment.Id} ملغى ولا يمكن تحصيل دفعات عليه.");
                }

                if (allocation.Amount > installment.RemainingAmount)
                {
                    throw new ConflictException(
                        $"قيمة التوزيع ({allocation.Amount}) تتجاوز المتبقي على القسط {installment.Id} ({installment.RemainingAmount}).");
                }
            }

            // Throws ConflictException itself if the balance doesn't
            // cover request.Amount - nothing below this line runs in
            // that case, so no Payment/allocation is ever created
            // without a matching successful debit.
            var ledgerEntry = await Common.WalletLedger.ApplyAsync(
                _unitOfWork,
                payerUserId,
                WalletTransactionType.InstallmentPayment,
                -request.Amount,
                $"دفعة قسط في جمعية \"{group.Name}\"",
                referenceId: null, // filled in with the Payment's own Id right after it's created, below
                cancellationToken);

            var payment = new Domain.Entities.Payment
            {
                GroupId = request.GroupId,
                GroupMemberId = request.GroupMemberId,
                Amount = request.Amount,
                PaymentMethod = PaymentMethod.Wallet,
                Notes = "دفعة من المحفظة الإلكترونية.",
                RecordedByUserId = payerUserId,
            };

            await _unitOfWork.Repository<Domain.Entities.Payment>().AddAsync(payment, cancellationToken);

            var utcNow = DateTime.UtcNow;

            foreach (var allocation in request.Allocations)
            {
                var installment = installmentsById[allocation.InstallmentId];

                await _unitOfWork.Repository<Domain.Entities.PaymentAllocation>().AddAsync(
                    new Domain.Entities.PaymentAllocation
                    {
                        Payment = payment,
                        InstallmentId = installment.Id,
                        AllocatedAmount = allocation.Amount,
                    },
                    cancellationToken);

                installment.PaidAmount += allocation.Amount;
                InstallmentStatusCalculator.Recalculate(installment, utcNow);
                _unitOfWork.Repository<Domain.Entities.Installment>().Update(installment);
            }

            await PaymentAuditLogger.LogAsync(
                _unitOfWork,
                _currentUser,
                action: "PaymentRecordedFromWallet",
                paymentId: payment.Id,
                oldValues: null,
                newValues: new { request.GroupId, request.GroupMemberId, request.Amount, request.Allocations },
                cancellationToken);

            await _unitOfWork.SaveChangesAsync(cancellationToken);

            // ledgerEntry.Id only exists after the SaveChanges above
            // assigns it - linking it back to the Payment it paid for is
            // a nice-to-have for the wallet transaction history UI, not
            // required for correctness, so it's a second small update
            // rather than something worth restructuring the flow above for.
            ledgerEntry.ReferenceId = payment.Id;
            _unitOfWork.Repository<Domain.Entities.WalletTransaction>().Update(ledgerEntry);
            await _unitOfWork.SaveChangesAsync(cancellationToken);

            return payment.ToResponse();
        }

        private async Task EnsureCanPayAsync(
            Guid groupId,
            Domain.Entities.GroupMember targetMember,
            CancellationToken cancellationToken)
        {
            if (GroupAuthorizationGuard.IsGlobalAdmin(_currentUser))
            {
                return;
            }

            var userId = _currentUser.UserId
                ?? throw new UnauthorizedAccessException("Authentication is required.");

            if (targetMember.UserId == userId)
            {
                return;
            }

            await PaymentAuthorizationGuard.EnsureCanRecordForMemberAsync(
                _unitOfWork, _currentUser, groupId, targetMember.Id, cancellationToken);
        }
    }
}
