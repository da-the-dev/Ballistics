using System.Globalization;

namespace Ballistics.Core;

/// <summary>
/// The fire mission card the player fills in: shell, charge and a table row from the book, range and bearing from the
/// map, and the elevation from the crank calculator. A blank field is null.
/// </summary>
public sealed class HandCard
{
    public string? ShellId { get; private set; }

    public int? Charge { get; private set; }

    /// <summary>The range of the table row, which is the one just below the target.</summary>
    public int? RowKilometres { get; private set; }

    public double? RowElevation { get; private set; }

    /// <summary>How much the elevation grows from this row to the next.</summary>
    public double? Gap { get; private set; }

    public double? RangeKilometres { get; private set; }

    public double? BearingDegrees { get; private set; }

    public double? Elevation { get; private set; }

    /// <summary>Range and bearing as clicked on the map, before any wind sum. Null if typed by hand.</summary>
    public Polar? Measured { get; private set; }

    /// <summary>The row's HEAD and CROSS, as the page prints them.</summary>
    public double? HeadMetres { get; private set; }

    public double? CrossDegrees { get; private set; }

    /// <summary>What today's wind makes of HEAD: negative for a tail wind.</summary>
    public double? HeadTimes { get; private set; }

    /// <summary>The same for CROSS: positive when the wind comes from the right.</summary>
    public double? CrossTimes { get; private set; }

    /// <summary>The player's answer to the head sum, in metres.</summary>
    public double? HeadAnswer { get; private set; }

    /// <summary>The player's answer to the cross sum, in degrees.</summary>
    public double? CrossAnswer { get; private set; }

    /// <summary>What the player typed for the new range and bearing. The card starts with the map's.</summary>
    public double? NewRange { get; private set; }

    public double? NewBearing { get; private set; }

    /// <summary>A card needs at least a shell and an elevation before it is worth printing.</summary>
    public bool CanPrint => ShellId != null && Elevation != null;

    /// <summary>Takes a row the player clicked in the book.</summary>
    public void TakeRow(string shellId, int charge, IReadOnlyList<FiringTableRow> rows, int index)
    {
        ArgumentNullException.ThrowIfNull(rows);
        if (index < 0 || index >= rows.Count)
        {
            return;
        }

        // The answers were worked with another page's numbers.
        if (ShellId != shellId || Charge != charge)
        {
            HeadAnswer = null;
            CrossAnswer = null;
        }

        HeadMetres = Math.Round(Math.Abs(rows[index].HeadwindMetres));
        CrossDegrees = Math.Round(Math.Abs(rows[index].CrosswindDegrees), 2);
        ShellId = shellId;
        Charge = charge;
        RowKilometres = (int)Math.Round(rows[index].RangeKilometres);
        RowElevation = Math.Round(rows[index].ElevationDegrees, 2);
        // The gap between the numbers as printed, so that the card agrees with the page.
        Gap = index + 1 < rows.Count
            ? Math.Round(Math.Round(rows[index + 1].ElevationDegrees, 2) - RowElevation.Value, 2)
            : null;
        Elevation = null;
    }

    public void Measure(MapMeasurement measurement)
    {
        ArgumentNullException.ThrowIfNull(measurement);
        BearingDegrees = Bearing.Normalize(Math.Round(measurement.BearingDegrees, 1));
        RangeKilometres = Math.Round(measurement.RangeKilometres, 2);
        Measured = new Polar(RangeKilometres.Value, BearingDegrees.Value);
        Elevation = null;
        // A new target: the wind's side of it and the sums are stale.
        HeadTimes = null;
        CrossTimes = null;
        HeadAnswer = null;
        CrossAnswer = null;
        NewRange = null;
        NewBearing = null;
    }

    /// <summary>Takes what the wind wheel shows.</summary>
    public void TakeWind(WindShares wind)
    {
        ArgumentNullException.ThrowIfNull(wind);
        // Adding zero turns a rounded -0 into 0.
        HeadTimes = Math.Round(wind.Head, 1) + 0.0;
        CrossTimes = Math.Round(wind.Cross, 1) + 0.0;
    }

    /// <summary>Writes a number the player typed.</summary>
    public void Write(SheetField field, double number)
    {
        switch (field)
        {
            case SheetField.Head:
                HeadAnswer = Math.Round(number);
                break;
            case SheetField.Cross:
                CrossAnswer = Math.Round(number, 2);
                break;
            case SheetField.Range:
                NewRange = RangeKilometres = Math.Round(number, 2);
                Elevation = null;
                break;
            case SheetField.Bearing:
                NewBearing = BearingDegrees = Bearing.Normalize(Math.Round(number, 1));
                Elevation = null;
                break;
            case SheetField.Elevation:
                WriteElevation(number);
                break;
        }
    }

    public void WriteElevation(double elevationDegrees) => Elevation = Math.Round(elevationDegrees, 2);

    public void Clear()
    {
        ShellId = null;
        Charge = null;
        RowKilometres = null;
        RowElevation = null;
        Gap = null;
        RangeKilometres = null;
        BearingDegrees = null;
        Elevation = null;
        Measured = null;
        HeadMetres = null;
        CrossDegrees = null;
        HeadTimes = null;
        CrossTimes = null;
        HeadAnswer = null;
        CrossAnswer = null;
        NewRange = null;
        NewBearing = null;
    }

    /// <summary>What a report needs from this card, or null before it has an elevation.</summary>
    /// <param name="round">The shell and charge on the card.</param>
    public CardFigures? Figures(Round round)
    {
        return Elevation == null
            ? null
            : new CardFigures(
                round, RangeKilometres ?? RowKilometres, BearingDegrees, Elevation.Value, Measured, IsFromComputer: false);
    }

    // What is written in each field, blank when unknown.
    public string ShellText => ShellId ?? "";

    public string ChargeText => Charge?.ToString(CultureInfo.InvariantCulture) ?? "";

    public string RowLabel => RowKilometres == null ? "ROW" : $"{RowKilometres} KM";

    public string RowText => Format(RowElevation, "0.00");

    public string GapText => Format(Gap, "0.00");

    public string RangeText => RangeKilometres == null ? "" : Format(RangeKilometres, "0.00") + " km";

    public string BearingText => Format(BearingDegrees, "0.0");

    public string ElevationText => Format(Elevation, "0.00");

    private static string Format(double? value, string format)
    {
        return value?.ToString(format, CultureInfo.InvariantCulture) ?? "";
    }
}
