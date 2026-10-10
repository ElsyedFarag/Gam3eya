using Gam3eya.Application.Common.Validation;
using FluentValidation;
using Gam3eya.Application.Common.Exceptions;
using Gam3eya.Application.Features.Payments.Dtos;
using MediatR;

namespace Gam3eya.Application.Features.Payments.Commands.InitiateGatewayPayment
{
    public record InitiateGatewayPaymentCommand(
        Guid GroupId,
        Guid GroupMemberId,
        decimal Amount,
        IReadOnlyList<PaymentAllocationRequestItem> Allocations) : IRequest<GatewayPaymentInitiationResponse>;

    public record GatewayPaymentInitiationResponse(Guid TransactionId, string CheckoutUrl);

    public class InitiateGatewayPaymentCommandValidator : AbstractValidator<InitiateGatewayPaymentCommand>
    {
        public InitiateGatewayPaymentCommandValidator()
        {
            RuleFor(x => x.GroupId).NotEmpty().WithMessage("معرّف الجروب مطلوب.");

            RuleFor(x => x.GroupMemberId).NotEmpty().WithMessage("معرّف العضو مطلوب.");

            RuleFor(x => x.Amount)
                .GreaterThan(0).WithMessage("قيمة الدفعة يجب أن تكون أكبر من صفر.")
                .HasMoneyPrecision();

            RuleFor(x => x.Allocations)
                .NotEmpty().WithMessage("يجب تحديد توزيع الدفعة على قسط واحد على الأقل.");

            RuleForEach(x => x.Allocations).ChildRules(allocation =>
            {
                allocation.RuleFor(a => a.InstallmentId)
                    .NotEmpty().WithMessage("معرّف القسط مطلوب.");

                allocation.RuleFor(a => a.Amount)
                    .GreaterThan(0).WithMessage("قيمة التوزيع يجب أن تكون أكبر من صفر.")
                .HasMoneyPrecision();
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
    /// Retired: paying an installment online-by-card used to start a
    /// Paymob checkout here directly (see git history for the original
    /// implementation - it created a pending PaymentGatewayTransaction
    /// and called IPaymentGatewayService.CreateIntentionAsync). Now, the
    /// only two self-service ways a member settles an installment are
    /// the wallet (money already in the system - PayInstallmentFromWalletCommand)
    /// and a cash request (a manually confirmed handoff -
    /// RequestCashPaymentCommand); see PayInstallmentModal.tsx, which no
    /// longer offers this option either. Someone who wants to pay
    /// online can still do so - by topping up the wallet via Paymob on
    /// WalletPage first, then paying the installment from wallet - so
    /// this keeps exactly one code path (WalletLedger) responsible for
    /// ever crediting a wallet from Paymob, instead of two.
    ///
    /// The command/route/validator are kept (rather than deleted) so a
    /// stale client or a direct API call gets a clear, explained 409
    /// instead of a 404 - this is a deliberate product rule, not a
    /// missing endpoint.
    /// </summary>
    public class InitiateGatewayPaymentCommandHandler
        : IRequestHandler<InitiateGatewayPaymentCommand, GatewayPaymentInitiationResponse>
    {
        public Task<GatewayPaymentInitiationResponse> Handle(
            InitiateGatewayPaymentCommand request,
            CancellationToken cancellationToken)
        {
            throw new ConflictException(
                "الدفع الإلكتروني المباشر للقسط غير متاح حاليًا. من فضلك ادفع من رصيد المحفظة، أو اشحن " +
                "المحفظة أولًا من بوابة الدفع ثم ادفع القسط منها، أو أرسل طلب دفع كاش.");
        }
    }
}
