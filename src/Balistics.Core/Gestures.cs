namespace Balistics.Core;

/// <summary>
/// Turns one swipe of a trackpad or one notch of a wheel into one step. Both send a stream of small scrolls, and
/// taking each for a step runs a lever or the crank away.
/// </summary>
public sealed class ScrollGate
{
    /// <summary>The pause that ends one scroll and starts the next.</summary>
    public const double QuietSeconds = 0.15;

    private double _last = double.NegativeInfinity;

    /// <summary>Call for every frame that has a scroll. True if it starts a new one.</summary>
    public bool Starts(double now)
    {
        bool isNew = now - _last >= QuietSeconds;
        _last = now;
        return isNew;
    }
}

/// <summary>Turning the crank by drawing circles around it with the mouse.</summary>
public static class CrankGesture
{
    /// <summary>Closer to the middle than this, a small movement is a big angle, so it doesn't count.</summary>
    public const double SmallestCircle = 0.018;

    // A jump this large between two frames can't be told from a jump the other way round.
    private const double LargestStepDegrees = 90;

    /// <summary>
    /// How much of a turn a movement is. Clockwise on screen goes forwards, which is a falling angle.
    /// </summary>
    /// <param name="fromDegrees">The cursor's angle around the hub on the last frame.</param>
    /// <param name="toDegrees">Its angle now.</param>
    /// <param name="radius">Its distance from the hub, as a share of the screen's height.</param>
    public static double Turns(double fromDegrees, double toDegrees, double radius)
    {
        double moved = Math.IEEERemainder(toDegrees - fromDegrees, 360);
        if (radius < SmallestCircle || Math.Abs(moved) > LargestStepDegrees)
        {
            return 0;
        }

        return -moved / 360;
    }
}
