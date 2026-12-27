using Ballistics.Core;
using Il2CppTMPro;
using UnityEngine;

namespace Ballistics.Mod;

/// <summary>The fire mission card the player fills in, shown beside the calculator.</summary>
internal sealed class CardModel
{
    private static readonly Color Paper = new(0.80f, 0.75f, 0.63f);
    private static readonly Color Window = new(0.86f, 0.83f, 0.74f);
    private static readonly Color Print = new(0.10f, 0.09f, 0.08f);
    private static readonly Color Pencil = new(0.10f, 0.13f, 0.34f);
    private static readonly Color RedPencil = new(0.62f, 0.12f, 0.08f);

    private readonly TextMeshPro _shell;
    private readonly TextMeshPro _charge;
    private readonly TextMeshPro _rowLabel;
    private readonly TextMeshPro _row;
    private readonly TextMeshPro _gap;
    private readonly TextMeshPro _range;
    private readonly TextMeshPro _bearing;
    private readonly TextMeshPro _elevation;
    private readonly TextMeshPro _hint;
    private readonly TextMeshPro[] _rangeWheels = new TextMeshPro[HandCard.WheelCount];
    private readonly TextMeshPro[] _bearingWheels = new TextMeshPro[HandCard.WheelCount];

    public CardModel(Transform parent, Shapes shapes)
    {
        Root = Shapes.Child("Card", parent);
        const float half = (float)CardLayout.HalfWidth;
        shapes.Box(
            "Paper",
            Root,
            shapes.Paper(Paper),
            new Vector3(-half, (float)CardLayout.Bottom, 0),
            new Vector3(half, (float)CardLayout.Top, 0.0008f));
        TMP_FontAsset? handwriting = Shapes.FindFont("HandWritingbd SDF");

        Printed(shapes, "FIRE MISSION", -0.056f, 0.118f, 0.0145f);
        Rule(shapes, 0.106f);
        Printed(shapes, "SHELL", -0.056f, 0.090f, 0.0105f);
        _shell = Written(shapes, handwriting, 0.090f);
        Printed(shapes, "CHARGE", -0.056f, 0.069f, 0.0105f);
        _charge = Written(shapes, handwriting, 0.069f);
        _rowLabel = Printed(shapes, "ROW", -0.056f, 0.048f, 0.0105f);
        _row = Written(shapes, handwriting, 0.048f);
        Printed(shapes, "GAP", -0.056f, 0.027f, 0.0105f);
        _gap = Written(shapes, handwriting, 0.027f);
        Rule(shapes, 0.012f);
        Printed(shapes, "RANGE", -0.056f, 0, 0.0105f);
        _range = Written(shapes, handwriting, 0);
        Printed(shapes, "BEARING", -0.056f, -0.048f, 0.0105f);
        _bearing = Written(shapes, handwriting, -0.048f);
        Rule(shapes, -0.089f);
        Printed(shapes, "ELEVATION", -0.056f, -0.104f, 0.0105f);
        // Any larger and five figures of this handwriting run off the paper.
        _elevation = shapes.Label("Elevation", Root, RedPencil, "", 0.015f, handwriting, fromLeft: true);
        _elevation.transform.localPosition = new Vector3(0.012f, -0.104f, -0.0004f);
        _hint = shapes.Label("Hint", Root, Pencil, "", 0.0072f, handwriting);
        _hint.transform.localPosition = new Vector3(0, -0.121f, -0.0004f);

        for (int wheel = 0; wheel < HandCard.WheelCount; wheel++)
        {
            _rangeWheels[wheel] = Wheel(shapes, (float)CardLayout.RangeWheelX(wheel), (float)CardLayout.RangeWheelY);
            _bearingWheels[wheel] = Wheel(shapes, (float)CardLayout.BearingWheelX(wheel), (float)CardLayout.BearingWheelY);
        }

        Point(shapes, -0.002f, (float)CardLayout.RangeWheelY);
        Point(shapes, 0.022f, (float)CardLayout.BearingWheelY);
    }

    public Transform Root { get; }

    public void Show(HandCard card)
    {
        Set(_shell, card.ShellText);
        Set(_charge, card.ChargeText);
        Set(_rowLabel, card.RowLabel);
        Set(_row, card.RowText);
        Set(_gap, card.GapText);
        Set(_range, card.RangeText);
        Set(_bearing, card.BearingText);
        Set(_elevation, card.ElevationText);
        Set(_hint, card.ShellId == null ? "click a row in the book first" : "");
        for (int wheel = 0; wheel < HandCard.WheelCount; wheel++)
        {
            Set(_rangeWheels[wheel], Digit(card.RangeWheel(wheel)));
            Set(_bearingWheels[wheel], Digit(card.BearingWheel(wheel)));
        }
    }

    private static string Digit(int digit) => digit.ToString(System.Globalization.CultureInfo.InvariantCulture);

    // Setting the same text again would rebuild its letters every frame.
    private static void Set(TextMeshPro label, string text)
    {
        if (label.text != text)
        {
            label.text = text;
        }
    }

    private TextMeshPro Printed(Shapes shapes, string text, float x, float y, float size)
    {
        TextMeshPro label = shapes.Label(text, Root, Print, text, size, fromLeft: true);
        label.transform.localPosition = new Vector3(x, y, -0.0004f);
        return label;
    }

    private TextMeshPro Written(Shapes shapes, TMP_FontAsset? font, float y)
    {
        TextMeshPro label = shapes.Label("Entry", Root, Pencil, "", 0.0126f, font, fromLeft: true);
        label.transform.localPosition = new Vector3(0.002f, y, -0.0004f);
        return label;
    }

    private void Rule(Shapes shapes, float y)
    {
        shapes.Box("Rule", Root, Print, new Vector3(-0.058f, y - 0.0004f, -0.0002f), new Vector3(0.058f, y + 0.0004f, 0));
    }

    private void Point(Shapes shapes, float x, float y)
    {
        shapes.Box("Point", Root, Print, new Vector3(x - 0.0012f, y - 0.009f, -0.0004f), new Vector3(x + 0.0012f, y - 0.0065f, 0));
    }

    private TextMeshPro Wheel(Shapes shapes, float x, float y)
    {
        const float half = (float)CardLayout.WheelWidth / 2;
        shapes.Box("Wheel", Root, shapes.Surface("brass"), new Vector3(x - half, y - half, -0.0016f), new Vector3(x + half, y + half, 0));
        shapes.Box(
            "Window",
            Root,
            Window,
            new Vector3(x - half + 0.0025f, y - half + 0.0025f, -0.002f),
            new Vector3(x + half - 0.0025f, y + half - 0.0025f, -0.0016f));
        TextMeshPro digit = shapes.Label("Digit", Root, Print, "0", 0.0145f);
        digit.transform.localPosition = new Vector3(x, y, -0.0024f);
        return digit;
    }
}
