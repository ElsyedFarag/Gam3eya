using FluentValidation;
using Gam3eya.Application.Common.Exceptions;
using Gam3eya.Application.Common.Interfaces;
using Gam3eya.Application.Features.Wallet.Common;
using Gam3eya.Application.Features.Wallet.Dtos;
using Gam3eya.Contracts.Options;
using Gam3eya.Domain.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Gam3eya.Application.Features.Wallet.Commands.StartMobileWalletPayment
{
    public record StartMobileWalletPaymentCommand(Guid TransactionId, string PhoneNumber) : IRequest<MobileWalletPaymentResponse>;

    public class StartMobileWalletPaymentCommandValidator : AbstractValidator<StartMobileWalletPaymentCommand>
    {
        public StartMobileWalletPaymentCommandValidator()
        {
            RuleFor(x => x.TransactionId).NotEmpty();
            RuleFor(x => x.PhoneNumber).NotEmpty().WithMessage("اكتب رقم محفظتك.").MaximumLength(20);
        }
    }

    /// <summary>
    /// "Pay by SMS with your wallet number": opens a Paymob wallet payment for this top-up. The
    /// member then finishes it from their wallet app; the wallet is credited later by the
    /// HMAC-verified webhook, never here.
    ///
    /// Ordering is deliberate: (1) persist a fresh MerchantOrderId + an "init" marker, (2) call
    /// Paymob, (3) persist the "started" marker. A crash/failure before (2) leaves nothing payable at
    /// Paymob; a failure after (2) still leaves the saved MerchantOrderId that the webhook will match.
    /// A fresh MerchantOrderId per attempt is safe because a retry is only allowed while no payment
    /// was ever opened (marker still null, or a crashed "init" older than 2 minutes).
    /// </summary>
    public class StartMobileWalletPaymentCommandHandler : IRequestHandler<StartMobileWalletPaymentCommand, MobileWalletPaymentResponse>
    {
        private readonly IUnitOfWork _unitOfWork;
        private readonly ICurrentUserService _currentUser;
        private readonly IPaymobDirectPaymentService _paymob;
        private readonly PaymobOptions _options;
        private readonly ILogger<StartMobileWalletPaymentCommandHandler> _logger;

        public StartMobileWalletPaymentCommandHandler(
            IUnitOfWork unitOfWork,
            ICurrentUserService currentUser,
            IPaymobDirectPaymentService paymob,
            IOptions<PaymobOptions> options,
            ILogger<StartMobileWalletPaymentCommandHandler> logger)
        {
            _unitOfWork = unitOfWork;
            _currentUser = currentUser;
            _paymob = paymob;
            _options = options.Value;
            _logger = logger;
        }

        public async Task<MobileWalletPaymentResponse> Handle(StartMobileWalletPaymentCommand request, CancellationToken cancellationToken)
        {
            var userId = _currentUser.UserId
                ?? throw new UnauthorizedAccessException("Authentication is required.");

            var repo = _unitOfWork.Repository<Domain.Entities.WalletTopUpTransaction>();

            var transaction = await repo.Query()
                .SingleOrDefaultAsync(
                    t => t.Id == request.TransactionId && t.UserId == userId && t.Provider == PaymentGatewayProvider.PaymobWallet,
                    cancellationToken)
                ?? throw new NotFoundException("WalletTopUpTransaction", request.TransactionId);

            if (transaction.Status != PaymentGatewayTransactionStatus.Pending)
            {
                throw new ConflictException("طلب الشحن ده خلص. ابدأ طلب شحن جديد.");
            }

            var marker = transaction.ProviderTransactionId;
            var crashedInit = NativeTopUpMarkers.IsInit(marker)
                && DateTime.UtcNow - (transaction.UpdatedAt ?? transaction.CreatedAt) > NativeTopUpMarkers.InitStaleAfter;

            if (marker is not null && !crashedInit)
            {
                throw new ConflictException(NativeTopUpMarkers.IsInit(marker)
                    ? "جاري إرسال طلب الدفع لمحفظتك، استنى لحظات."
                    : "تم إرسال رسالة الدفع لمحفظتك بالفعل. افتح الرسالة القصيرة أو ابدأ طلب شحن جديد.");
            }

            var phone = EgyptianMobileNumber.Normalize(request.PhoneNumber)
                ?? throw new Gam3eya.Application.Common.Exceptions.ValidationException(
                    "رقم المحفظة غير صحيح. اكتب رقم موبايل مصري يبدأ بـ 010 أو 011 أو 012 أو 015.");

            // One mapping for every Paymob method: WalletTopUpMethods.ResolveIntegrationId.
            var integrationId = WalletTopUpMethods.ResolveIntegrationId(_options, WalletTopUpMethod.MobileWallet)
                ?? throw new Gam3eya.Application.Common.Exceptions.ValidationException("الدفع بالمحفظة غير متاح حاليًا.");

            var user = await _unitOfWork.Repository<Domain.Entities.ApplicationUser>()
                .GetByIdAsync(userId, cancellationToken)
                ?? throw new NotFoundException("User", userId);

            // (1)
            transaction.MerchantOrderId = Guid.NewGuid();
            transaction.ProviderTransactionId = NativeTopUpMarkers.WalletInit + transaction.Id;
            await _unitOfWork.SaveChangesAsync(cancellationToken);

            DirectWalletPaymentResult result;
            try
            {
                // (2)
                result = await _paymob.PayWithWalletAsync(
                    new DirectPaymentRequest(
                        transaction.MerchantOrderId,
                        transaction.Amount,
                        user.FirstName,
                        user.LastName,
                        user.Email ?? string.Empty,
                        user.PhoneNumber,
                        integrationId),
                    phone,
                    cancellationToken);
            }
            catch
            {
                // Nothing payable exists at Paymob: release the marker so the member can retry.
                transaction.ProviderTransactionId = null;
                await _unitOfWork.SaveChangesAsync(CancellationToken.None);
                throw;
            }

            // (3)
            transaction.ProviderTransactionId = NativeTopUpMarkers.WalletStarted + (result.PaymobTransactionId ?? transaction.Id.ToString());
            await _unitOfWork.SaveChangesAsync(cancellationToken);

            _logger.LogInformation(
                "[WalletTopUp] Wallet SMS payment requested TopUpId={TopUpId} UserId={UserId} Amount={Amount} PaymentMethod={PaymentMethod} IntegrationId={IntegrationId}",
                transaction.Id, userId, transaction.Amount, WalletTopUpMethod.MobileWallet, integrationId);

            // Only ever hand an https link to the browser.
            var redirect = Uri.TryCreate(result.RedirectUrl, UriKind.Absolute, out var uri) && uri.Scheme == Uri.UriSchemeHttps
                ? uri.ToString()
                : null;

            return new MobileWalletPaymentResponse(redirect);
        }
    }
}
