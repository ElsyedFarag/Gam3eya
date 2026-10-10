using Gam3eya.Domain.Common;
using Gam3eya.Domain.Enums;

namespace Gam3eya.Domain.Entities;

/// <summary>
/// One disbursement attempt against Paymob's Payouts API (a separate
/// product/portal from the Intentions API PaymentGatewayTransaction talks
/// to - different base URL, different OAuth2 credentials, same provider).
/// Kept even for a Payout that only ever went through the manual
/// Owner/Manager "Pay" path (PayPayoutCommandHandler) - that path never
/// creates one of these rows at all, so its absence is itself meaningful:
/// no rows here means this Payout was never disbursed automatically.
///
/// Unlike PaymentGatewayTransaction, this never waits on a webhook - a
/// wallet disbursement (Vodafone Cash) resolves in the same HTTP response
/// per Paymob's own docs, so by the time RequestPayoutCommandHandler
/// returns, this row's Status is already final (Succeeded/Failed) except
/// in the rare Unknown case where the call itself failed to complete.
/// </summary>
public class PayoutGatewayTransaction : BaseAuditableEntity
{
    public Guid PayoutId { get; set; }

    /// <summary>The beneficiary who triggered this specific attempt.</summary>
    public Guid InitiatedByUserId { get; set; }

    public decimal Amount { get; set; }

    /// <summary>Paymob "issuer" value - "vodafone" for every attempt today, kept as a string (not an enum) since Paymob's own issuer list is wider than what this app currently offers as a PaymentMethod.</summary>
    public string Issuer { get; set; } = "vodafone";

    /// <summary>The recipient's mobile wallet number (Paymob calls this "msisdn").</summary>
    public string Msisdn { get; set; } = null!;

    /// <summary>
    /// Our own idempotency reference for this specific attempt, sent to
    /// Paymob as client_reference/client_reference_id. A retry after a
    /// Failed or Unknown attempt gets an entirely new row with a fresh
    /// reference - references are never reused across attempts.
    /// </summary>
    public Guid ClientReference { get; set; }

    public PayoutGatewayTransactionStatus Status { get; set; } = PayoutGatewayTransactionStatus.Pending;

    /// <summary>Paymob's own transaction_id once known - becomes the Payout's ReferenceNumber on success.</summary>
    public string? ProviderTransactionId { get; set; }
    public string? ProviderStatusCode { get; set; }

    /// <summary>Paymob's status_description - often already an Arabic, user-presentable message (e.g. "غير مشترك في خدمة فودافون كاش"), surfaced directly on failure rather than a generic error.</summary>
    public string? ProviderStatusDescription { get; set; }

    /// <summary>Full raw JSON response, kept for support/reconciliation even though the fields above cover the common cases.</summary>
    public string? RawResponseJson { get; set; }

    public Payout Payout { get; set; } = null!;

    /// <summary>Concurrency token, same purpose as every other RowVersion in this project.</summary>
    public byte[] RowVersion { get; set; } = null!;
}
