namespace Gam3eya.Application.Common.Interfaces;

/// <summary>What Paymob needs to open one direct payment. MerchantOrderId comes back as order.merchant_order_id on the webhook.</summary>
public record DirectPaymentRequest(
    Guid MerchantOrderId,
    decimal Amount,
    string CustomerFirstName,
    string CustomerLastName,
    string CustomerEmail,
    string? CustomerPhone,
    int IntegrationId);

/// <summary>RedirectUrl: a page (https) where the wallet provider finishes the payment, when Paymob returns one.</summary>
public record DirectWalletPaymentResult(string? RedirectUrl, string? PaymobTransactionId);

/// <summary>BillReference: the Fawry reference number the member pays at an outlet or in the Fawry app.</summary>
public record DirectKioskPaymentResult(string BillReference);

/// <summary>
/// Paymob's direct Accept API (auth token -> order -> payment key -> pay), used for the two
/// methods that have their own in-app screens: a mobile wallet (paid from the wallet's app via an
/// SMS link) and Fawry (a reference code). Both are confirmed asynchronously by the same webhook
/// as every other Paymob payment. Failures throw InvalidOperationException with an Arabic,
/// user-safe message (the provider's raw reason travels in InnerException).
/// </summary>
public interface IPaymobDirectPaymentService
{
    Task<DirectWalletPaymentResult> PayWithWalletAsync(
        DirectPaymentRequest request,
        string walletPhoneNumber,
        CancellationToken cancellationToken);

    Task<DirectKioskPaymentResult> CreateKioskReferenceAsync(
        DirectPaymentRequest request,
        CancellationToken cancellationToken);
}
