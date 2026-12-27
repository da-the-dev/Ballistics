namespace Ballistics.Core;

/// <summary>The game has no weather, so each mission gets its own wind, the same every time it is played.</summary>
public static class MissionWind
{
    public const double LightestMetresPerSecond = 2;
    public const double StrongestMetresPerSecond = 10;

    public static (double MetresPerSecond, double FromDegrees) For(string missionName)
    {
        // FNV-1a. string.GetHashCode gives a different answer on every launch.
        uint hash = 2166136261;
        foreach (char letter in missionName)
        {
            hash = unchecked((hash ^ letter) * 16777619);
        }

        double speeds = StrongestMetresPerSecond - LightestMetresPerSecond + 1;
        double speed = LightestMetresPerSecond + (hash % (uint)speeds);
        double from = (hash >> 8) % 360;
        return (speed, from);
    }
}
