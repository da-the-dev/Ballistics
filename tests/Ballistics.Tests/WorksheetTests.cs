using Ballistics.Core;

namespace Ballistics.Tests;

public class WorksheetTests
{
    private static readonly FiringTableRow[] Rows =
    {
        new(8, 19.68, 30, 108, 0.40),
        new(9, 24.05, 34, 130, 0.45),
    };

    private static readonly Conditions Windy = new(9, 295, 50, EarthRotation: true);

    // The shot the sheet was drawn for.
    private static HandCard Card()
    {
        HandCard card = new();
        card.Measure(new MapMeasurement(296.9, 8.51));
        card.TakeRow("HE", 2, Rows, 0);
        card.TakeWind(WindShares.On(Windy, 296.9));
        return card;
    }

    [Fact]
    public void The_sheet_writes_in_the_lookups_and_leaves_the_answers()
    {
        HandCard card = Card();

        Assert.Equal("108 × 0.9 =", WorksheetText.Head(card));
        Assert.Equal("8.51 + step 1 =", WorksheetText.Range(card));
        Assert.Equal("0.40 × 0.0 =", WorksheetText.Cross(card));
        Assert.Equal("296.9 ± step 3 − 0.1 =", WorksheetText.NewBearing(card, Windy));
        Assert.Equal("19.68 + (8.51 − 8) × 4.37", WorksheetText.Elevation(card));
    }

    [Fact]
    public void Typed_answers_carry_into_the_next_line()
    {
        HandCard card = Card();
        SheetEntry entry = new();

        Type(entry, card, SheetField.Head, "97");
        Type(entry, card, SheetField.Range, "8,61");
        Type(entry, card, SheetField.Cross, "0.0");
        Type(entry, card, SheetField.Bearing, "296.8");

        Assert.Equal("8.51 + 97 m =", WorksheetText.Range(card));
        Assert.Equal("8.61 km", card.RangeText);
        Assert.Equal("296.8", card.BearingText);
        Assert.Equal("19.68 + (8.61 − 8) × 4.37", WorksheetText.Elevation(card));
        // The map reading stays for the report.
        Assert.Equal(new Polar(8.51, 296.9), card.Measured);
        Assert.Equal(SheetField.None, entry.Field);
    }

    [Fact]
    public void A_tail_wind_from_the_left_turns_the_signs()
    {
        HandCard card = Card();

        card.TakeWind(new WindShares(-0.5, -0.6));

        Assert.Equal("108 × 0.5 =", WorksheetText.Head(card));
        Assert.Equal("8.51 − step 1 =", WorksheetText.Range(card));
        Assert.Equal("° left", WorksheetText.CrossSide(card));
        Assert.Equal("296.9 − step 3 − 0.1 =", WorksheetText.NewBearing(card, Windy));
    }

    [Fact]
    public void A_range_past_the_row_asks_for_the_right_one()
    {
        HandCard card = Card();

        card.Write(SheetField.Range, 9.05);

        Assert.Equal("click the 9 km row in the book", WorksheetText.Elevation(card));
    }

    [Fact]
    public void A_new_target_drops_the_sums_and_another_page_drops_the_answers()
    {
        HandCard card = Card();
        card.Write(SheetField.Head, 97);

        card.TakeRow("HE", 2, Rows, 1);
        Assert.Equal(97, card.HeadAnswer);

        card.TakeRow("AP", 2, Rows, 0);
        Assert.Null(card.HeadAnswer);

        card.Measure(new MapMeasurement(10, 9));
        Assert.Null(card.HeadTimes);
    }

    [Fact]
    public void Only_digits_and_one_point_can_be_typed()
    {
        SheetEntry entry = new();
        entry.Start(SheetField.Bearing);

        foreach (char letter in "a29.6.9-55")
        {
            entry.Type(letter);
        }

        Assert.Equal("29.695", entry.Text);
        entry.Backspace();
        Assert.Equal("29.69", entry.Text);
    }

    private static void Type(SheetEntry entry, HandCard card, SheetField field, string text)
    {
        entry.Start(field);
        foreach (char letter in text)
        {
            entry.Type(letter);
        }

        entry.Commit(card);
    }
}
