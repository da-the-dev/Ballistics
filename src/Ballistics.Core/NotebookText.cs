using System.Globalization;

namespace Ballistics.Core;

/// <summary>The words and numbers on the notebook's pages.</summary>
public static class NotebookText
{
    private const int TableHeadingLines = 4;
    private static readonly int[] WindAngles = { 0, 30, 45, 60, 90, 120, 135, 150, 180 };

    public const string StandardRule =
        "THE STANDARD RULE\n\nBallistics are switched to\nStandard, so no table is needed.\n\nELEV = 12 x KM / CHARGE";

    private const string HowToAim = """
        FIRING TABLES

        {0}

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
        """;

    private const string WindSide = """
        WHICH SIDE IS THE WIND ON?

        Take the wind's bearing minus
        your target's. If you get less
        than zero, add 360.

        0 to 180: wind on your right.
        That number is the ANGLE.

        180 to 360: wind on your left.
        ANGLE is 360 minus the number.

        Then look up ANGLE on the next
        page.

        Short shots can skip all this.
        The blast is wider than the
        drift.
        """;

    private const string Corrections = """
        CORRECTING THE SHOT

        1. Multiply HEAD from the table
           by the HEAD number for your
           ANGLE. Add the answer to your
           range, then look up ELEV. If
           the number has a minus,
           subtract instead.

        2. Do the same with CROSS. Turn
           that many degrees towards
           the wind.
        """;

    /// <summary>Whether the third and fourth pages of notes have anything on them. They explain the wind.</summary>
    public static bool HasWindNotes(BallisticsMode mode, Conditions weather)
    {
        ArgumentNullException.ThrowIfNull(weather);
        return mode == BallisticsMode.Full && !weather.IsCalm;
    }

    /// <summary>One of the four pages of notes.</summary>
    /// <param name="number">1 to 4.</param>
    public static string Notes(int number, BallisticsMode mode, Conditions weather)
    {
        ArgumentNullException.ThrowIfNull(weather);
        if (number == 1)
        {
            return mode == BallisticsMode.Standard
                ? StandardRule
                : string.Format(CultureInfo.InvariantCulture, Lines(HowToAim), WeatherReport.WindLine(weather));
        }

        if (!HasWindNotes(mode, weather))
        {
            return number == 2 ? "NO WIND TO CORRECT FOR\n\nThe tables are right as they\nstand." : "";
        }

        return number switch
        {
            2 => Lines(WindSide),
            3 => WindTable(weather),
            _ => Corrected(weather),
        };
    }

    private static string Corrected(Conditions weather)
    {
        return weather.EarthRotation
            ? Lines(Corrections) + "\n\n" + EarthRotation(weather.LatitudeDegrees)
            : Lines(Corrections);
    }

    /// <summary>
    /// What to multiply the table's 10 m/s columns by, for today's wind. It saves the reader the trigonometry.
    /// </summary>
    private static string WindTable(Conditions weather)
    {
        CultureInfo culture = CultureInfo.InvariantCulture;
        List<string> lines = new()
        {
            $"TODAY'S WIND, {weather.WindMetresPerSecond.ToString("0", culture)} M/S",
            "",
            "ANGLE       HEAD      CROSS",
            "  DEG      TIMES      TIMES",
        };
        foreach (int angle in WindAngles)
        {
            double radians = angle * Math.PI / 180;
            double share = weather.WindMetresPerSecond / 10;
            string head = Tenths(share * Math.Cos(radians)).PadLeft(11);
            string cross = Tenths(share * Math.Sin(radians)).PadLeft(11);
            lines.Add(angle.ToString("0", culture).PadLeft(5) + head + cross);
        }

        lines.Add("\n0 is in your face, 90 from the\nside and 180 behind you.");
        return string.Join("\n", lines);
    }

    private static string EarthRotation(double latitudeDegrees)
    {
        // A shell takes longer to go further, so the drift angle grows with range: about a tenth of a degree for each
        // 10 km at 50 degrees north. South of the equator it goes the other way.
        double strength = Math.Sin(latitudeDegrees * Math.PI / 180) / Math.Sin(50 * Math.PI / 180);
        string near = Tenths(Math.Abs(0.07 * strength));
        string far = Tenths(Math.Abs(0.17 * strength));
        string side = latitudeDegrees < 0 ? "right" : "left";
        return $"3. The Earth turns while the\n   shell flies. Aim {near} deg {side}\n   at 10 km, {far} deg at 30 km.";
    }

    private static string Tenths(double value)
    {
        // Adding zero turns a rounded -0 into 0.
        return (Math.Round(value, 1) + 0.0).ToString("0.0", CultureInfo.InvariantCulture);
    }

    private static string Lines(string text) => text.ReplaceLineEndings("\n");

    /// <summary>
    /// What to write on the player's clipboard for some lines of a page. A row of a table gets its shell and charge,
    /// so that it still means something later. Blank lines and headings are left out of a table.
    /// </summary>
    public static string Copy(NotebookPage page, string text, int firstLine, int lastLine)
    {
        ArgumentNullException.ThrowIfNull(page);
        ArgumentNullException.ThrowIfNull(text);
        string[] lines = text.Split('\n');
        List<string> copied = new();
        for (int index = Math.Max(0, firstLine); index <= Math.Min(lastLine, lines.Length - 1); index++)
        {
            string line = lines[index].Trim();
            if (line.Length == 0)
            {
                continue;
            }

            if (page.IsNotes)
            {
                copied.Add(line);
                continue;
            }

            string[] cells = line.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            if (index < TableHeadingLines || cells.Length < 3)
            {
                continue;
            }

            string note = $"{page.ShellId} charge {page.Number}: {cells[0]} km = {cells[1]}\u00b0";
            if (cells.Length == 5)
            {
                note += $", head {cells[3]} m, cross {cells[4]}\u00b0";
            }

            copied.Add(note);
        }

        return string.Join("\n", copied);
    }

    /// <summary>The table row on a line of a page made by <see cref="Table"/>, or less than 0 for its heading.</summary>
    public static int RowOfLine(int line) => line - TableHeadingLines;

    /// <summary>Whether a click on a line would copy anything.</summary>
    public static bool CanCopy(NotebookPage page, string text, int line)
    {
        return line >= 0 && Copy(page, text, line, line).Length > 0;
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
