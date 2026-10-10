namespace Gam3eya.API.Common
{
    /// <summary>Named rate-limiter policies registered in Program.cs.</summary>
    public static class RateLimiting
    {
        /// <summary>
        /// Tighter, per-IP limit for Auth endpoints (register/login/
        /// refresh/reset-password) - these are the endpoints a
        /// credential-stuffing or brute-force script would hit, so they
        /// get a stricter budget than the global limiter.
        /// </summary>
        public const string AuthPolicy = "auth";

        /// <summary>
        /// Per-user (falling back to per-IP) limit for endpoints that kick
        /// off a payment with an external gateway call (Paymob
        /// initiate/wallet top-up/pay-installment) - see Program.cs's
        /// registration for why this exists separately from AuthPolicy.
        /// </summary>
        public const string PaymentInitiationPolicy = "payment-initiation";

        /// <summary>
        /// Per-user limit for creating support tickets / posting replies -
        /// keeps a script or a stuck button from flooding the support
        /// queue and every staff member's notifications.
        /// </summary>
        public const string SupportPolicy = "support";
    }
}
