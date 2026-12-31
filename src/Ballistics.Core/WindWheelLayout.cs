namespace Ballistics.Core;

public enum WheelSpot
{
    Outside,
    Dial,
    Windows,
}

/// <summary>The wind wheel's measurements in metres, with x and y from its middle.</summary>
public static class WindWheelLayout
{
    public const double Radius = 0.13;
    public const double WindowHalfWidth = 0.41 * Radius;
    public const double WindowHalfHeight = 0.12 * Radius;
    public const double HeadWindowY = 0.29 * Radius;
    public const double CrossWindowY = -0.29 * Radius;

    public static WheelSpot Hit(double x, double y)
    {
        bool isInWindow = Math.Abs(x) <= WindowHalfWidth &&
            (Math.Abs(y - HeadWindowY) <= WindowHalfHeight || Math.Abs(y - CrossWindowY) <= WindowHalfHeight);
        if (isInWindow)
        {
            return WheelSpot.Windows;
        }

        return (x * x) + (y * y) <= Radius * Radius ? WheelSpot.Dial : WheelSpot.Outside;
    }

    /// <summary>The compass bearing of a point from the middle, up being north, to the nearest half degree.</summary>
    public static double BearingAt(double x, double y)
    {
        double degrees = Math.Atan2(x, y) * 180 / Math.PI;
        return Bearing.Normalize(Math.Round(degrees * 2) / 2);
    }
}
