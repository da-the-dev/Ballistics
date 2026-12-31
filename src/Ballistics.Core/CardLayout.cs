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
/// The worksheet's measurements. It is the left page of the hand book, an A5 sheet, drawn in units from its top left
/// corner. Metres are from its middle, with y upwards.
/// </summary>
public static class CardLayout
{
    public const double Pixel = 0.0003375;
    public const double PageWidthPixels = 900;
    public const double PageHeightPixels = 1273;
    public const double HalfWidth = PageWidthPixels / 2 * Pixel;
    public const double Top = PageHeightPixels / 2 * Pixel;
    public const double Bottom = -Top;

    // A figure's cell, the printed point and the space at each end of a box.
    public const double CellPixels = 46;
    public const double PointPixels = 26;
    public const double EdgePixels = 8;

    private const double LineHalfHeight = 40 * Pixel;

    /// <summary>The boxes in the order of their sums.</summary>
    public static IReadOnlyList<SheetField> Fields { get; } = new[]
    {
        SheetField.Head, SheetField.Range, SheetField.Cross, SheetField.Bearing, SheetField.Elevation,
    };

    /// <summary>A place across the page, from its middle.</summary>
    public static double X(double pixels) => (pixels - (PageWidthPixels / 2)) * Pixel;

    /// <summary>A place down the page, upwards from its middle.</summary>
    public static double Y(double pixels) => ((PageHeightPixels / 2) - pixels) * Pixel;

    /// <summary>Where a box starts.</summary>
    public static double BoxLeftPixels(SheetField field)
    {
        return field switch
        {
            SheetField.Range or SheetField.Bearing => 620,
            SheetField.Elevation => 640,
            SheetField.Cross => 560,
            _ => 590,
        };
    }

    /// <summary>The line a box is on.</summary>
    public static double BoxLinePixels(SheetField field)
    {
        return field switch
        {
            SheetField.Head => 578,
            SheetField.Range => 734,
            SheetField.Cross => 890,
            SheetField.Bearing => 1046,
            _ => 1210,
        };
    }

    public static double BoxWidthPixels(SheetField field)
    {
        BoxShape shape = BoxShape.Of(field);
        double point = shape.Decimals > 0 ? PointPixels : 0;
        return (shape.Cells * CellPixels) + point + (2 * EdgePixels);
    }

    /// <summary>The middle of a figure's cell, 0 being the leftmost.</summary>
    public static double CellPixelsX(SheetField field, int cell)
    {
        double point = cell >= BoxShape.Of(field).Whole ? PointPixels : 0;
        return BoxLeftPixels(field) + EdgePixels + ((cell + 0.5) * CellPixels) + point;
    }

    /// <summary>The height of the line a field is typed on.</summary>
    public static double LineY(SheetField field) => Y(BoxLinePixels(field));

    /// <summary>Where the red pencil bracket beside a step starts and ends.</summary>
    public static (double Top, double Bottom) Bracket(SheetStep step)
    {
        return step switch
        {
            SheetStep.Map => (194, 242),
            SheetStep.Row => (274, 376),
            SheetStep.Wind => (408, 456),
            SheetStep.Head => (486, 616),
            SheetStep.Range => (642, 772),
            SheetStep.Cross => (798, 928),
            SheetStep.Bearing => (954, 1084),
            SheetStep.Elevation => (1114, 1248),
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
