using System.Globalization;

namespace Ballistics.Core;

/// <summary>Puts the wind into words, for High Command's teleprinter and the notebook.</summary>
public static class WeatherReport
{
    private static readonly string[] CompassPoints =
    {
        "NORTH", "NORTHEAST", "EAST", "SOUTHEAST", "SOUTH", "SOUTHWEST", "WEST", "NORTHWEST",
    };

    /// <summary>One line that makes sense alone, because the player can copy single lines to the notepad.</summary>
    public static string WindLine(Conditions weather)
    {
        ArgumentNullException.ThrowIfNull(weather);
        if (weather.WindMetresPerSecond == 0)
        {
            return "WIND CALM";
        }

        CultureInfo culture = CultureInfo.InvariantCulture;
        string speed = weather.WindMetresPerSecond.ToString("0", culture);
        string from = weather.WindFromDegrees.ToString("0", culture);
        return $"WIND {speed} M/S FROM {from} DEGREES ({CompassPoint(weather.WindFromDegrees)})";
    }

    /// <summary>
    /// Adds lines, such as the wind, to one of High Command's messages, above the sign-off. Returns null if this isn't
    /// one that opens with its letterhead, or it has one of the lines already. The markup shows the parts, so this works
    /// in every language.
    /// </summary>
    public static IReadOnlyList<string>? AddToOrders(IEnumerable<string> message, IReadOnlyList<string> news)
    {
        List<string> lines = message.SelectMany(line => (line ?? "").ReplaceLineEndings("\n").Split('\n')).ToList();
        if (news.Count == 0 || lines.Count == 0 || !IsBanner(lines[0]) || news.Any(lines.Contains))
        {
            return null;
        }

        int place = lines.Count;
        int signOff = lines.FindLastIndex(IsBanner);
        if (signOff > 0)
        {
            // A line with only a dot separates the sections, and the one above the sign-off stays there.
            place = lines[signOff - 1].Trim() == "." ? signOff - 1 : signOff;
        }

        lines.InsertRange(place, news.Prepend("."));
        return lines;
    }

    // The letterhead and the sign-off are the only lines wholly in bold italic small capitals.
    private static bool IsBanner(string line)
    {
        string start = line.TrimStart();
        return start.StartsWith("<i><b><smallcaps>", StringComparison.Ordinal);
    }

    public static string CompassPoint(double degrees)
    {
        int point = (int)Math.Round(Bearing.Normalize(degrees) / 45) % CompassPoints.Length;
        return CompassPoints[point];
    }
}
