using Ballistics.Core;

namespace Ballistics.Tests;

public class HandCardTests
{
    private static readonly int[] TurnedRange = { 1, 0, 0, 9 };
    private static readonly int[] TurnedBearing = { 0, 0, 7, 3 };

    private static readonly FiringTableRow[] Rows =
    {
        new(10, 17.1791, 25.9, 51, 0.13),
        new(11, 19.4604, 29.1, 61, 0.15),
    };

    [Fact]
    public void A_row_from_the_book_fills_the_card()
    {
        HandCard card = new();

        card.TakeRow("AP", 3, Rows, 0);

        Assert.Equal("AP", card.ShellText);
        Assert.Equal("3", card.ChargeText);
        Assert.Equal("10 KM", card.RowLabel);
        Assert.Equal("17.18", card.RowText);
        // The difference of the printed numbers, 19.46 - 17.18.
        Assert.Equal("2.28", card.GapText);
        Assert.False(card.CanPrint);
        card.WriteElevation(17.522);
        Assert.Equal("17.52", card.ElevationText);
        Assert.True(card.CanPrint);
    }

    [Fact]
    public void The_last_row_has_no_gap_and_a_missing_row_changes_nothing()
    {
        HandCard card = new();

        card.TakeRow("AP", 3, Rows, 1);
        Assert.Equal("", card.GapText);

        card.TakeRow("HE", 1, Rows, 2);
        Assert.Equal("AP", card.ShellText);
    }

    [Fact]
    public void A_measurement_sets_range_and_bearing_and_drops_the_old_elevation()
    {
        HandCard card = new();
        card.TakeRow("AP", 3, Rows, 0);
        card.WriteElevation(17.52);

        card.Measure(new MapMeasurement(87.34, 10.149));

        Assert.Equal("10.15 km", card.RangeText);
        Assert.Equal("87.3", card.BearingText);
        Assert.Equal("", card.ElevationText);
    }

    [Fact]
    public void Wheels_turn_one_digit_each()
    {
        HandCard card = new();

        card.TurnRangeWheel(0, 1);
        card.TurnRangeWheel(3, -1);
        card.TurnBearingWheel(2, 7);
        card.TurnBearingWheel(3, 3);

        Assert.Equal("10.09 km", card.RangeText);
        Assert.Equal("7.3", card.BearingText);
        Assert.Equal(TurnedRange, Enumerable.Range(0, 4).Select(card.RangeWheel));
        Assert.Equal(TurnedBearing, Enumerable.Range(0, 4).Select(card.BearingWheel));
    }

    [Theory]
    [InlineData(-1, "300.0")]
    [InlineData(1, "100.0")]
    [InlineData(4, "0.0")]
    public void The_hundreds_wheel_goes_from_0_to_3(int steps, string expected)
    {
        HandCard card = new();

        card.TurnBearingWheel(0, steps);

        Assert.Equal(expected, card.BearingText);
    }

    [Fact]
    public void A_bearing_past_360_wraps()
    {
        HandCard card = new();
        card.Measure(new MapMeasurement(359.5, 1));

        card.TurnBearingWheel(1, 1);

        Assert.Equal("9.5", card.BearingText);
    }

    [Theory]
    [InlineData("99.5° / 11.03km", 99.5, 11.03)]
    [InlineData("<color=red>90,0° / 9,50 km</color>", 90, 9.5)]
    [InlineData("Bearing 90° / 5km from me", 90, 5)]
    public void Reads_the_rulers_lines(string line, double bearing, double range)
    {
        Assert.Equal(new MapMeasurement(bearing, range), MapMeasurement.Read(line));
    }

    [Theory]
    [InlineData("Bearing / Distance")]
    [InlineData("Distance 4.54km from Spotter#2")]
    [InlineData("500° / 1km")]
    [InlineData(null)]
    public void Other_lines_are_not_measurements(string? line)
    {
        Assert.Null(MapMeasurement.Read(line));
    }
}
