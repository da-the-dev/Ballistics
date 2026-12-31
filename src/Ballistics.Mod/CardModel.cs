using System.Globalization;
using Ballistics.Core;
using Il2CppTMPro;
using UnityEngine;

namespace Ballistics.Mod;

/// <summary>
/// The fire mission worksheet, shown beside the calculator: the numbers looked up, the sums in the order to work them,
/// and somewhere to write each answer. Places are in <see cref="CardLayout"/>'s drawing pixels.
/// </summary>
internal sealed class CardModel
{
    private static readonly Color Paper = new(0.80f, 0.75f, 0.63f);
    private static readonly Color Window = new(0.86f, 0.83f, 0.74f);
    private static readonly Color Print = new(0.10f, 0.09f, 0.08f);
    private static readonly Color Pencil = new(0.10f, 0.13f, 0.34f);
    private static readonly Color RedPencil = new(0.62f, 0.12f, 0.08f);
    private static readonly Color Faint = new(0.34f, 0.29f, 0.21f);
    private static readonly Color Leather = new(0.22f, 0.07f, 0.05f);
    private static readonly Color Hover = new(0.93f, 0.68f, 0.18f);

    /// <summary>One box to type in: a cell for each figure, and its two frames.</summary>
    private sealed class Box
    {
        public TextMeshPro[] Figures { get; init; } = Array.Empty<TextMeshPro>();

        public GameObject[] Blanks { get; init; } = Array.Empty<GameObject>();

        public GameObject Typing { get; init; } = null!;

        public GameObject Under { get; init; } = null!;
    }

    private const float Left = 58;
    private const float Heading = 34;
    private const float Value = 46;

    private readonly Shapes _shapes;
    private readonly TMP_FontAsset? _handwriting;
    private readonly TextMeshPro _shell;
    private readonly TextMeshPro _charge;
    private readonly TextMeshPro _mapRange;
    private readonly TextMeshPro _mapBearing;
    private readonly TextMeshPro _row;
    private readonly TextMeshPro _rowElevation;
    private readonly TextMeshPro _gap;
    private readonly TextMeshPro _tableHead;
    private readonly TextMeshPro _tableCross;
    private readonly TextMeshPro _headTimes;
    private readonly TextMeshPro _crossTimes;
    private readonly TextMeshPro _headSum;
    private readonly TextMeshPro _rangeSum;
    private readonly TextMeshPro _crossSum;
    private readonly TextMeshPro _crossSide;
    private readonly TextMeshPro _bearingSum;
    private readonly TextMeshPro _earth;
    private readonly TextMeshPro _elevationSum;
    // The strokes through what a windless day leaves out.
    private readonly List<GameObject> _struck = new();
    private readonly Dictionary<SheetField, Box> _boxes = new();
    private readonly Dictionary<SheetStep, GameObject> _brackets = new();

    public CardModel(Transform parent, Shapes shapes)
    {
        _shapes = shapes;
        _handwriting = Shapes.FindFont("HandWritingbd SDF");
        Root = Shapes.Child("Card", parent);
        const float half = (float)CardLayout.HalfWidth;
        // The book's cover, and the right page under the clipboard.
        float cover = 20 * (float)CardLayout.Pixel;
        float right = (float)CardLayout.RightPageX;
        shapes.Box(
            "Cover",
            Root,
            Leather,
            new Vector3(-half - cover, (float)CardLayout.Bottom - cover, 0.012f),
            new Vector3(right + half + cover, (float)CardLayout.Top + cover, 0.014f));
        shapes.Box(
            "Right page",
            Root,
            shapes.Paper(Paper),
            new Vector3(right - half, (float)CardLayout.Bottom, 0.010f),
            new Vector3(right + half, (float)CardLayout.Top, 0.012f));
        shapes.Box(
            "Paper",
            Root,
            shapes.Paper(Paper),
            new Vector3(-half, (float)CardLayout.Bottom, 0),
            new Vector3(half, (float)CardLayout.Top, 0.0008f));

        TextMeshPro title = shapes.Label("Title", Root, Print, "FIRE MISSION", Size(52));
        title.transform.localPosition = At(400, 112);
        Rule(158, 5);
        Printed("SHELL", Left, 204, Heading);
        _shell = Written(198, 204);
        Printed("CHARGE", 348, 204, Heading);
        _charge = Written(508, 204);

        Section("A", "MAP  (click a map line)", 260);
        Printed("RANGE", Left, 322, Heading);
        _mapRange = Written(188, 322);
        Printed("BEARING", 420, 322, Heading);
        _mapBearing = Written(598, 322);

        Section("B", "BOOK  (click the row)", 420);
        Printed("ROW", Left, 482, Heading);
        _row = Written(136, 482);
        Printed("ELEV", 308, 482, Heading);
        _rowElevation = Written(402, 482);
        Printed("GAP", 558, 482, Heading);
        _gap = Written(638, 482);
        Printed("HEAD", Left, 548, Heading);
        _tableHead = Written(168, 548);
        Printed("CROSS", 408, 548, Heading);
        _tableCross = Written(538, 548);

        Section("C", "WIND  (click the wheel)", 646);
        Printed("HEAD TIMES", Left, 708, 30);
        _headTimes = Written(292, 708);
        Printed("CROSS TIMES", 408, 708, 30);
        _crossTimes = Written(652, 708);

        Section("1", "HEAD: metres of range", 806);
        _headSum = Written(Left, 870);
        AddBox(SheetField.Head);
        Printed("m", 528, 870, Heading);

        Section("2", "NEW RANGE, km", 968);
        _rangeSum = Written(Left, 1032, 40);
        AddBox(SheetField.Range);

        Section("3", "CROSS: degrees to turn", 1130);
        _crossSum = Written(Left, 1194);
        AddBox(SheetField.Cross);
        _crossSide = Printed("", 630, 1194, 30);

        Section("4", "NEW BEARING", 1292);
        _bearingSum = Written(Left, 1356, 34);
        AddBox(SheetField.Bearing);
        _earth = Written(Left, 1414, 28);
        _earth.color = Print;

        Section("5", "ELEVATION, on the machine", 1500);
        _elevationSum = Written(Left, 1564, 40);
        Printed("ELEVATION", Left, 1642, 38);
        AddBox(SheetField.Elevation);

        foreach (SheetStep step in Enum.GetValues<SheetStep>())
        {
            if (step != SheetStep.Done)
            {
                _brackets[step] = AddBracket(step);
            }
        }

        Strike(64, 700, 708);
        Strike(64, 510, 870);
        Strike(64, 530, 1194);
    }

