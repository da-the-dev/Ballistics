namespace Ballistics.Core;

/// <summary>Standard is the untouched game, Arc adds gravity and drag, Full also adds wind and Earth rotation.</summary>
public enum BallisticsMode
{
    Standard,
    Arc,
    Full,
}

/// <summary>What the solver needs to know about one charge of one gun.</summary>
/// <param name="MaximumRangeKilometres">The game's own maximum range for the charge.</param>
/// <param name="GameSpeedKilometresPerSecond">The game's shell speed, used to keep its flight times.</param>
public sealed record ChargeSpec(double MaximumRangeKilometres, double GameSpeedKilometresPerSecond);

/// <summary>The weather and the planet. Bearings are compass degrees, clockwise from north.</summary>
public sealed record Conditions(
    double WindMetresPerSecond, double WindFromDegrees, double LatitudeDegrees, bool EarthRotation)
{
    public static Conditions Calm { get; } = new(0, 0, 0, false);

    public bool IsCalm => WindMetresPerSecond == 0 && !EarthRotation;
}

/// <summary>Where a shell lands.</summary>
/// <param name="RangeKilometres">Straight distance from the gun to the impact.</param>
/// <param name="DriftDegrees">Bearing of the impact minus the bearing the gun pointed at.</param>
/// <param name="TimeSeconds">Flight time.</param>
public sealed record Impact(double RangeKilometres, double DriftDegrees, double TimeSeconds);

/// <summary>Gun settings that hit a target.</summary>
public sealed record Solution(double ElevationDegrees, double AimBearingDegrees, double TimeSeconds);

public static class Bearing
{
    /// <summary>Wraps a bearing into 0 up to 360.</summary>
    public static double Normalize(double degrees)
    {
        double wrapped = degrees % 360;
        if (wrapped < 0)
        {
            wrapped += 360;
        }

        return wrapped;
    }
}
