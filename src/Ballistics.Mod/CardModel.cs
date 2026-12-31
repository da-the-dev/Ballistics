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
    private readonly TextMeshPro _headAnswer;
    private readonly TextMeshPro _rangeSum;
    private readonly TextMeshPro _crossSum;
    private readonly TextMeshPro _crossAnswer;
    private readonly TextMeshPro _crossSide;
    private readonly TextMeshPro _bearingSum;
    private readonly TextMeshPro _earth;
    private readonly TextMeshPro _elevationSum;
    private readonly TextMeshPro _elevation;
    private readonly TextMeshPro[] _rangeWheels = new TextMeshPro[HandCard.WheelCount];
    private readonly TextMeshPro[] _bearingWheels = new TextMeshPro[HandCard.WheelCount];
    // The strokes through what a windless day leaves out.
    private readonly List<GameObject> _struck = new();
    private readonly Dictionary<SheetField, GameObject> _frames = new();
    private readonly GameObject _wheelCover;
    private readonly TextMeshPro _wheelEntry;

    public CardModel(Transform parent, Shapes shapes)
    {
        _shapes = shapes;
        _handwriting = Shapes.FindFont("HandWritingbd SDF");
        Root = Shapes.Child("Card", parent);
        const float half = (float)CardLayout.HalfWidth;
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

        Section("A", "MAP  (click the map line)", 260);
        Printed("RANGE", Left, 322, Heading);
        _mapRange = Written(188, 322);
        Printed("BEARING", 420, 322, Heading);
        _mapBearing = Written(598, 322);

        Section("B", "BOOK  (click the row)", 420);
        Printed("ROW", Left, 482, Heading);
        _row = Written(136, 482);
        Printed("ELEV", 314, 482, Heading);
        _rowElevation = Written(414, 482);
        Printed("GAP", 562, 482, Heading);
        _gap = Written(650, 482);
        Printed("HEAD", Left, 548, Heading);
        _tableHead = Written(168, 548);
        Printed("CROSS", 408, 548, Heading);
        _tableCross = Written(538, 548);

        Section("C", "WIND  (from the wheel)", 646);
        Printed("HEAD TIMES", Left, 708, 30);
        _headTimes = Written(292, 708);
        Printed("CROSS TIMES", 408, 708, 30);
        _crossTimes = Written(652, 708);

        Section("1", "HEAD: metres of range", 806);
        _headSum = Written(Left, 870);
        _headAnswer = Answer(SheetField.Head, 358, 870, 150);
        Printed("m", 528, 870, Heading);

        Section("2", "NEW RANGE, km", 968);
        _rangeSum = Written(Left, 1032, 40);

        Section("3", "CROSS: degrees to turn", 1130);
        _crossSum = Written(Left, 1194);
        _crossAnswer = Answer(SheetField.Cross, 368, 1194, 150);
        _crossSide = Printed("", 532, 1194, Heading);

        Section("4", "NEW BEARING", 1292);
        _bearingSum = Written(Left, 1356, 34);
        _earth = Written(Left, 1414, 28);
        _earth.color = Faint;

        Section("5", "ELEVATION, on the machine", 1500);
        _elevationSum = Written(Left, 1564, 40);
        Printed("ELEVATION", Left, 1642, 38);
        Outlined(358, 1608, 638, 1676);
        // Any larger and five figures of this handwriting run out of the box.
        _elevation = Written(378, 1642, 48);
        _elevation.color = RedPencil;

        for (int wheel = 0; wheel < HandCard.WheelCount; wheel++)
        {
            _rangeWheels[wheel] = Wheel((float)CardLayout.RangeWheelX(wheel), (float)CardLayout.RangeWheelY);
            _bearingWheels[wheel] = Wheel((float)CardLayout.BearingWheelX(wheel), (float)CardLayout.BearingWheelY);
        }

        Point(590, 1032);
        Point(658, 1356);

        // What is being typed for a line with wheels, laid over them.
        _wheelCover = Shapes.Child("Wheel entry", Root).gameObject;
        const float coverLeft = 436;
        shapes.Box("Frame", _wheelCover.transform, RedPencil, At(coverLeft, 1072, -0.0028f), At(744, 992, -0.0026f));
        shapes.Box("Window", _wheelCover.transform, Window, At(coverLeft + 6, 1066, -0.003f), At(738, 998, -0.0028f));
        _wheelEntry = shapes.Label("Typed", _wheelCover.transform, Print, "", Size(48), _handwriting);
        _wheelEntry.transform.localPosition = At((coverLeft + 744) / 2, 1032, -0.0034f);

        Strike(64, 700, 708);
        Strike(64, 510, 870);
        Strike(64, 530, 1194);
    }

    public Transform Root { get; }

    public void Show(HandCard card, Conditions weather, SheetEntry entry)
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
        Set(_elevation, card.ElevationText);
        Set(_headAnswer, entry.Field == SheetField.Head ? entry.Text + "_" : Number(card.HeadAnswer, "0"));
        Set(_crossAnswer, entry.Field == SheetField.Cross ? entry.Text + "_" : Number(card.CrossAnswer, "0.0#"));
        for (int wheel = 0; wheel < HandCard.WheelCount; wheel++)
        {
            Set(_rangeWheels[wheel], Digit(card.RangeWheel(wheel)));
            Set(_bearingWheels[wheel], Digit(card.BearingWheel(wheel)));
        }

        foreach (KeyValuePair<SheetField, GameObject> frame in _frames)
        {
            frame.Value.SetActive(frame.Key == entry.Field);
        }

        bool isOnWheels = entry.Field is SheetField.Range or SheetField.Bearing;
        _wheelCover.SetActive(isOnWheels);
        if (isOnWheels)
        {
            float down = entry.Field == SheetField.Range ? 0 : (float)(CardLayout.BearingWheelY - CardLayout.RangeWheelY);
            _wheelCover.transform.localPosition = new Vector3(0, down, 0);
            Set(_wheelEntry, entry.Text + "_");
        }

        bool isWindless = weather.WindMetresPerSecond == 0;
        foreach (GameObject stroke in _struck)
        {
            stroke.SetActive(isWindless);
        }
    }

    private static string Digit(int digit) => digit.ToString(CultureInfo.InvariantCulture);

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

    // A ruled line, then the step's letter or number in red and what it is for.
    private void Section(string mark, string words, float y)
    {
        Rule(y - 34, 2);
        Printed(mark, Left, y, 38).color = RedPencil;
        Printed(words, 116, y, Heading);
    }

    // A box to write an answer in, with a red frame while it is being typed in.
    private TextMeshPro Answer(SheetField field, float x, float y, float width)
    {
        GameObject frame = Shapes.Child("Frame", Root).gameObject;
        _shapes.Box("Red", frame.transform, RedPencil, At(x - 6, y + 40, -0.0001f), At(x + width + 6, y - 40, 0));
        _frames[field] = frame;
        Outlined(x, y - 34, x + width, y + 34);
        TextMeshPro label = _shapes.Label("Answer", Root, Print, "", Size(48), _handwriting);
        label.transform.localPosition = At(x + (width / 2), y);
        return label;
    }

    // A box to write in, with a ruled edge so that it can be seen while empty.
    private void Outlined(float left, float top, float right, float bottom)
    {
        Box(Faint, left - 3, top - 3, right + 3, bottom + 3, -0.00012f);
        Box(Window, left, top, right, bottom, -0.0002f);
    }

    private void Box(Color colour, float left, float top, float right, float bottom, float depth)
    {
        _shapes.Box("Box", Root, colour, At(left, bottom, depth), At(right, top, 0));
    }

    private void Rule(float y, float thickness)
    {
        Box(Print, Left - 6, y - (thickness / 2), 742, y + (thickness / 2), -0.0002f);
    }

    private void Strike(float left, float right, float y)
    {
        _struck.Add(_shapes.Box("Struck", Root, Print, At(left, y + 3, -0.0006f), At(right, y - 3, -0.0004f)));
    }

    // The decimal point between two wheels.
    private void Point(float x, float y)
    {
        Box(Print, x - 4, y + 18, x + 4, y + 27, -0.0004f);
    }

    private TextMeshPro Wheel(float x, float y)
    {
        const float half = (float)CardLayout.WheelWidth / 2;
        const float high = (float)CardLayout.WheelHeight / 2;
        _shapes.Box("Wheel", Root, _shapes.Surface("brass"), new Vector3(x - half, y - high, -0.0016f), new Vector3(x + half, y + high, 0));
        _shapes.Box(
            "Window",
            Root,
            Window,
            new Vector3(x - half + 0.002f, y - high + 0.002f, -0.002f),
            new Vector3(x + half - 0.002f, y + high - 0.002f, -0.0016f));
        TextMeshPro digit = _shapes.Label("Digit", Root, Print, "0", Size(46));
        digit.transform.localPosition = new Vector3(x, y, -0.0024f);
        return digit;
    }
}
