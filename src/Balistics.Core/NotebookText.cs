using System.Globalization;

namespace Balistics.Core;

/// <summary>The words and numbers on the notebook's pages.</summary>
public static class NotebookText
{
    public const string StandardRule =
        "THE STANDARD RULE\n\nBallistics are switched to\nStandard, so no table is needed.\n\nELEV = 12 x KM / CHARGE";

    public static string HowToAim(BallisticsMode mode, Conditions weather)
    {
        if (mode == BallisticsMode.Standard)
        {
            return StandardRule;
        }

        return $"""
            FIRING TABLES

            {WeatherReport.WindLine(weather)}

            HOW TO LAY THE GUN BY HAND

            1. Read range and bearing off
               the map.
            2. Use the smallest charge that
               reaches. Each adds 5 km.
            3. Find the shell's tab, then
               the page for that charge.
            4. Take ELEV for your range.
               Between two rows, split the
               difference.
            5. Lay elevation and bearing.
            """.ReplaceLineEndings("\n");
    }

    public static string HowToCorrect(BallisticsMode mode, Conditions weather)
    {
        ArgumentNullException.ThrowIfNull(weather);
        if (mode != BallisticsMode.Full || weather.WindMetresPerSecond == 0)
        {
            return "NO WIND TO CORRECT FOR\n\nThe tables are right as they\nstand.";
        }

        string wind = weather.WindMetresPerSecond.ToString("0", CultureInfo.InvariantCulture);
        return $"""
            CORRECTING FOR WIND

            HEAD and CROSS are for a
            10 m/s wind. Use {wind}/10 of them
            for today's {wind} m/s.

            Wind in your face: the shell
            falls short. Add HEAD to the
            range before you look it up.

            Wind at your back: take HEAD
            off the range.

            Wind from the left: lay left
            by CROSS. From the right: lay
            right.
            """.ReplaceLineEndings("\n");
    }

    /// <summary>A table with a fixed-width column for each number.</summary>
    public static string Table(string shellId, int charge, IReadOnlyList<FiringTableRow> rows, bool withWind)
    {
        ArgumentNullException.ThrowIfNull(rows);
        CultureInfo culture = CultureInfo.InvariantCulture;
        // Long pages get small text, so spread their columns to fill the width.
        string gap = new(' ', charge >= 5 ? 8 : 5);
        List<string> lines = new()
        {
            $"{shellId}   CHARGE {charge}   TO {PowderCharge.Spec(charge).MaximumRangeKilometres.ToString("0", culture)} KM",
            "",
            Line(gap, withWind, " KM", " ELEV", " TIME", " HEAD", "CROSS"),
            Line(gap, withWind, "   ", "  DEG", "  SEC", "    M", "  DEG"),
        };
        foreach (FiringTableRow row in rows)
        {
            lines.Add(Line(
                gap,
                withWind,
                row.RangeKilometres.ToString("0", culture).PadLeft(3),
                row.ElevationDegrees.ToString("0.00", culture).PadLeft(5),
                row.TimeSeconds.ToString("0.0", culture).PadLeft(5),
                Math.Abs(row.HeadwindMetres).ToString("0", culture).PadLeft(5),
                Math.Abs(row.CrosswindDegrees).ToString("0.00", culture).PadLeft(5)));
        }

        return string.Join("\n", lines);
    }

    private static string Line(string gap, bool withWind, params string[] cells)
    {
        return string.Join(gap, withWind ? cells : cells.Take(3));
    }
}
