namespace Ballistics.Core;

public enum CardSpot
{
    Outside,
    Card,
    Field,
}

/// <summary>What the cursor points at on the sheet. The field only counts for a box to type in.</summary>
public readonly record struct CardHit(CardSpot Spot, SheetField Field = SheetField.None);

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

    // In drawing pixels, a figure's cell, the printed point and the space at each end of a box.
    public const double CellPixels = 46;
    public const double PointPixels = 26;
    public const double EdgePixels = 8;

    // The book's right page, which holds the clipboard, starts just past the sheet.
    public const double RightPageX = (2 * HalfWidth) + (6 * Pixel);

    private const double LineHalfHeight = 40 * Pixel;

    /// <summary>The boxes in the order of their sums.</summary>
    public static IReadOnlyList<SheetField> Fields { get; } = new[]
    {
        SheetField.Head, SheetField.Range, SheetField.Cross, SheetField.Bearing, SheetField.Elevation,
    };

    /// <summary>A place across the drawing, from the middle of the sheet.</summary>
    public static double X(double pixels) => (pixels - 400) * Pixel;

    /// <summary>A place down the drawing, upwards from the middle of the sheet.</summary>
    public static double Y(double pixels) => (880 - pixels) * Pixel;

    /// <summary>Where a box starts, in drawing pixels.</summary>
    public static double BoxLeftPixels(SheetField field)
    {
        return field switch
        {
            SheetField.Head => 358,
            SheetField.Range => 460,
            SheetField.Cross => 440,
            SheetField.Bearing => 500,
            _ => 358,
        };
    }

    /// <summary>The line a box is on, in drawing pixels.</summary>
    public static double BoxLinePixels(SheetField field)
    {
        return field switch
        {
            SheetField.Head => 870,
            SheetField.Range => 1032,
            SheetField.Cross => 1194,
            SheetField.Bearing => 1356,
            _ => 1642,
        };
    }

    public static double BoxWidthPixels(SheetField field)
    {
        BoxShape shape = BoxShape.Of(field);
        double point = shape.Decimals > 0 ? PointPixels : 0;
        return (shape.Cells * CellPixels) + point + (2 * EdgePixels);
    }

    /// <summary>The middle of a figure's cell, 0 being the leftmost, in drawing pixels.</summary>
    public static double CellPixelsX(SheetField field, int cell)
    {
        double point = cell >= BoxShape.Of(field).Whole ? PointPixels : 0;
        return BoxLeftPixels(field) + EdgePixels + ((cell + 0.5) * CellPixels) + point;
    }

    /// <summary>The height of the line a field is typed on.</summary>
    public static double LineY(SheetField field) => Y(BoxLinePixels(field));

    /// <summary>Where the red pencil bracket beside a step starts and ends, in drawing pixels.</summary>
    public static (double Top, double Bottom) Bracket(SheetStep step)
    {
        return step switch
        {
            SheetStep.Map => (234, 344),
            SheetStep.Row => (394, 570),
            SheetStep.Wind => (620, 730),
            SheetStep.Head => (780, 892),
            SheetStep.Range => (942, 1054),
            SheetStep.Cross => (1104, 1216),
            SheetStep.Bearing => (1266, 1430),
            SheetStep.Elevation => (1474, 1668),
            _ => (0, 0),
        };
    }

    public static CardHit Hit(double x, double y)
    {
        if (Math.Abs(x) > HalfWidth || y > Top || y < Bottom)
        {
            return new CardHit(CardSpot.Outside);
        }

        foreach (SheetField field in Fields)
        {
            if (Math.Abs(y - LineY(field)) <= LineHalfHeight)
            {
                return new CardHit(CardSpot.Field, field);
            }
        }

        return new CardHit(CardSpot.Card);
    }
}
