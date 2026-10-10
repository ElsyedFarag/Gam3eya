namespace Gam3eya.Contracts.Options;

/// <summary>
/// Where members send a manual InstaPay wallet top-up. Nothing here is a
/// secret - it is exactly what the member is shown ("transfer to ...").
/// The InstaPay method is offered only when ReceiverAddress is set (or when
/// Paymob's own InstaPay integration is enabled - see WalletTopUpMethods).
/// </summary>
public class InstaPaySettings
{
    public const string SectionName = "InstaPay";

    /// <summary>Account holder's name, shown so the member can check who they are paying.</summary>
    public string ReceiverName { get; set; } = string.Empty;

    /// <summary>The receiving InstaPay address (IPA, e.g. name@instapay) or registered phone number.</summary>
    public string ReceiverAddress { get; set; } = string.Empty;

    /// <summary>
    /// Optional https link that opens the InstaPay app on the payment screen
    /// (an InstaPay payment-request/profile link). Without it the member is
    /// shown the address to copy instead of a pay button.
    /// </summary>
    public string PayUrl { get; set; } = string.Empty;

    public bool IsConfigured => !string.IsNullOrWhiteSpace(ReceiverAddress);
}
