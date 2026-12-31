using Ballistics.Core;

namespace Ballistics.Tests;

public class WindWheelTests
{
    [Theory]
    [InlineData(0, 0.1, 0)]
    [InlineData(0.1, 0, 90)]
    [InlineData(0, -0.1, 180)]
    [InlineData(-0.1, 0, 270)]
    public void The_dial_reads_like_a_compass(double x, double y, double bearing)
    {
        Assert.Equal(bearing, WindWheelLayout.BearingAt(x, y), 3);
    }

    [Fact]
    public void Windows_are_told_from_the_dial()
    {
        Assert.Equal(WheelSpot.Windows, WindWheelLayout.Hit(0, WindWheelLayout.HeadWindowY));
        Assert.Equal(WheelSpot.Windows, WindWheelLayout.Hit(0, WindWheelLayout.CrossWindowY));
        Assert.Equal(WheelSpot.Dial, WindWheelLayout.Hit(0.1, 0));
        Assert.Equal(WheelSpot.Outside, WindWheelLayout.Hit(0.1, 0.1));
    }

    [Fact]
    public void A_wind_on_the_nose_is_all_head_and_one_from_the_right_is_all_cross()
    {
        Conditions weather = new(9, 90, 50, EarthRotation: false);

        WindShares ahead = WindShares.On(weather, 90);
        WindShares right = WindShares.On(weather, 0);

        Assert.Equal(0.9, ahead.Head, 6);
        Assert.Equal(0, ahead.Cross, 6);
        Assert.Equal(0.9, right.Cross, 6);
    }
}
