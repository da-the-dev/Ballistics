using System.Globalization;

namespace Balistics.Core;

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

    public static string CompassPoint(double degrees)
    {
        int point = (int)Math.Round(Bearing.Normalize(degrees) / 45) % CompassPoints.Length;
        return CompassPoints[point];
    }
}
