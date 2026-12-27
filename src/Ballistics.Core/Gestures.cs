namespace Ballistics.Core;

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
