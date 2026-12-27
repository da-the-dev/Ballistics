using System.Globalization;
using System.Text.RegularExpressions;

namespace Ballistics.Core;

/// <summary>A line the map ruler writes on the player's clipboard, such as "99.5° / 11.03km".</summary>
public sealed record MapMeasurement(double BearingDegrees, double RangeKilometres)
{
    private static readonly Regex Markup = new("<[^>]*>", RegexOptions.Compiled);

    // The game may write a decimal comma in some languages.
    private static readonly Regex Line = new(
        @"(\d{1,3}(?:[.,]\d+)?)\s*°\s*/\s*(\d{1,2}(?:[.,]\d+)?)\s*km", RegexOptions.Compiled);

    /// <summary>Reads the measurement on a line of notes, or returns null if there is none.</summary>
    public static MapMeasurement? Read(string? text)
    {
        if (text == null)
        {
            return null;
        }

        Match found = Line.Match(Markup.Replace(text, ""));
        if (!found.Success)
        {
            return null;
        }

        double bearing = Number(found.Groups[1].Value);
        double range = Number(found.Groups[2].Value);
        return bearing <= 360 ? new MapMeasurement(bearing, range) : null;
    }

    private static double Number(string text)
    {
        return double.Parse(text.Replace(',', '.'), CultureInfo.InvariantCulture);
    }
}
