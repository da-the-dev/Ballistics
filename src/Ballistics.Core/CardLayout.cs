namespace Ballistics.Core;

public enum CardSpot
{
    Outside,
    Card,
    RangeWheel,
    BearingWheel,
}

/// <summary>What the cursor points at on the card. The wheel index only counts for a wheel.</summary>
public readonly record struct CardHit(CardSpot Spot, int Wheel);

/// <summary>The hand-written card's measurements in metres, with x and y from its middle.</summary>
public static class CardLayout
{
    public const double HalfWidth = 0.066;
    public const double Top = 0.132;
    public const double Bottom = -0.128;
    public const double RangeWheelY = -0.022;
    public const double BearingWheelY = -0.070;
    public const double WheelWidth = 0.022;
    public const double WheelHeight = 0.022;

    // Range reads 00.00 and bearing 000.0, so the decimal point falls in a different gap.
    private static readonly double[] RangeWheels = { -0.042, -0.018, 0.014, 0.038 };
    private static readonly double[] BearingWheels = { -0.042, -0.018, 0.006, 0.038 };

    public static double RangeWheelX(int wheel) => RangeWheels[wheel];

    public static double BearingWheelX(int wheel) => BearingWheels[wheel];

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

        bool onCard = Math.Abs(x) <= HalfWidth && y <= Top && y >= Bottom;
        return new CardHit(onCard ? CardSpot.Card : CardSpot.Outside, -1);
    }

    private static bool OnWheel(double x, double y, double wheelX, double wheelY)
    {
        return Math.Abs(x - wheelX) <= WheelWidth / 2 && Math.Abs(y - wheelY) <= WheelHeight / 2;
    }
}
