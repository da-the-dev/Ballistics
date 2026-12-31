namespace Ballistics.Core;

/// <summary>
/// The crank taken round by circling the cursor about its hub. Clockwise is forwards. Screen places are in pixels
/// with y upwards.
/// </summary>
public sealed class CrankTurn
{
    // Let go this far round and the turn is as good as made.
    private const double NearlyRound = 0.8;

    // Nearer the hub than this, a small movement would be a large angle.
    private const double DeadRadius = 8;

    private readonly double _hubX;
    private readonly double _hubY;
    private double? _angle;
    private double _turns;
    private int _counted;

    public CrankTurn(double hubX, double hubY, double cursorX, double cursorY)
    {
        _hubX = hubX;
        _hubY = hubY;
        _angle = AngleTo(cursorX, cursorY);
    }

    /// <summary>How far round it has been taken, in turns, whole ones included.</summary>
    public double Turns => _turns;

    /// <summary>True once a whole turn has been made, either way.</summary>
    public bool HasTurned { get; private set; }

    /// <summary>The cursor moved here.</summary>
    /// <returns>The whole turns this completed, negative for backwards.</returns>
    public int Move(double cursorX, double cursorY)
    {
        double? angle = AngleTo(cursorX, cursorY);
        if (angle == null)
        {
            return 0;
        }

        if (_angle != null)
        {
            // The short way round. Angles grow anticlockwise, which is backwards.
            double moved = Math.IEEERemainder(angle.Value - _angle.Value, 2 * Math.PI);
            _turns -= moved / (2 * Math.PI);
        }

        _angle = angle;
        // A hair over, so that a circle drawn exactly closed counts.
        return Count((int)Math.Truncate(_turns + (Math.Sign(_turns) * 1e-6)));
    }

    /// <summary>The button came up.</summary>
    /// <returns>A last turn, if the crank was nearly round.</returns>
    public int Release()
    {
        double over = _turns - _counted;
        return Math.Abs(over) >= NearlyRound ? Count(_counted + Math.Sign(over)) : 0;
    }

    private int Count(int whole)
    {
        int more = whole - _counted;
        _counted = whole;
        HasTurned |= more != 0;
        return more;
    }

    private double? AngleTo(double x, double y)
    {
        double across = x - _hubX;
        double up = y - _hubY;
        return Math.Sqrt((across * across) + (up * up)) < DeadRadius ? null : Math.Atan2(up, across);
    }
}
