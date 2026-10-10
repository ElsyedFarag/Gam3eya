namespace Gam3eya.Application.Features.Users.Dtos
{
    /// <summary>
    /// A trust "tier" is a coarse label derived from Score - meant for a
    /// quick badge in the UI (color-coded), while Score itself carries the
    /// precision for anyone who wants the detail.
    /// </summary>
    public enum TrustTier
    {
        /// <summary>No completed group history yet to score - a brand-new account is neither trusted nor distrusted.</summary>
        NoHistory,
        Poor,
        Fair,
        Good,
        Excellent
    }

    public record TrustScoreResponse(
        Guid UserId,
        bool HasSufficientHistory,
        int Score,
        TrustTier Tier,
        int TotalGroupsJoined,
        int CompletedGroupsCount,
        int WithdrawnGroupsCount,
        int TotalInstallmentsDue,
        int PaidOnTimeCount,
        int PaidLateCount,
        int CurrentlyOverdueCount,
        decimal OnTimePaymentRatePercentage,
        int ReversedPaymentsCount,
        int PostPayoutDefaultCount,
        string Summary);
}
