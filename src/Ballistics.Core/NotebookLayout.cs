namespace Ballistics.Core;

public enum NotebookSpot
{
    Outside,
    LeftPage,
    RightPage,
    Tab,
}

/// <summary>What the reader is doing with a pressed cursor.</summary>
public enum NotebookGesture
{
    Undecided,
    TurnPage,
    SelectLines,
}

/// <summary>What the cursor points at. The tab index only counts for a tab.</summary>
public readonly record struct NotebookHit(NotebookSpot Spot, int TabIndex);

/// <summary>
/// The notebook's measurements, in metres as held in front of the camera, from the model agreed in Blender.
/// The spine is at x = 0, x grows to the right and y grows upwards from the middle of the page.
/// </summary>
public static class NotebookLayout
{
    public const double PageWidth = 0.245;
    public const double PageHeight = 0.335;
    public const double CoverMargin = 0.007;
    public const double TabWidth = 0.021;
    public const double Margin = 0.013;
    private const double TabMargin = 0.006;

    public static double TabHeight(int tabCount) => (PageHeight - (2 * TabMargin)) / tabCount;

    /// <summary>The middle of a tab. The notes are at the top.</summary>
    public static double TabY(int index, int tabCount)
    {
        return (PageHeight / 2) - TabMargin - (TabHeight(tabCount) * (index + 0.5));
    }

    /// <param name="tabsOnLeft">How many tabs the reader has already leafed past.</param>
    public static NotebookHit HitOpenBook(double x, double y, int tabCount, int tabsOnLeft)
    {
        double side = Math.Abs(x);
        if (side > PageWidth && side <= PageWidth + TabWidth)
        {
            double fromTop = (PageHeight / 2) - TabMargin - y;
            int index = (int)Math.Floor(fromTop / TabHeight(tabCount));
            bool isOnThisSide = (x < 0) == (index < tabsOnLeft);
            if (index >= 0 && index < tabCount && isOnThisSide)
            {
                return new NotebookHit(NotebookSpot.Tab, index);
            }
        }

        if (side > PageWidth + CoverMargin || Math.Abs(y) > (PageHeight / 2) + CoverMargin)
        {
            return new NotebookHit(NotebookSpot.Outside, -1);
        }

        return new NotebookHit(x < 0 ? NotebookSpot.LeftPage : NotebookSpot.RightPage, -1);
    }

    /// <summary>The closed book is the right-hand half, moved so that its middle is at x = 0.</summary>
    public static bool HitsClosedBook(double x, double y)
    {
        return Math.Abs(x) <= (PageWidth / 2) + TabWidth && Math.Abs(y) <= (PageHeight / 2) + CoverMargin;
    }

    /// <summary>Sideways turns the page and up or down selects lines. A press that hardly moves is a tap.</summary>
    public static NotebookGesture GestureOf(double movedX, double movedY)
    {
        const double smallest = 0.008;
        if (Math.Max(Math.Abs(movedX), Math.Abs(movedY)) < smallest)
        {
            return NotebookGesture.Undecided;
        }

        return Math.Abs(movedX) > Math.Abs(movedY) ? NotebookGesture.TurnPage : NotebookGesture.SelectLines;
    }

    /// <summary>The height of the middle of a line of text.</summary>
    public static double LineY(string text, int line)
    {
        return (PageHeight / 2) - Margin - (LetterSize(text) * 0.5) - (LinePitch(text) * line);
    }

    /// <summary>The line the cursor is on, or -1 above or below the text.</summary>
    public static int LineUnder(string text, double y)
    {
        int line = LineAt(text, y);
        return Math.Abs(LineY(text, line) - y) <= LinePitch(text) / 2 ? line : -1;
    }

    /// <summary>The line at this height, or the nearest one above or below the text.</summary>
    public static int LineAt(string text, double y)
    {
        ArgumentNullException.ThrowIfNull(text);
        int line = (int)Math.Round((LineY(text, 0) - y) / LinePitch(text));
        return Math.Clamp(line, 0, text.Split('\n').Length - 1);
    }

    /// <summary>The angle of a page held at this x: 0 lies on the right and 180 on the left.</summary>
    public static double DraggedPageAngle(double x)
    {
        return Math.Acos(Math.Clamp(x / PageWidth, -1, 1)) * 180 / Math.PI;
    }

    /// <summary>The size of a letter that makes the text fill the page without running over.</summary>
    public static double LetterSize(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        const double letterWidth = 0.6;
        const double largest = 0.0086;
        int longest = text.Split('\n').Max(line => line.Length);
        return Math.Min(largest, (PageWidth - (2 * Margin)) / (longest * letterWidth));
    }

    public static double LinePitch(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        const double loosest = 0.0158;
        return Math.Min(loosest, (PageHeight - (1.7 * Margin)) / text.Split('\n').Length);
    }
}
