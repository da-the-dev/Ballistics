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
        Type(entry, card, SheetField.Range, "861");
        Type(entry, card, SheetField.Cross, "00");
        Type(entry, card, SheetField.Bearing, "2968");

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

    // The dot inside the strings is one the player typed.
    [Theory]
    [InlineData(SheetField.Range, "906", 9.06)]
    [InlineData(SheetField.Range, "9.1", 9.1)]
    [InlineData(SheetField.Cross, "28", 0.28)]
    [InlineData(SheetField.Cross, ".5", 0.5)]
    [InlineData(SheetField.Head, "28", 28)]
    [InlineData(SheetField.Elevation, "2439", 24.39)]
    public void Figures_fill_a_box_from_the_right(SheetField field, string typed, double written)
    {
        HandCard card = Card();

        Type(new SheetEntry(), card, field, typed);

        double? value = field switch
        {
            SheetField.Range => card.NewRange,
            SheetField.Cross => card.CrossAnswer,
            SheetField.Head => card.HeadAnswer,
            _ => card.Elevation,
        };
        Assert.Equal(written, value);
    }

    [Theory]
    [InlineData(SheetField.Range, "90", "  90")]
    [InlineData(SheetField.Range, "9.", " 9  ")]
    [InlineData(SheetField.Range, "123456", "1234")]
    [InlineData(SheetField.Range, "906.", " 906")]
    [InlineData(SheetField.Cross, "0.289", "028")]
    [InlineData(SheetField.Head, "2a.8", " 28")]
    public void A_box_only_takes_what_it_has_room_for(SheetField field, string typed, string cells)
    {
        SheetEntry entry = new();
        entry.Start(field);

        foreach (char letter in typed)
        {
            entry.Type(letter);
        }

        Assert.Equal(cells, entry.Cells);
    }

    [Fact]
    public void A_new_target_empties_the_boxes_and_keeps_the_map_in_the_sums()
    {
        HandCard card = Card();

        Assert.Null(card.NewRange);
        Assert.Null(card.NewBearing);
        Assert.Equal(8.51, card.RangeKilometres);
        Assert.Equal("    ", BoxShape.Of(SheetField.Range).Fill(card.NewRange));
        Assert.Equal(" 028", " " + BoxShape.Of(SheetField.Cross).Fill(0.28));
    }

    [Fact]
    public void The_next_step_follows_the_sheet()
    {
        HandCard card = new();
        SheetStep Next() => WorksheetText.NextStep(card, Windy);
        Assert.Equal(SheetStep.Map, Next());
        card.Measure(new MapMeasurement(296.9, 8.51));
        Assert.Equal(SheetStep.Row, Next());
        card.TakeRow("HE", 2, Rows, 0);
        Assert.Equal(SheetStep.Wind, Next());
        card.TakeWind(WindShares.On(Windy, 296.9));
        Assert.Equal(SheetStep.Head, Next());
        card.Write(SheetField.Head, 97);
        Assert.Equal(SheetStep.Range, Next());
        card.Write(SheetField.Range, 9.05);
        Assert.Equal(SheetStep.Cross, Next());
        card.Write(SheetField.Cross, 0);
        Assert.Equal(SheetStep.Bearing, Next());
        card.Write(SheetField.Bearing, 296.8);
        // 9.05 km is past the 8 km row.
        Assert.Equal(SheetStep.Row, Next());
        card.TakeRow("HE", 2, Rows, 1);
        Assert.Equal(SheetStep.Elevation, Next());
        card.Write(SheetField.Elevation, 24.39);
        Assert.Equal(SheetStep.Done, Next());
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