    public Transform Root { get; }

    public void Show(HandCard card, Conditions weather, SheetEntry entry, SheetField hovered)
    {
        Set(_shell, card.ShellText);
        Set(_charge, card.ChargeText);
        Set(_mapRange, Number(card.Measured?.RangeKilometres, "0.00", " km"));
        Set(_mapBearing, Number(card.Measured?.BearingDegrees, "0.0"));
        Set(_row, Number(card.RowKilometres, "0", " km"));
        Set(_rowElevation, card.RowText);
        Set(_gap, card.GapText);
        Set(_tableHead, Number(card.HeadMetres, "0", " m"));
        Set(_tableCross, Number(card.CrossDegrees, "0.00", "\u00b0"));
        Set(_headTimes, Number(card.HeadTimes, "0.0"));
        Set(_crossTimes, Number(card.CrossTimes == null ? null : Math.Abs(card.CrossTimes.Value), "0.0"));
        Set(_headSum, WorksheetText.Head(card));
        Set(_rangeSum, WorksheetText.Range(card));
        Set(_crossSum, WorksheetText.Cross(card));
        Set(_crossSide, WorksheetText.CrossSide(card));
        Set(_bearingSum, WorksheetText.NewBearing(card, weather));
        Set(_earth, WorksheetText.EarthNote(card, weather));
        Set(_elevationSum, WorksheetText.Elevation(card));

        foreach ((SheetField field, Box box) in _boxes)
        {
            bool isTyping = entry.Field == field;
            string cells = isTyping ? entry.Cells : BoxShape.Of(field).Fill(Written(card, field));
            for (int cell = 0; cell < box.Figures.Length; cell++)
            {
                Set(box.Figures[cell], cells[cell] == ' ' ? "" : cells[cell].ToString());
                box.Blanks[cell].SetActive(cells[cell] == ' ');
            }

            box.Typing.SetActive(isTyping);
            box.Under.SetActive(!isTyping && hovered == field);
        }

        SheetStep next = WorksheetText.NextStep(card, weather);
        foreach ((SheetStep step, GameObject bracket) in _brackets)
        {
            bracket.SetActive(step == next);
        }

        bool isWindless = weather.WindMetresPerSecond == 0;
        foreach (GameObject stroke in _struck)
        {
            stroke.SetActive(isWindless);
        }
    }

    private static double? Written(HandCard card, SheetField field)
    {
        return field switch
        {
            SheetField.Head => card.HeadAnswer,
            SheetField.Range => card.NewRange,
            SheetField.Cross => card.CrossAnswer,
            SheetField.Bearing => card.NewBearing,
            _ => card.Elevation,
        };
    }

    private static string Number(double? value, string format, string unit = "")
    {
        return value == null ? "" : value.Value.ToString(format, CultureInfo.InvariantCulture) + unit;
    }

