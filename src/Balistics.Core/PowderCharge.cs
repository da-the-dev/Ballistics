namespace Balistics.Core;

/// <summary>
/// The base game's charge rule: each charge adds 5 km of range, up to charge 6 at 30 km.
/// Unconfirmed. It comes from gamesref.com, and milestone M1 checks it against the game.
/// </summary>
public static class PowderCharge
{
    public const int Highest = 6;
    public const double KilometresPerCharge = 5.0;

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
}
