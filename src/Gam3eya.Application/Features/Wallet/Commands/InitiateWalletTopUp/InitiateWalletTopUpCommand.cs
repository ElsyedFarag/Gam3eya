using Gam3eya.Application.Features.FeatureFlags.Common;
using Gam3eya.Application.Common.Validation;
using FluentValidation;
using Gam3eya.Application.Common.Exceptions;
using Gam3eya.Application.Common.Interfaces;
using Gam3eya.Application.Features.Wallet.Common;
using Gam3eya.Contracts.Options;
using Gam3eya.Domain.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Gam3eya.Application.Features.Wallet.Commands.InitiateWalletTopUp
{
    /// <summary>Method defaults to Card so older clients that only send an amount keep working.</summary>
    public record InitiateWalletTopUpCommand(decimal Amount, WalletTopUpMethod Method = WalletTopUpMethod.Card)
        : IRequest<WalletTopUpInitiationResponse>;

    /// <summary>
    /// Flow "PaymobCheckout": send the browser to CheckoutUrl. Every other flow
    /// ("InstaPayTransfer", "MobileWalletSms", "FawryReference") has no checkout: the
    /// member continues on that method's in-app page (CheckoutUrl is null).
    /// </summary>
    public record WalletTopUpInitiationResponse(Guid TransactionId, string? CheckoutUrl, string Flow = "PaymobCheckout");

    public class InitiateWalletTopUpCommandValidator : AbstractValidator<InitiateWalletTopUpCommand>
    {
        public InitiateWalletTopUpCommandValidator()
        {
            RuleFor(x => x.Amount)
                .GreaterThan(0).WithMessage("قيمة الشحن يجب أن تكون أكبر من صفر.")
                .LessThanOrEqualTo(100_000).WithMessage("الحد الأقصى لعملية الشحن الواحدة هو 100,000.")
                .HasMoneyPrecision();

            RuleFor(x => x.Method).IsInEnum().WithMessage("وسيلة الدفع غير معروفة.");
        }
    }

    /// <summary>
    /// Starts a Paymob checkout for topping up the caller's own wallet -
    /// same "only ever produces a pending tracking row + checkout URL,
    /// the real credit happens later from the webhook" shape as
    /// InitiateGatewayPaymentCommand, using WalletTopUpTransaction as its
    /// own dedicated tracking table (see HandlePaymobWebhookCommand's
    /// wallet branch for where the corresponding WalletTransaction is
    /// actually created).
    /// </summary>
    public class InitiateWalletTopUpCommandHandler
        : IRequestHandler<InitiateWalletTopUpCommand, WalletTopUpInitiationResponse>
    {
        private readonly IUnitOfWork _unitOfWork;
        private readonly ICurrentUserService _currentUser;
        private readonly IPaymentGatewayService _paymentGateway;
        private readonly FrontendSettings _frontendSettings;
        private readonly PaymobOptions _paymobOptions;
        private readonly InstaPaySettings _instaPay;
        private readonly ILogger<InitiateWalletTopUpCommandHandler> _logger;
        private readonly IFeatureFlagService _featureFlags;

        /// <summary>Open manual InstaPay top-ups (awaiting transfer or under review) per member - keeps the admin queue from being flooded.</summary>
        private const int MaxOpenInstaPayTopUps = 3;

        /// <summary>Unfinished in-app wallet / Fawry top-ups per member.</summary>
        private const int MaxOpenNativeTopUps = 5;

        public InitiateWalletTopUpCommandHandler(
            IUnitOfWork unitOfWork,
            ICurrentUserService currentUser,
            IPaymentGatewayService paymentGateway,
            IOptions<FrontendSettings> frontendSettings,
            IOptions<PaymobOptions> paymobOptions,
            IOptions<InstaPaySettings> instaPay,
            ILogger<InitiateWalletTopUpCommandHandler> logger,
            IFeatureFlagService featureFlags)
        {
            _featureFlags = featureFlags;
            _unitOfWork = unitOfWork;
            _currentUser = currentUser;
            _paymentGateway = paymentGateway;
            _frontendSettings = frontendSettings.Value;
            _paymobOptions = paymobOptions.Value;
            _instaPay = instaPay.Value;
            _logger = logger;
        }

        public async Task<WalletTopUpInitiationResponse> Handle(
            InitiateWalletTopUpCommand request,
            CancellationToken cancellationToken)
        {
            var userId = _currentUser.UserId
                ?? throw new UnauthorizedAccessException("Authentication is required.");

            await _featureFlags.EnsureNotPausedAsync(
                EmergencyControls.PauseTopUps,
                "شحن المحفظة متوقف مؤقتًا لأعمال صيانة. لو دفعت بالفعل فلوسك في أمان وهتظهر تلقائيًا. حاول لاحقًا.",
                cancellationToken);

            // A method that isn't set up on this server (no Paymob integration id,
            // no InstaPay receiver) is rejected up front rather than sent to a
            // checkout that would fail.
            var flow = WalletTopUpMethods.ResolveFlow(_paymobOptions, _instaPay, request.Method)
                ?? throw new Gam3eya.Application.Common.Exceptions.ValidationException("وسيلة الدفع دي غير متاحة حاليًا. اختار وسيلة تانية.");

            var user = await _unitOfWork.Repository<Domain.Entities.ApplicationUser>()
                .GetByIdAsync(userId, cancellationToken)
                ?? throw new NotFoundException("User", userId);

            if (flow == WalletTopUpFlow.InstaPayTransfer)
            {
                return await InitiateInstaPayTransferAsync(userId, request, cancellationToken);
            }

            if (flow is WalletTopUpFlow.MobileWalletSms or WalletTopUpFlow.FawryReference)
            {
                return await InitiateNativeTopUpAsync(userId, request, flow, cancellationToken);
            }

            var integrationId = WalletTopUpMethods.ResolveIntegrationId(_paymobOptions, request.Method)!.Value;

            var transaction = new Domain.Entities.WalletTopUpTransaction
            {
                UserId = userId,
                Amount = request.Amount,
                Provider = Domain.Enums.PaymentGatewayProvider.Paymob,
                Status = Domain.Enums.PaymentGatewayTransactionStatus.Pending,
                MerchantOrderId = Guid.NewGuid(),
            };

            // Same "ask the provider before persisting" ordering as
            // InitiateGatewayPaymentCommand - an unreachable/misconfigured
            // gateway should fail this request outright rather than
            // leave an orphaned Pending row nobody will ever complete.
            var intention = await _paymentGateway.CreateIntentionAsync(
                new PaymentGatewayIntentionRequest(
                    transaction.MerchantOrderId,
                    request.Amount,
                    user.FirstName,
                    user.LastName,
                    user.Email ?? string.Empty,
                    user.PhoneNumber,
                    RedirectionUrlOverride: string.IsNullOrWhiteSpace(_frontendSettings.BaseUrl)
                        ? null
                        : $"{_frontendSettings.BaseUrl}/wallet",
                    IntegrationIdOverride: integrationId,
                    PaymentMethodLabel: request.Method.ToString()),
                cancellationToken);

            await _unitOfWork.Repository<Domain.Entities.WalletTopUpTransaction>()
                .AddAsync(transaction, cancellationToken);

            await _unitOfWork.SaveChangesAsync(cancellationToken);

            _logger.LogInformation(
                "[WalletTopUp] Created TopUpId={TopUpId} MerchantOrderId={MerchantOrderId} UserId={UserId} Amount={Amount} Method={Method} IntegrationId={IntegrationId} Flow=PaymobCheckout",
                transaction.Id, transaction.MerchantOrderId, userId, transaction.Amount, request.Method, integrationId);

            return new WalletTopUpInitiationResponse(transaction.Id, intention.CheckoutUrl, "PaymobCheckout");
        }

        /// <summary>
        /// No provider is called: the member transfers via InstaPay themselves and
        /// then confirms with the transfer's reference number (see
        /// SubmitInstaPayReferenceCommand), after which an admin verifies it.
        /// </summary>
        private async Task<WalletTopUpInitiationResponse> InitiateInstaPayTransferAsync(
            Guid userId,
            InitiateWalletTopUpCommand request,
            CancellationToken cancellationToken)
        {
            var repo = _unitOfWork.Repository<Domain.Entities.WalletTopUpTransaction>();

            var openCount = await repo.Query().CountAsync(
                t => t.UserId == userId
                    && t.Provider == PaymentGatewayProvider.InstaPay
                    && (t.Status == PaymentGatewayTransactionStatus.Pending
                        || t.Status == PaymentGatewayTransactionStatus.UnderReview),
                cancellationToken);

            if (openCount >= MaxOpenInstaPayTopUps)
            {
                throw new ConflictException("عندك طلبات شحن إنستاباي لسه مفتوحة. كمّلها أو استنى مراجعتها قبل ما تبدأ طلب جديد.");
            }

            var transaction = new Domain.Entities.WalletTopUpTransaction
            {
                UserId = userId,
                Amount = request.Amount,
                Provider = PaymentGatewayProvider.InstaPay,
                Status = PaymentGatewayTransactionStatus.Pending,
                // Never sent to Paymob; just keeps the column's uniqueness and
                // lets the status endpoint look this row up by order id too.
                MerchantOrderId = Guid.NewGuid(),
            };

            await repo.AddAsync(transaction, cancellationToken);
            await _unitOfWork.SaveChangesAsync(cancellationToken);

            _logger.LogInformation(
                "[WalletTopUp] Created TopUpId={TopUpId} MerchantOrderId={MerchantOrderId} UserId={UserId} Amount={Amount} Method={Method} Flow=InstaPayTransfer",
                transaction.Id, transaction.MerchantOrderId, userId, transaction.Amount, request.Method);

            return new WalletTopUpInitiationResponse(transaction.Id, null, "InstaPayTransfer");
        }

        /// <summary>
        /// In-app mobile-wallet / Fawry flows: only the tracking row is created here. Paymob is
        /// contacted on the next step (StartMobileWalletPaymentCommand asks for the wallet number
        /// first; CreateFawryReferenceCommand generates the code), so an abandoned screen costs
        /// nothing and leaves nothing at Paymob.
        /// </summary>
        private async Task<WalletTopUpInitiationResponse> InitiateNativeTopUpAsync(
            Guid userId,
            InitiateWalletTopUpCommand request,
            WalletTopUpFlow flow,
            CancellationToken cancellationToken)
        {
            var repo = _unitOfWork.Repository<Domain.Entities.WalletTopUpTransaction>();

            var openCount = await repo.Query().CountAsync(
                t => t.UserId == userId
                    && (t.Provider == PaymentGatewayProvider.PaymobWallet || t.Provider == PaymentGatewayProvider.PaymobKiosk)
                    && t.Status == PaymentGatewayTransactionStatus.Pending,
                cancellationToken);

            if (openCount >= MaxOpenNativeTopUps)
            {
                throw new ConflictException("عندك طلبات شحن لسه مفتوحة. كمّلها أو استنى مدتها تخلص قبل ما تبدأ طلب جديد.");
            }

            var transaction = new Domain.Entities.WalletTopUpTransaction
            {
                UserId = userId,
                Amount = request.Amount,
                Provider = flow == WalletTopUpFlow.MobileWalletSms
                    ? PaymentGatewayProvider.PaymobWallet
                    : PaymentGatewayProvider.PaymobKiosk,
                Status = PaymentGatewayTransactionStatus.Pending,
                MerchantOrderId = Guid.NewGuid(),
            };

            await repo.AddAsync(transaction, cancellationToken);
            await _unitOfWork.SaveChangesAsync(cancellationToken);

            _logger.LogInformation(
                "[WalletTopUp] Created TopUpId={TopUpId} MerchantOrderId={MerchantOrderId} UserId={UserId} Amount={Amount} Method={Method} Flow={Flow}",
                transaction.Id, transaction.MerchantOrderId, userId, transaction.Amount, request.Method, flow);

            return new WalletTopUpInitiationResponse(transaction.Id, null, flow.ToString());
        }
    }
}
