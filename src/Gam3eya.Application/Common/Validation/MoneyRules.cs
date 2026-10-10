using FluentValidation;

namespace Gam3eya.Application.Common.Validation;

public static class MoneyRules
{
    /// <summary>
    /// Money amounts are stored as decimal(18,2). Without this rule a value
    /// like 0.004 passes "&gt; 0", is applied to the in-memory balance at full
    /// precision, then silently rounded by the database - so the wallet, the
    /// ledger row and the withdrawal/payment row can disagree by fractions of
    /// a piastre - and a value past 16 integer digits overflows the column
    /// and surfaces as a 500. Reject both up front with a clear message.
    /// </summary>
    public static IRuleBuilderOptions<T, decimal> HasMoneyPrecision<T>(this IRuleBuilder<T, decimal> rule) =>
        rule.PrecisionScale(18, 2, ignoreTrailingZeros: true)
            .WithMessage("المبلغ يجب ألا يزيد عن خانتين عشريتين وألا يتجاوز الحد المسموح.");
}
