namespace Gam3eya.Domain.Enums;

public enum GuarantorStatus
{
    /// <summary>Requested, waiting for the invited guarantor to accept or decline.</summary>
    PendingConsent,

    /// <summary>Guarantor accepted - actively vouching for the member.</summary>
    Active,

    /// <summary>Guarantor declined the request - never became active.</summary>
    Rejected,

    /// <summary>Was Active, then withdrawn (by the group's Owner/Manager or by the guarantor themselves).</summary>
    Revoked
}
