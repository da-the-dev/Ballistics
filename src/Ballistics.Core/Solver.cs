using System.Collections.Concurrent;

namespace Ballistics.Core;

/// <summary>
/// The one place that answers ballistics questions. The computer, card, stopwatch, map marker, shell and firing
/// table all ask here, so they can't disagree.
/// </summary>
public sealed class Solver
{
    // Each charge can throw a little past the game's maximum range. The slack keeps the elevation for maximum range
    // well short of the peak, where a small elevation error would matter little but the table would be hard to
    // interpolate, and leaves room to reach the edge of the band into a headwind.
    private const double PeakOverMaximum = 1.1;

    private readonly double _stepSeconds;
    // The game layer writes the firing tables on a background thread while the game asks for shots.
    private readonly ConcurrentDictionary<(Shell, double), Fit> _fits = new();

    /// <param name="realFlightTime">
    /// False keeps the game's flight time at each charge's maximum range, so mission timers still work.
    /// </param>
    public Solver(bool realFlightTime = false, double stepSeconds = 0.25)
    {
        RealFlightTime = realFlightTime;
        _stepSeconds = stepSeconds;
    }

    public bool RealFlightTime { get; set; }

    // Depends only on the shell and the range band, so the game's slightly rounded speeds don't cause a refit.
    private sealed record Fit(double MuzzleSpeed, double PeakElevation, double SecondsAtMaximum);

    /// <summary>Returns where a shell lands for these gun settings.</summary>
    public Impact Fly(
        Shell shell, ChargeSpec charge, double elevationDegrees, double bearingDegrees, Conditions conditions)
    {
        Fit fit = FitFor(shell, charge);
        Trajectory.Landing landing = Trajectory.Simulate(
            shell, fit.MuzzleSpeed, elevationDegrees, bearingDegrees, conditions, _stepSeconds);

        double range = Math.Sqrt((landing.East * landing.East) + (landing.North * landing.North));
        double drift = 0;
        if (range > 0)
        {
            double impactBearing = Math.Atan2(landing.East, landing.North) * 180 / Math.PI;
            drift = Math.IEEERemainder(impactBearing - bearingDegrees, 360);
        }

        double seconds = landing.Seconds;
        if (!RealFlightTime)
        {
            double gameSeconds = charge.MaximumRangeKilometres / charge.GameSpeedKilometresPerSecond;
            seconds *= gameSeconds / fit.SecondsAtMaximum;
        }

        return new Impact(range / 1000, drift, seconds);
    }

    /// <summary>
    /// Returns the low-angle settings that land a shell at this range and bearing, or null if the charge can't.
    /// </summary>
    public Solution? Solve(
        Shell shell, ChargeSpec charge, double rangeKilometres, double bearingDegrees, Conditions conditions)
    {
        if (!double.IsFinite(rangeKilometres) || rangeKilometres <= 0)
        {
            return null;
        }

        double highest = FitFor(shell, charge).PeakElevation;
        double aim = bearingDegrees;
        double elevation = 0;
        Impact impact = new(0, 0, 0);

        // Wind makes range depend on the aim bearing and drift depend on elevation, so settle them in turns.
        for (int pass = 0; pass < 3; pass++)
        {
            if (Fly(shell, charge, highest, aim, conditions).RangeKilometres < rangeKilometres)
            {
                return null;
            }

            double low = 0;
            double high = highest;
            for (int step = 0; step < 30; step++)
            {
                elevation = (low + high) / 2;
                impact = Fly(shell, charge, elevation, aim, conditions);
                if (impact.RangeKilometres < rangeKilometres)
                {
                    low = elevation;
                }
                else
                {
                    high = elevation;
                }
            }

            aim = bearingDegrees - impact.DriftDegrees;
            if (conditions.IsCalm)
            {
                break;
            }
        }

        return new Solution(elevation, Bearing.Normalize(aim), impact.TimeSeconds);
    }

    /// <summary>Finds the muzzle speed that gives the charge its range, then remembers it.</summary>
    private Fit FitFor(Shell shell, ChargeSpec charge)
    {
        if (_fits.TryGetValue((shell, charge.MaximumRangeKilometres), out Fit? known))
        {
            return known;
        }

        double peakRange = charge.MaximumRangeKilometres * 1000 * PeakOverMaximum;
        double low = 50;
        double high = 5000;
        double speed = low;
        double peakElevation = 0;
        for (int step = 0; step < 20; step++)
        {
            speed = (low + high) / 2;
            peakElevation = PeakElevation(shell, speed);
            if (CalmRange(shell, speed, peakElevation) < peakRange)
            {
                low = speed;
            }
            else
            {
                high = speed;
            }
        }

        // Flight time at maximum range, for the scale that keeps the game's timing.
        double below = 0;
        double above = peakElevation;
        for (int step = 0; step < 20; step++)
        {
            double middle = (below + above) / 2;
            if (CalmRange(shell, speed, middle) < charge.MaximumRangeKilometres * 1000)
            {
                below = middle;
            }
            else
            {
                above = middle;
            }
        }

        double seconds = Trajectory.Simulate(shell, speed, above, 0, Conditions.Calm, _stepSeconds).Seconds;
        Fit fit = new(speed, peakElevation, seconds);
        _fits[(shell, charge.MaximumRangeKilometres)] = fit;
        return fit;
    }

    /// <summary>The elevation that throws furthest, found by ternary search.</summary>
    private double PeakElevation(Shell shell, double muzzleSpeed)
    {
        double low = 20;
        double high = 60;
        while (high - low > 0.2)
        {
            double third = (high - low) / 3;
            if (CalmRange(shell, muzzleSpeed, low + third) < CalmRange(shell, muzzleSpeed, high - third))
            {
                low += third;
            }
            else
            {
                high -= third;
            }
        }

        return (low + high) / 2;
    }

    private double CalmRange(Shell shell, double muzzleSpeed, double elevationDegrees)
    {
        // Calm air sends the shell due north, so the north distance is the range.
        return Trajectory.Simulate(shell, muzzleSpeed, elevationDegrees, 0, Conditions.Calm, _stepSeconds).North;
    }
}
