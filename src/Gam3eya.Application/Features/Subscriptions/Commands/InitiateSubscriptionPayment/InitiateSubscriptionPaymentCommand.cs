using FluentValidation;
using Gam3eya.Application.Common.Exceptions;
using Gam3eya.Application.Common.Interfaces;
using Gam3eya.Application.Features.Subscriptions.Dtos;
using Gam3eya.Contracts.Options;
using Gam3eya.Domain.Enums;
using MediatR;
using Microsoft.Extensions.Options;

namespace Gam3eya.Application.Features.Subscriptions.Commands.InitiateSubscriptionPayment
{
    public record InitiateSubscriptionPaymentCommand(
        string PlanCode,
        BillingCycle BillingCycle) : IRequest<SubscriptionPaymentInitiationResponse>;

    public class InitiateSubscriptionPaymentCommandValidator : AbstractValidator<InitiateSubscriptionPaymentCommand>
    {
        public InitiateSubscriptionPaymentCommandValidator()
        {
            RuleFor(x => x.PlanCode).NotEmpty().WithMessage("كود الباقة مطلوب.");

            RuleFor(x => x.BillingCycle)
                .IsInEnum().WithMessage("دورة الفوترة (BillingCycle) غير صحيحة.");
        }
    }

    /// <summary>
    /// Starts an online-checkout payment via Paymob for a (new, renewed,
    /// or upgraded) paid subscription. Same two-phase shape as
    /// InitiateGatewayPaymentCommand: only ever produces a pending
    /// SubscriptionPaymentTransaction and a checkout URL here - the
    /// Subscription row itself is only updated once the shared Paymob
    /// webhook confirms the money was actually captured (see
    /// HandlePaymobWebhookCommand).
    /// </summary>
    public class InitiateSubscriptionPaymentCommandHandler
        : IRequestHandler<InitiateSubscriptionPaymentCommand, SubscriptionPaymentInitiationResponse>
    {
        private readonly IUnitOfWork _unitOfWork;
        private readonly ICurrentUserService _currentUser;
        private readonly IPaymentGatewayService _paymentGateway;
        private readonly FrontendSettings _frontendSettings;

        public InitiateSubscriptionPaymentCommandHandler(
            IUnitOfWork unitOfWork,
            ICurrentUserService currentUser,
            IPaymentGatewayService paymentGateway,
            IOptions<FrontendSettings> frontendSettings)
        {
            _unitOfWork = unitOfWork;
            _currentUser = currentUser;
            _paymentGateway = paymentGateway;
            _frontendSettings = frontendSettings.Value;
        }

        public async Task<SubscriptionPaymentInitiationResponse> Handle(
            InitiateSubscriptionPaymentCommand request,
            CancellationToken cancellationToken)
        {
            var userId = _currentUser.UserId
                ?? throw new UnauthorizedAccessException("Authentication is required.");

            var plan = await _unitOfWork.Repository<Domain.Entities.Plan>()
                .SingleOrDefaultAsync(p => p.Code == request.PlanCode && p.IsActive, cancellationToken)
                ?? throw new NotFoundException("Plan", request.PlanCode);

            if (plan.IsDefault)
            {
                throw new ConflictException(
                    "الباقة المجانية لا تحتاج دفع. لو عايز ترجع لها من باقة مدفوعة استخدم إلغاء الاشتراك.");
            }

            var amount = request.BillingCycle == BillingCycle.Monthly ? plan.MonthlyPrice : plan.YearlyPrice;

            if (amount <= 0)
            {
                throw new ConflictException("سعر هذه الباقة غير صحيح - برجاء التواصل مع الدعم الفني.");
            }

            var user = await _unitOfWork.Repository<Domain.Entities.ApplicationUser>()
                .GetByIdAsync(userId, cancellationToken)
                ?? throw new NotFoundException("User", userId);

            var transaction = new Domain.Entities.SubscriptionPaymentTransaction
            {
                UserId = userId,
                PlanId = plan.Id,
                BillingCycle = request.BillingCycle,
                Amount = amount,
                Provider = PaymentGatewayProvider.Paymob,
                Status = PaymentGatewayTransactionStatus.Pending,
                MerchantOrderId = Guid.NewGuid(),
            };

            // Ask the provider for a checkout session BEFORE persisting -
            // same reasoning as InitiateGatewayPaymentCommandHandler: an
            // unreachable/misconfigured provider should fail the request
            // outright rather than leave an orphaned Pending transaction.
            var intention = await _paymentGateway.CreateIntentionAsync(
                new PaymentGatewayIntentionRequest(
                    transaction.MerchantOrderId,
                    amount,
                    user.FirstName,
                    user.LastName,
                    user.Email ?? string.Empty,
                    user.PhoneNumber,
                    RedirectionUrlOverride: string.IsNullOrWhiteSpace(_frontendSettings.BaseUrl)
                        ? null
                        : $"{_frontendSettings.BaseUrl}/subscriptions/checkout/result"),
                cancellationToken);

            await _unitOfWork.Repository<Domain.Entities.SubscriptionPaymentTransaction>()
                .AddAsync(transaction, cancellationToken);

            await _unitOfWork.SaveChangesAsync(cancellationToken);

            return new SubscriptionPaymentInitiationResponse(transaction.Id, intention.CheckoutUrl);
        }
    }
}