    // Setting the same text again would rebuild its letters every frame.
    private static void Set(TextMeshPro label, string text)
    {
        if (label.text != text)
        {
            label.text = text;
        }
    }

    private static float Size(float pixels) => pixels * (float)CardLayout.Pixel;

    private static Vector3 At(float x, float y, float depth = -0.0004f)
    {
        return new Vector3((float)CardLayout.X(x), (float)CardLayout.Y(y), depth);
    }

    private TextMeshPro Printed(string text, float x, float y, float size)
    {
        TextMeshPro label = _shapes.Label(text, Root, Print, text, Size(size), fromLeft: true);
        label.transform.localPosition = At(x, y);
        return label;
    }

    private TextMeshPro Written(float x, float y, float size = Value)
    {
        TextMeshPro label = _shapes.Label("Entry", Root, Pencil, "", Size(size), _handwriting, fromLeft: true);
        label.transform.localPosition = At(x, y);
        return label;
    }

    // A ruled line, then the step's letter or number on a red tab, which reads in the bunker's poor light.
    private void Section(string mark, string words, float y)
    {
        Rule(y - 34, 2);
        Fill(RedPencil, Left - 4, y - 24, Left + 36, y + 24, -0.0003f);
        TextMeshPro letter = _shapes.Label(mark, Root, Paper, mark, Size(40));
        letter.transform.localPosition = At(Left + 16, y, -0.0008f);
        Printed(words, 116, y, Heading);
    }

    private void AddBox(SheetField field)
    {
        float left = (float)CardLayout.BoxLeftPixels(field);
        float right = left + (float)CardLayout.BoxWidthPixels(field);
        float y = (float)CardLayout.BoxLinePixels(field);
        GameObject typing = Shapes.Child("Typing", Root).gameObject;
        _shapes.Box("Red", typing.transform, RedPencil, At(left - 7, y + 41, -0.00018f), At(right + 7, y - 41, 0));
        GameObject under = Shapes.Child("Under the cursor", Root).gameObject;
        _shapes.Box("Gold", under.transform, Hover, At(left - 7, y + 41, -0.00016f), At(right + 7, y - 41, 0));
        Fill(Faint, left - 3, y - 37, right + 3, y + 37, -0.0002f);
        Fill(Window, left, y - 34, right, y + 34, -0.0003f);

        BoxShape shape = BoxShape.Of(field);
        TextMeshPro[] figures = new TextMeshPro[shape.Cells];
        GameObject[] blanks = new GameObject[shape.Cells];
        for (int cell = 0; cell < shape.Cells; cell++)
        {
            float x = (float)CardLayout.CellPixelsX(field, cell);
            figures[cell] = _shapes.Label("Figure", Root, Print, "", Size(48), _handwriting);
            // The handwriting sits high in its line.
            figures[cell].transform.localPosition = At(x, y + 9, -0.0008f);
            blanks[cell] = _shapes.Box("Blank", Root, Faint, At(x - 15, y + 24, -0.0006f), At(x + 15, y + 20, -0.0003f));
        }

        if (shape.Decimals > 0)
        {
            float point = (float)(CardLayout.CellPixelsX(field, shape.Whole) - (CardLayout.CellPixels / 2) - (CardLayout.PointPixels / 2));
            Fill(Print, point - 4, y + 16, point + 4, y + 24, -0.0006f);
        }

        _boxes[field] = new Box { Figures = figures, Blanks = blanks, Typing = typing, Under = under };
    }

    // A red pencil bracket in the margin beside the thing to do next.
    private GameObject AddBracket(SheetStep step)
    {
        (double top, double bottom) = CardLayout.Bracket(step);
        Transform bracket = Shapes.Child("Next", Root);
        _shapes.Box("Stroke", bracket, RedPencil, At(32, (float)bottom, -0.0008f), At(42, (float)top, -0.0004f));
        _shapes.Box("Top", bracket, RedPencil, At(32, (float)top + 10, -0.0008f), At(52, (float)top, -0.0004f));
        _shapes.Box("Foot", bracket, RedPencil, At(32, (float)bottom, -0.0008f), At(52, (float)bottom - 10, -0.0004f));
        return bracket.gameObject;
    }

    private void Fill(Color colour, float left, float top, float right, float bottom, float depth)
    {
        _shapes.Box("Box", Root, colour, At(left, bottom, depth), At(right, top, 0));
    }

    private void Rule(float y, float thickness)
    {
        Fill(Print, Left - 6, y - (thickness / 2), 742, y + (thickness / 2), -0.0002f);
    }

    private void Strike(float left, float right, float y)
    {
        _struck.Add(_shapes.Box("Struck", Root, Print, At(left, y + 3, -0.0006f), At(right, y - 3, -0.0004f)));
    }
}
