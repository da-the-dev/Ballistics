namespace Ballistics.Core;

/// <summary>A range and compass bearing, both measured from the gun.</summary>
public sealed record Polar(double RangeKilometres, double BearingDegrees)
{
    public double KilometresTo(Polar other)
    {
        ArgumentNullException.ThrowIfNull(other);
        double between = (other.BearingDegrees - BearingDegrees) * Math.PI / 180;
        double square = (RangeKilometres * RangeKilometres) + (other.RangeKilometres * other.RangeKilometres) -
            (2 * RangeKilometres * other.RangeKilometres * Math.Cos(between));
        // Rounding can take the square of no distance just below zero.
        return Math.Sqrt(Math.Max(0, square));
    }
}

/// <summary>
/// What today's wind makes of the tables' 10 m/s columns on one bearing. Head is negative for a tail wind, and cross is
/// positive when the wind comes from the right.
/// </summary>
public sealed record WindShares(double Head, double Cross)
{
    public static WindShares On(Conditions weather, double bearingDegrees)
    {
        ArgumentNullException.ThrowIfNull(weather);
        double angle = (weather.WindFromDegrees - bearingDegrees) * Math.PI / 180;
        double share = weather.WindMetresPerSecond / 10;
        return new WindShares(share * Math.Cos(angle), share * Math.Sin(angle));
    }
}

/// <summary>
/// The working the books teach, done without a single slip. It is not exact: it takes a straight line between two
/// rows of a table, and treats wind across and along the shot separately.
/// </summary>
public static class BookWorking
{
    /// <summary>The range and bearing to lay after correcting a map reading for wind and the Earth's turning.</summary>
    public static Polar Correct(IReadOnlyList<FiringTableRow> rows, Polar measured, Conditions weather)
    {
        ArgumentNullException.ThrowIfNull(measured);
        ArgumentNullException.ThrowIfNull(weather);
        double range = measured.RangeKilometres;
        double bearing = measured.BearingDegrees;
        if (weather.IsCalm)
        {
            return measured;
        }

        WindShares wind = WindShares.On(weather, bearing);
        // Positive HEAD drops the shell short, so it is added to the range. A tailwind makes it negative.
        double head = Between(rows, range, row => row.HeadwindMetres) * wind.Head;
        // Turn towards the wind: positive when it comes from the right.
        double cross = Between(rows, range, row => row.CrosswindDegrees) * wind.Cross;

        if (weather.EarthRotation)
        {
            cross += EarthTurnDegrees(range, weather.LatitudeDegrees);
        }

        return new Polar(range + (head / 1000), Bearing.Normalize(bearing + cross));
    }

    /// <summary>The turn that makes up for the Earth's, negative being left.</summary>
    public static double EarthTurnDegrees(double rangeKilometres, double latitudeDegrees)
    {
        // The page's rule: 0.07 degrees left at 10 km and 0.17 at 30 km, at 50 degrees north.
        double strength = Math.Sin(latitudeDegrees * Math.PI / 180) / Math.Sin(50 * Math.PI / 180);
        return -(0.02 + (0.005 * rangeKilometres)) * strength;
    }

    /// <summary>
    /// The elevation for a range, split between the two nearest rows as they are printed. Null past the table's end.
    /// </summary>
    public static double? Elevation(IReadOnlyList<FiringTableRow> rows, double rangeKilometres)
    {
        ArgumentNullException.ThrowIfNull(rows);
        if (rows.Count == 0 || rangeKilometres < 0 || rangeKilometres > rows[^1].RangeKilometres)
        {
            return null;
        }

        int index = Math.Min((int)rangeKilometres, rows.Count - 2);
        if (index < 0)
        {
            return null;
        }

        double below = Math.Round(rows[index].ElevationDegrees, 2);
        double gap = Math.Round(Math.Round(rows[index + 1].ElevationDegrees, 2) - below, 2);
        return Math.Round(below + (gap * (rangeKilometres - index)), 2);
    }

    // A column's value at a range. Past the end of the table it stays at the last row's.
    private static double Between(
        IReadOnlyList<FiringTableRow> rows, double rangeKilometres, Func<FiringTableRow, double> column)
    {
        ArgumentNullException.ThrowIfNull(rows);
        if (rows.Count < 2)
        {
            return 0;
        }

        int index = Math.Clamp((int)rangeKilometres, 0, rows.Count - 2);
        double part = Math.Clamp(rangeKilometres - index, 0, 1);
        return column(rows[index]) + ((column(rows[index + 1]) - column(rows[index])) * part);
    }
}
