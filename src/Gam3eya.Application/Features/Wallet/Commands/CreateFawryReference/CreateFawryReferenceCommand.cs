using FluentValidation;
using Gam3eya.Application.Common.Exceptions;
using Gam3eya.Application.Common.Interfaces;
using Gam3eya.Application.Features.Notifications.Common;
using Gam3eya.Application.Features.Wallet.Common;
using Gam3eya.Application.Features.Wallet.Dtos;
using Gam3eya.Contracts.Options;
using Gam3eya.Domain.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Gam3eya.Application.Features.Wallet.Commands.CreateFawryReference
{
    public record CreateFawryReferenceCommand(Guid TransactionId) : IRequest<FawryReferenceResponse>;

    public class CreateFawryReferenceCommandValidator : AbstractValidator<CreateFawryReferenceCommand>
    {
        public CreateFawryReferenceCommandValidator()
        {
            RuleFor(x => x.TransactionId).NotEmpty();
        }
    }

    /// <summary>
    /// "إنشاء كود مرجعي": asks Paymob's kiosk integration for a Fawry bill reference for this
    /// top-up. The member pays it at any Fawry outlet (possibly days later); the wallet is credited by
    /// the webhook when Paymob reports the payment, never here.
    ///
    /// Idempotent: asking again after the code exists just returns the same code (the code is kept in
    /// the top-up, see NativeTopUpMarkers), so a reload or double click never creates a second one.
    /// It is also sent to the member as an in-app notification, so it can't be lost by closing the page.
    /// Same ordering/safety reasoning as StartMobileWalletPaymentCommand.
    /// </summary>
    public class CreateFawryReferenceCommandHandler : IRequestHandler<CreateFawryReferenceCommand, FawryReferenceResponse>
    {
        private readonly IUnitOfWork _unitOfWork;
        private readonly ICurrentUserService _currentUser;
        private readonly IPaymobDirectPaymentService _paymob;
        private readonly PaymobOptions _options;
        private readonly ILogger<CreateFawryReferenceCommandHandler> _logger;

        public CreateFawryReferenceCommandHandler(
            IUnitOfWork unitOfWork,
            ICurrentUserService currentUser,
            IPaymobDirectPaymentService paymob,
            IOptions<PaymobOptions> options,
            ILogger<CreateFawryReferenceCommandHandler> logger)
        {
            _unitOfWork = unitOfWork;
            _currentUser = currentUser;
            _paymob = paymob;
            _options = options.Value;
            _logger = logger;
        }

        public async Task<FawryReferenceResponse> Handle(CreateFawryReferenceCommand request, CancellationToken cancellationToken)
        {
            var userId = _currentUser.UserId
                ?? throw new UnauthorizedAccessException("Authentication is required.");

            var transaction = await _unitOfWork.Repository<Domain.Entities.WalletTopUpTransaction>()
                .Query()
                .SingleOrDefaultAsync(
                    t => t.Id == request.TransactionId && t.UserId == userId && t.Provider == PaymentGatewayProvider.PaymobKiosk,
                    cancellationToken)
                ?? throw new NotFoundException("WalletTopUpTransaction", request.TransactionId);

            if (transaction.Status != PaymentGatewayTransactionStatus.Pending)
            {
                throw new ConflictException("طلب الشحن ده خلص. ابدأ طلب شحن جديد.");
            }

            var marker = transaction.ProviderTransactionId;

            var existing = NativeTopUpMarkers.ReadFawryReference(marker);
            if (existing is not null)
            {
                return new FawryReferenceResponse(existing);
            }

            var crashedInit = NativeTopUpMarkers.IsInit(marker)
                && DateTime.UtcNow - (transaction.UpdatedAt ?? transaction.CreatedAt) > NativeTopUpMarkers.InitStaleAfter;

            if (marker is not null && !crashedInit)
            {
                throw new ConflictException("جاري إنشاء الكود، استنى لحظات وحدّث الصفحة.");
            }

            // One mapping for every Paymob method: WalletTopUpMethods.ResolveIntegrationId.
            var integrationId = WalletTopUpMethods.ResolveIntegrationId(_options, WalletTopUpMethod.Fawry)
                ?? throw new Gam3eya.Application.Common.Exceptions.ValidationException("الدفع عبر فوري غير متاح حاليًا.");

            var user = await _unitOfWork.Repository<Domain.Entities.ApplicationUser>()
                .GetByIdAsync(userId, cancellationToken)
                ?? throw new NotFoundException("User", userId);

            // Paymob's Kiosk (Fawry) billing_data rejects a placeholder/invalid phone number
            // outright (this is the root cause behind the "An error has occured" 400 from
            // /acceptance/payments/pay for this flow specifically - see PaymobDirectPaymentService,
            // which otherwise falls back to the literal string "NA" when no phone is supplied).
            // Card/online-card checkouts tolerate "NA" here; Kiosk does not, so this flow alone
            // requires a real Egyptian mobile number up front rather than letting the request
            // reach Paymob with a value it is known to reject.
            var validPhone = Common.EgyptianMobileNumber.Normalize(user.PhoneNumber)
                ?? throw new Gam3eya.Application.Common.Exceptions.ValidationException(
                    "الدفع عبر فوري يحتاج رقم موبايل مصري صحيح على حسابك. برجاء تحديث رقم الهاتف من صفحة الملف الشخصي أولًا.");

            // (1) fresh MerchantOrderId + in-flight marker (a concurrent double click sees the marker and stops)
            transaction.MerchantOrderId = Guid.NewGuid();
            transaction.ProviderTransactionId = NativeTopUpMarkers.FawryInit + transaction.Id;
            await _unitOfWork.SaveChangesAsync(cancellationToken);

            DirectKioskPaymentResult result;
            try
            {
                // (2)
                result = await _paymob.CreateKioskReferenceAsync(
                    new DirectPaymentRequest(
                        transaction.MerchantOrderId,
                        transaction.Amount,
                        user.FirstName,
                        user.LastName,
                        user.Email ?? string.Empty,
                        validPhone,
                        integrationId),
                    cancellationToken);
            }
            catch
            {
                transaction.ProviderTransactionId = null;
                await _unitOfWork.SaveChangesAsync(CancellationToken.None);
                throw;
            }

            // (3) keep the code + tell the member, in one save
            transaction.ProviderTransactionId = NativeTopUpMarkers.FawryReference + result.BillReference;

            await NotificationDispatcher.NotifyAsync(
                _unitOfWork,
                userId,
                title: "كود الدفع عبر فوري",
                message: $"ادفع {transaction.Amount} جنيه لأي وكيل فوري أو من تطبيق فوري باستخدام الكود {result.BillReference}. بيتضاف الرصيد تلقائيًا بعد الدفع.",
                type: NotificationType.Payment,
                cancellationToken);

            await _unitOfWork.SaveChangesAsync(cancellationToken);

            _logger.LogInformation(
                "[WalletTopUp] Fawry reference issued TopUpId={TopUpId} UserId={UserId} Amount={Amount} PaymentMethod={PaymentMethod} IntegrationId={IntegrationId}",
                transaction.Id, userId, transaction.Amount, WalletTopUpMethod.Fawry, integrationId);

            return new FawryReferenceResponse(result.BillReference);
        }
    }
}
