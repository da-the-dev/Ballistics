namespace Ballistics.Core;

/// <summary>A point or direction in the calculator's own space: x right, y up and z away from the reader.</summary>
public readonly record struct Point3(double X, double Y, double Z);

public enum CalculatorControl
{
    None,
    Body,
    Lever,
    Crank,
    ShiftKey,
    ClearTurns,
    ClearResult,
    ResultWindow,
}

/// <summary>What the cursor points at. The lever index only counts for a lever.</summary>
public readonly record struct CalculatorHit(CalculatorControl Control, int Lever);

/// <summary>
/// The calculator's measurements in metres, from the model agreed in Blender, and where its controls are. The base
/// sits at y = 0 and the drum's axis runs left to right.
/// </summary>
public static class CalculatorLayout
{
    /// <summary>The distance between two levers, and between two dials.</summary>
    public const double Pitch = 0.0265;

    public const double UnitsLeverX = 0.140;
    public const double CarriageLeft = UnitsLeverX - ((CrankMachine.ResultDigits + CrankMachine.TurnDigits + 0.55) * Pitch);
    public const double HousingLeft = CarriageLeft + 0.012;
    public const double HousingRight = UnitsLeverX + 0.020;

    public const double DrumRadius = 0.062;
    public const double DrumHeight = 0.086;

    // Angles go up from the reader's side of a drum, in degrees. A lever's pointer and the digit it points at share
    // one angle and one radius, so that they line up from wherever they are seen.
    public const double LeverZeroAngle = 71;
    public const double LeverStep = 8.6;

    private const double LeverDigitOffset = 0.0098;

    // A lever's column runs from the tip of its pointer to the far side of its digit.
    private const double ColumnLeft = -0.0105;
    private const double ColumnRight = 0.016;

    public const double DialHeight = 0.0316;
    public const double DialDepth = -0.0755;
    public const double DialRadius = 0.0205;

    /// <summary>The angle a dial is read at.</summary>
    public const double DialViewAngle = 32;

    public static double LeverX(int lever) => UnitsLeverX - (lever * Pitch);

    public static double ResultDialX(int place) => UnitsLeverX - (place * Pitch);

    public static double TurnDialX(int place) => UnitsLeverX - ((CrankMachine.ResultDigits + 0.55 + place) * Pitch);

    /// <summary>The angle of a lever set to a digit, or of the digit itself.</summary>
    public static double LeverAngle(double digit) => LeverZeroAngle - (digit * LeverStep);

    /// <summary>Where a lever's printed digit is.</summary>
    public static Point3 LeverDigit(int lever, int digit)
    {
        double angle = LeverAngle(digit) * Math.PI / 180;
        const double radius = DrumRadius + 0.0004;
        return new Point3(
            LeverX(lever) + LeverDigitOffset, DrumHeight + (radius * Math.Sin(angle)), -radius * Math.Cos(angle));
    }

    /// <summary>A point on a control, where a click would find it.</summary>
    public static Point3 ControlPoint(CalculatorControl control, int carriage)
    {
        double moved = carriage * Pitch;
        return control switch
        {
            CalculatorControl.Crank => new Point3(HousingRight + 0.048, 0.069, -0.068),
            CalculatorControl.ShiftKey => new Point3(CarriageLeft + 0.012 + moved, 0.012, -0.114),
            CalculatorControl.ClearTurns => new Point3(CarriageLeft - 0.014 + moved, 0.030, -0.074),
            CalculatorControl.ClearResult => new Point3(UnitsLeverX + 0.024 + moved, 0.030, -0.074),
            CalculatorControl.ResultWindow => new Point3(ResultDialX(3) + moved, 0.047, -0.087),
            _ => new Point3(0, DrumHeight, -DrumRadius),
        };
    }

    /// <summary>
    /// Where the carriage is while its key is dragged: between places, and no further than the ends.
    /// </summary>
    /// <param name="start">The place it was in when the key was taken hold of.</param>
    /// <param name="movedPixels">How far the cursor has moved to the right since.</param>
    /// <param name="pixelsPerPlace">How wide one place is on screen.</param>
    public static double DraggedCarriage(int start, double movedPixels, double pixelsPerPlace)
    {
        double place = pixelsPerPlace > 0 ? start + (movedPixels / pixelsPerPlace) : start;
        return Math.Clamp(place, 0, CrankMachine.CarriagePlaces - 1);
    }

    /// <summary>The nearest control along a ray from the reader's eye.</summary>
    public static CalculatorHit Hit(Point3 origin, Point3 direction, int carriage)
    {
        // Small things first. The wing nuts stick out past the windows, and the whole carriage, shifted right, lies in
        // front of the crank's box.
        CalculatorHit nearest = Nearest(origin, direction, KeyBoxes(carriage));
        if (nearest.Control == CalculatorControl.None)
        {
            nearest = Nearest(origin, direction, WindowBoxes(carriage));
        }

        if (nearest.Control == CalculatorControl.None)
        {
            nearest = LeverOrCrank(origin, direction);
        }

        if (nearest.Control != CalculatorControl.None)
        {
            return nearest;
        }

        bool onBody = Entry(
            origin,
            direction,
            new Point3(CarriageLeft - 0.03, -0.03, -0.13),
            new Point3(HousingRight + 0.09, 0.165, 0.09)) != null;
        return new CalculatorHit(onBody ? CalculatorControl.Body : CalculatorControl.None, -1);
    }

