using Ballistics.Core;

namespace Ballistics.Tests;

public class CatalogTests
{
    [Theory]
    [InlineData("AP", "AP")]
    [InlineData("ap", "AP")]
    [InlineData("SOMETHING_NEW", "HE")]
    [InlineData(null, "HE")]
    public void Unknown_shells_fly_like_high_explosive(string? id, string expected)
    {
        Assert.Equal(expected, ShellCatalog.Find(id).Id);
    }

    [Fact]
    public void Mission_wind_stays_the_same_and_in_bounds()
    {
        (double speed, double from) = MissionWind.For("Mission 1");

        Assert.Equal((speed, from), MissionWind.For("Mission 1"));
        Assert.InRange(speed, MissionWind.LightestMetresPerSecond, MissionWind.StrongestMetresPerSecond);
        Assert.InRange(from, 0, 359);
    }

    [Theory]
    [InlineData(-10, 350)]
    [InlineData(370, 10)]
    [InlineData(90, 90)]
    public void Bearings_wrap_into_one_turn(double given, double expected)
    {
        Assert.Equal(expected, Bearing.Normalize(given));
    }

    [Theory]
    [InlineData(1, 5, 0.21)]
    [InlineData(6, 30, 0.7)]
    public void Charge_specs_match_the_game(int charge, double range, double speed)
    {
        ChargeSpec spec = PowderCharge.Spec(charge);

        Assert.Equal(range, spec.MaximumRangeKilometres);
        Assert.Equal(speed, spec.GameSpeedKilometresPerSecond, 6);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(7)]
    public void Charges_outside_one_to_six_are_rejected(int charge)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => PowderCharge.Spec(charge));
    }
}
