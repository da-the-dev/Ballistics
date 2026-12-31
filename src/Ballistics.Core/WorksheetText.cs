using System.Globalization;

namespace Ballistics.Core;

/// <summary>A place on the worksheet that wants the player next.</summary>
public enum SheetStep
{
    Done,
    Map,
    Row,
    Wind,
    Head,
    Range,
    Cross,
    Bearing,
    Elevation,
}

/// <summary>
/// The sums the worksheet sets out, with every looked-up number already written in. The answers are the player's.
/// </summary>
public static class WorksheetText
{
    private const string Minus = "\u2212";
    private const string Times = "\u00d7";

    /// <summary>The first thing still to do, in the order the sheet sets it out.</summary>
    public static SheetStep NextStep(HandCard card, Conditions weather)
    {
        ArgumentNullException.ThrowIfNull(card);
        ArgumentNullException.ThrowIfNull(weather);
        if (card.Measured == null && card.RangeKilometres == null)
        {
            return SheetStep.Map;
        }

        if (card.RowKilometres == null)
        {
            return SheetStep.Row;
        }

        bool isWindy = weather.WindMetresPerSecond > 0;
        if (isWindy && card.HeadTimes == null)
        {
            return SheetStep.Wind;
        }

        if (isWindy && card.HeadAnswer == null)
        {
            return SheetStep.Head;
        }

        if (isWindy && card.NewRange == null)
        {
            return SheetStep.Range;
        }

        if (isWindy && card.CrossAnswer == null)
        {
            return SheetStep.Cross;
        }

        double? turn = EarthTurn(card, weather);
        if ((isWindy || (turn != null && turn != 0)) && card.NewBearing == null)
        {
            return SheetStep.Bearing;
        }

        if (card.Elevation != null)
        {
            return SheetStep.Done;
        }

        // The wind can carry the range past the row that was clicked.
        return IsOffTheRow(card) ? SheetStep.Row : SheetStep.Elevation;
    }

    /// <summary>Metres of range for today's head wind.</summary>
    public static string Head(HandCard card)
    {
        ArgumentNullException.ThrowIfNull(card);
        string table = Format(card.HeadMetres, "0") ?? "HEAD";
        string times = Format(Magnitude(card.HeadTimes), "0.0") ?? "times";
        return $"{table} {Times} {times} =";
    }

    /// <summary>The map range with the head wind's metres added, or taken off for a tail wind.</summary>
    public static string Range(HandCard card)
    {
        ArgumentNullException.ThrowIfNull(card);
        string range = Format(card.Measured?.RangeKilometres, "0.00") ?? "range";
        string metres = card.HeadAnswer == null ? "step 1" : Format(card.HeadAnswer, "0") + " m";
        string sign = card.HeadTimes < 0 ? Minus : "+";
        return $"{range} {sign} {metres} =";
    }

    /// <summary>Degrees of bearing for today's cross wind.</summary>
    public static string Cross(HandCard card)
    {
        ArgumentNullException.ThrowIfNull(card);
        string table = Format(card.CrossDegrees, "0.00") ?? "CROSS";
        string times = Format(Magnitude(card.CrossTimes), "0.0") ?? "times";
        return $"{table} {Times} {times} =";
    }

    /// <summary>Which way step 3's degrees go: towards the wind.</summary>
    public static string CrossSide(HandCard card)
    {
        ArgumentNullException.ThrowIfNull(card);
        return card.CrossTimes switch
        {
            > 0 => "\u00b0 right",
            < 0 => "\u00b0 left",
            _ => "\u00b0",
        };
    }

    /// <summary>The map bearing, turned into the wind and against the Earth's turning.</summary>
    public static string NewBearing(HandCard card, Conditions weather)
    {
        ArgumentNullException.ThrowIfNull(card);
        ArgumentNullException.ThrowIfNull(weather);
        string sum = Format(card.Measured?.BearingDegrees, "0.0") ?? "bearing";
        if (weather.WindMetresPerSecond > 0)
        {
            string degrees = Format(card.CrossAnswer, "0.0") ?? "step 3";
            string sign = card.CrossTimes switch
            {
                > 0 => "+",
                < 0 => Minus,
                _ => "\u00b1",
            };
            sum += $" {sign} {degrees}";
        }

        double? turn = EarthTurn(card, weather);
        if (turn != null && turn != 0)
        {
            string sign = turn < 0 ? Minus : "+";
            sum += $" {sign} {Format(Math.Abs(turn.Value), "0.0")}";
        }

        return sum + " =";
    }

    /// <summary>What the last number of step 4 is, or nothing when there is no such number.</summary>
    public static string EarthNote(HandCard card, Conditions weather)
    {
        double? turn = EarthTurn(card, weather);
        return turn == null || turn == 0 ? "" : $"the {Format(Math.Abs(turn.Value), "0.0")} is the Earth turning";
    }

    /// <summary>The row's elevation and the share of its gap, for the arithmometer.</summary>
    public static string Elevation(HandCard card)
    {
        ArgumentNullException.ThrowIfNull(card);
        if (card.RowKilometres is not int row)
        {
            return "ELEV + (range " + Minus + " row) " + Times + " GAP";
        }

        double? range = card.RangeKilometres;
        if (IsOffTheRow(card))
        {
            return $"click the {(int)range!.Value} km row in the book";
        }

        string part = Format(range, "0.00") ?? "range";
        return $"{Format(card.RowElevation, "0.00")} + ({part} {Minus} {row}) {Times} {Format(card.Gap, "0.00") ?? "GAP"}";
    }

    // The sum only holds between the clicked row and the next.
    private static bool IsOffTheRow(HandCard card)
    {
        double? range = card.RangeKilometres;
        int? row = card.RowKilometres;
        return range != null && row != null && (range < row || range >= row + 1);
    }

    // The same rule as the book's page, to the tenth the bearing box can show. Positive turns right.
    private static double? EarthTurn(HandCard card, Conditions weather)
    {
        ArgumentNullException.ThrowIfNull(card);
        ArgumentNullException.ThrowIfNull(weather);
        if (!weather.EarthRotation || card.Measured == null)
        {
            return null;
        }

        return Math.Round(BookWorking.EarthTurnDegrees(card.Measured.RangeKilometres, weather.LatitudeDegrees), 1);
    }

    private static double? Magnitude(double? value) => value == null ? null : Math.Abs(value.Value);

    private static string? Format(double? value, string format) => value?.ToString(format, CultureInfo.InvariantCulture);
}