    private static CalculatorHit Nearest(
        Point3 origin, Point3 direction, IEnumerable<(CalculatorControl, int, Point3, Point3)> boxes)
    {
        CalculatorHit nearest = new(CalculatorControl.None, -1);
        double closest = double.MaxValue;
        foreach ((CalculatorControl control, int lever, Point3 low, Point3 high) in boxes)
        {
            double? distance = Entry(origin, direction, low, high);
            if (distance < closest)
            {
                closest = distance.Value;
                nearest = new CalculatorHit(control, lever);
            }
        }

        return nearest;
    }

    private static CalculatorHit LeverOrCrank(Point3 origin, Point3 direction)
    {
        // The crank's box reaches as far as its handle does, which goes right round.
        double? crank = Entry(
            origin,
            direction,
            new Point3(HousingRight + 0.008, DrumHeight - 0.09, -0.082),
            new Point3(HousingRight + 0.085, DrumHeight + 0.09, 0.082));
        (int Lever, double Distance)? lever = LeverOnDrum(origin, direction);
        if (lever != null && !(crank < lever.Value.Distance))
        {
            return new CalculatorHit(CalculatorControl.Lever, lever.Value.Lever);
        }

        return new CalculatorHit(crank == null ? CalculatorControl.None : CalculatorControl.Crank, -1);
    }

    // The levers are found where the look meets the drum they are drawn on. A box standing in front of the drum would
    // be seen shifted against it, and a click would land on the next lever.
    private static (int Lever, double Distance)? LeverOnDrum(Point3 origin, Point3 direction)
    {
        const double radius = DrumRadius + 0.001;
        double height = origin.Y - DrumHeight;
        double a = (direction.Y * direction.Y) + (direction.Z * direction.Z);
        double b = 2 * ((height * direction.Y) + (origin.Z * direction.Z));
        double c = (height * height) + (origin.Z * origin.Z) - (radius * radius);
        double discriminant = (b * b) - (4 * a * c);
        if (a <= 0 || discriminant < 0)
        {
            return null;
        }

        double distance = (-b - Math.Sqrt(discriminant)) / (2 * a);
        if (distance <= 0)
        {
            return null;
        }

        double angle = Math.Atan2(height + (distance * direction.Y), -(origin.Z + (distance * direction.Z))) * 180 / Math.PI;
        if (angle > LeverZeroAngle + 9 || angle < LeverAngle(9) - 8)
        {
            return null;
        }

        double x = origin.X + (distance * direction.X);
        for (int lever = 0; lever < CrankMachine.LeverCount; lever++)
        {
            double across = x - LeverX(lever);
            if (across >= ColumnLeft && across < ColumnRight)
            {
                return (lever, distance);
            }
        }

        return null;
    }

    // Thin boxes, so that a look past them at something else isn't caught.
    private static IEnumerable<(CalculatorControl, int, Point3, Point3)> KeyBoxes(int carriage)
    {
        double moved = carriage * Pitch;
        yield return (
            CalculatorControl.ShiftKey,
            -1,
            new Point3(CarriageLeft - 0.002 + moved, -0.004, -0.118),
            new Point3(CarriageLeft + 0.026 + moved, 0.028, -0.108));
        yield return (
            CalculatorControl.ClearTurns,
            -1,
            new Point3(CarriageLeft - 0.022 + moved, 0.012, -0.078),
            new Point3(CarriageLeft - 0.006 + moved, 0.05, -0.070));
        yield return (
            CalculatorControl.ClearResult,
            -1,
            new Point3(UnitsLeverX + 0.016 + moved, 0.012, -0.078),
            new Point3(UnitsLeverX + 0.034 + moved, 0.05, -0.070));
    }

    private static IEnumerable<(CalculatorControl, int, Point3, Point3)> WindowBoxes(int carriage)
    {
        double moved = carriage * Pitch;
        yield return (
            CalculatorControl.ResultWindow,
            -1,
            new Point3(ResultDialX(CrankMachine.ResultDigits - 1) - (Pitch / 2) + moved, 0.028, -0.090),
            new Point3(UnitsLeverX + (Pitch / 2) - 0.002 + moved, 0.066, -0.084));
    }

    /// <summary>How far along the ray it enters the box, or null if it misses.</summary>
    private static double? Entry(Point3 origin, Point3 direction, Point3 low, Point3 high)
    {
        double enters = 0;
        double leaves = double.MaxValue;
        (double Start, double Step, double Low, double High)[] axes =
        {
            (origin.X, direction.X, low.X, high.X),
            (origin.Y, direction.Y, low.Y, high.Y),
            (origin.Z, direction.Z, low.Z, high.Z),
        };
        foreach ((double start, double step, double from, double to) in axes)
        {
            if (Math.Abs(step) < 1e-9)
            {
                if (start < from || start > to)
                {
                    return null;
                }

                continue;
            }

            double first = (from - start) / step;
            double second = (to - start) / step;
            enters = Math.Max(enters, Math.Min(first, second));
            leaves = Math.Min(leaves, Math.Max(first, second));
        }

        return enters <= leaves ? enters : null;
    }
}
