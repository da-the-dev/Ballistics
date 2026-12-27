namespace Ballistics.Core;

/// <summary>
/// The base game's powder charges. Each one adds 5 km of range, up to charge 6 at 30 km. Every shell shares these
/// numbers; they were read from the game's own shell data.
/// </summary>
public static class PowderCharge
{
    public const int Highest = 6;
    public const double KilometresPerCharge = 5.0;

    private const double GameShellSpeed = 0.7; // km/s at charge 6
    private const double SlowestShare = 0.3; // charge 1 flies at this share of charge 6

    /// <summary>Returns the smallest charge that reaches the range, or null if no charge does.</summary>
    public static int? SmallestForRange(double rangeKilometres)
    {
        if (!double.IsFinite(rangeKilometres) || rangeKilometres <= 0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(rangeKilometres), rangeKilometres, "Range must be a positive number.");
        }

        double charge = Math.Ceiling(rangeKilometres / KilometresPerCharge);
        if (charge > Highest)
        {
            return null;
        }

        return (int)charge;
    }

    /// <summary>The base game's range band and shell speed for a charge.</summary>
    public static ChargeSpec Spec(int charge)
    {
        if (charge < 1 || charge > Highest)
        {
            throw new ArgumentOutOfRangeException(nameof(charge), charge, "Charge must be between 1 and 6.");
        }

        // The game eases between the slowest and fastest charge with a smoothstep curve.
        double position = (charge - 1) / (double)(Highest - 1);
        double eased = position * position * (3 - (2 * position));
        double speed = GameShellSpeed * (SlowestShare + ((1 - SlowestShare) * eased));
        return new ChargeSpec(charge * KilometresPerCharge, speed);
    }
}
