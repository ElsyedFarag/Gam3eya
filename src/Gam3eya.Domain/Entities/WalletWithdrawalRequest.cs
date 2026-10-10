using Gam3eya.Domain.Common;
using Gam3eya.Domain.Enums;

namespace Gam3eya.Domain.Entities;

/// <summary>
/// A member's request to cash out their wallet balance to their own
/// bank account/Vodafone Cash. The wallet is debited immediately on
/// request (see RequestWalletWithdrawalCommand) - not on admin
/// confirmation - so the same balance can never be requested twice
/// while a first request is still Pending; an admin then transfers the
/// money outside this app (bank transfer, Vodafone Cash) and marks this
/// Completed, or Rejected (which refunds the wallet - see
/// ReviewWalletWithdrawalCommand). Same manual-confirmation shape as
/// CashPaymentRequest, chosen deliberately over integrating Paymob's
/// live payout API for this - that API is already used for group
/// Payouts (see PaymobPayoutGatewayService) but wiring a second,
/// wallet-specific consumer of it is a larger, riskier change than this
/// pass takes on.
/// </summary>
public class WalletWithdrawalRequest : BaseAuditableEntity
{
    public Guid UserId { get; set; }

    public decimal Amount { get; set; }

    public WalletWithdrawalStatus Status { get; set; } = WalletWithdrawalStatus.Pending;

    /// <summary>How the member wants to be paid out - see WithdrawalMethod for the fixed option set.</summary>
    public WithdrawalMethod Method { get; set; }

    /// <summary>Where the member wants the money sent - format depends on Method (email/phone/URL), free text since it also has to fit whatever an admin pastes into their own transfer flow.</summary>
    public string Destination { get; set; } = string.Empty;

    public Guid? ReviewedByUserId { get; set; }
    public DateTime? ReviewedAt { get; set; }
    public string? RejectionReason { get; set; }

    public ApplicationUser User { get; set; } = null!;
    public ApplicationUser? ReviewedByUser { get; set; }

    /// <summary>
    /// Optimistic concurrency token. Approval alone is safe even without
    /// this (the wallet was already debited at request time, not at
    /// review time - see the class doc comment above), but *rejection*
    /// refunds the wallet via WalletLedger, and without this token two
    /// concurrent reject calls (a double-click, or a legitimate request
    /// racing a retried one without a matching Idempotency-Key) could
    /// both pass the handler's `Status != Pending` check before either
    /// commits, refunding the same withdrawal twice.
    /// </summary>
    public byte[] RowVersion { get; set; } = null!;
}
