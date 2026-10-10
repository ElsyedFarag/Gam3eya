namespace Gam3eya.Application.Features.Wallet.Common
{
    /// <summary>
    /// The transfer reference a member types after paying via InstaPay.
    /// Stored in WalletTopUpTransaction.ProviderTransactionId with a prefix so it
    /// can never collide with a Paymob transaction id (both live in that one
    /// uniquely-indexed column, and Paymob ids are plain numbers a member could
    /// otherwise guess ahead of time to block someone else's payment).
    /// </summary>
    public static class InstaPayReference
    {
        public const string StoragePrefix = "instapay:";

        /// <summary>Trims, drops spaces/dashes and upper-cases; null when it isn't 6-40 letters/digits.</summary>
        public static string? Normalize(string? raw)
        {
            if (string.IsNullOrWhiteSpace(raw))
            {
                return null;
            }

            var cleaned = new string(raw.Where(c => !char.IsWhiteSpace(c) && c != '-').ToArray()).ToUpperInvariant();

            return cleaned.Length is >= 6 and <= 40 && cleaned.All(c => c is (>= '0' and <= '9') or (>= 'A' and <= 'Z'))
                ? cleaned
                : null;
        }

        public static string ToStorage(string normalized) => StoragePrefix + normalized;

        public static string? FromStorage(string? stored) =>
            stored is not null && stored.StartsWith(StoragePrefix, StringComparison.Ordinal)
                ? stored[StoragePrefix.Length..]
                : null;
    }
}
