namespace Ballistics.Core;

public enum CardSpot
{
    Outside,
    Card,
    RangeWheel,
    BearingWheel,
    Field,
}

/// <summary>
/// What the cursor points at on the card. The wheel index only counts for a wheel, and the field for a line to type on.
/// </summary>
public readonly record struct CardHit(CardSpot Spot, int Wheel, SheetField Field = SheetField.None);

/// <summary>
/// The worksheet's measurements in metres, with x and y from its middle. It was drawn over a screenshot, so places are
/// given in that picture's pixels.
/// </summary>
public static class CardLayout
{
    public const double Pixel = 0.0003375;
    public const double HalfWidth = 372 * Pixel;
    public const double Top = 820 * Pixel;
    public const double Bottom = -820 * Pixel;
    public const double WheelWidth = 62 * Pixel;
    public const double WheelHeight = 76 * Pixel;

    private const double LineHalfHeight = 40 * Pixel;

    // Range reads 00.00 and bearing 000.0, so the decimal point falls in a different gap.
    private static readonly double[] RangeWheels = { X(471), X(539), X(641), X(709) };
    private static readonly double[] BearingWheels = { X(471), X(539), X(607), X(709) };

    public static double RangeWheelY => Y(1032);

    public static double BearingWheelY => Y(1356);

    /// <summary>A place across the drawing, from the middle of the sheet.</summary>
    public static double X(double pixels) => (pixels - 400) * Pixel;

    /// <summary>A place down the drawing, upwards from the middle of the sheet.</summary>
    public static double Y(double pixels) => (880 - pixels) * Pixel;

    public static double RangeWheelX(int wheel) => RangeWheels[wheel];

    public static double BearingWheelX(int wheel) => BearingWheels[wheel];

    /// <summary>The height of the line a field is typed on.</summary>
    public static double LineY(SheetField field)
    {
        return field switch
        {
            SheetField.Head => Y(870),
            SheetField.Range => RangeWheelY,
            SheetField.Cross => Y(1194),
            _ => BearingWheelY,
        };
    }

    public static CardHit Hit(double x, double y)
    {
        for (int wheel = 0; wheel < HandCard.WheelCount; wheel++)
        {
            if (OnWheel(x, y, RangeWheelX(wheel), RangeWheelY))
            {
                return new CardHit(CardSpot.RangeWheel, wheel);
            }

            if (OnWheel(x, y, BearingWheelX(wheel), BearingWheelY))
            {
                return new CardHit(CardSpot.BearingWheel, wheel);
            }
        }

        if (Math.Abs(x) > HalfWidth || y > Top || y < Bottom)
        {
            return new CardHit(CardSpot.Outside, -1);
        }

        foreach (SheetField field in new[] { SheetField.Head, SheetField.Range, SheetField.Cross, SheetField.Bearing })
        {
            if (Math.Abs(y - LineY(field)) <= LineHalfHeight)
            {
                return new CardHit(CardSpot.Field, -1, field);
            }
        }

        return new CardHit(CardSpot.Card, -1);
    }

    private static bool OnWheel(double x, double y, double wheelX, double wheelY)
    {
        return Math.Abs(x - wheelX) <= WheelWidth / 2 && Math.Abs(y - wheelY) <= WheelHeight / 2;
    }
}
