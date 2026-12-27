using Ballistics.Core;

namespace Ballistics.Tests;

public class PowderChargeTests
{
    [Theory]
    [InlineData(0.1, 1)]
    [InlineData(5.0, 1)]
    [InlineData(5.1, 2)]
    [InlineData(25.0, 5)]
    [InlineData(30.0, 6)]
    public void Range_picks_the_smallest_charge_that_reaches_it(double rangeKilometres, int expectedCharge)
    {
        Assert.Equal(expectedCharge, PowderCharge.SmallestForRange(rangeKilometres));
    }

    [Fact]
    public void Range_past_30_km_is_unreachable()
    {
        Assert.Null(PowderCharge.SmallestForRange(30.1));
    }

    [Theory]
    [InlineData(0.0)]
    [InlineData(-1.0)]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    public void Range_must_be_a_positive_number(double rangeKilometres)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => PowderCharge.SmallestForRange(rangeKilometres));
    }
}
