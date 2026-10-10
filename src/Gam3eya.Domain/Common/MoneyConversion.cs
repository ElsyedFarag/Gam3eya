namespace Gam3eya.Domain.Common;

/// <summary>
/// The one place that converts a decimal EGP amount to the integer piaster
/// ("cents") count Paymob's API uses everywhere (amount_cents, comparing a
/// webhook's amount_cents back against what we expected to be charged).
/// Extracted from four call sites that had each written
/// <c>(long)Math.Round(amount * 100m, MidpointRounding.AwayFromZero)</c>
/// out by hand, identically - harmless while they stay identical, but a
/// silent, high-impact bug (a webhook amount check that no longer matches
/// what a payment-initiation call actually sent to Paymob) the moment any
/// one of them drifts, e.g. someone "fixes" only the site they're looking
/// at to round a different way.
/// </summary>
public static class MoneyConversion
{
    /// <summary>
    /// Egyptian piasters (1 EGP = 100 piasters) round to the nearest whole
    /// piaster; AwayFromZero (rather than the runtime default,
    /// ToEven/"banker's rounding") matches how a shopper reads a price and
    /// how Paymob's own examples round - .005 EGP becomes 1 piaster, not 0.
    /// </summary>
    public static long ToPaymobAmountCents(decimal amountInEgp) =>
        (long)Math.Round(amountInEgp * 100m, MidpointRounding.AwayFromZero);
}
