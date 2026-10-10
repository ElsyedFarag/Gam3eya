using FluentAssertions;
using Gam3eya.Domain.Common;
using Xunit;

namespace Gam3eya.PaymobTests;

public class MoneyConversionTests
{
    [Theory]
    [InlineData(10.00, 1000)]
    [InlineData(1.5, 150)]
    [InlineData(0.01, 1)]
    [InlineData(99.99, 9999)]
    [InlineData(0, 0)]
    public void Converts_whole_and_fractional_EGP_amounts_to_the_expected_cents(decimal egp, long expectedCents)
    {
        MoneyConversion.ToPaymobAmountCents(egp).Should().Be(expectedCents);
    }

    [Theory]
    [InlineData(10.005, 1001)] // rounds up, away from zero - not banker's rounding to even
    [InlineData(10.015, 1002)]
    [InlineData(10.025, 1003)]
    public void Rounds_the_half_piaster_away_from_zero_rather_than_to_even(decimal egp, long expectedCents)
    {
        MoneyConversion.ToPaymobAmountCents(egp).Should().Be(expectedCents);
    }
}
