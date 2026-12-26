using Balistics.Core;
using Il2CppTMPro;
using UnityEngine;

namespace Balistics.Mod;

/// <summary>
/// The crank calculator's shapes, built in code from the model agreed in Blender. In its own space x points right, y up
/// and z away from the reader. The measurements that decide what a click hits are in <see cref="CalculatorLayout"/>.
/// </summary>
internal sealed class CalculatorModel
{
    private const float Pitch = (float)CalculatorLayout.Pitch;
    private const float UnitsX = (float)CalculatorLayout.UnitsLeverX;
    private const float CarriageLeft = (float)CalculatorLayout.CarriageLeft;
    private const float Left = (float)CalculatorLayout.HousingLeft;
    private const float Right = (float)CalculatorLayout.HousingRight;
    private const float Radius = (float)CalculatorLayout.DrumRadius;
    private const float Height = (float)CalculatorLayout.DrumHeight;
    private const float DialRadius = (float)CalculatorLayout.DialRadius;
    private const float DialHeight = (float)CalculatorLayout.DialHeight;
    private const float DialDepth = (float)CalculatorLayout.DialDepth;
    private const float ViewAngle = (float)CalculatorLayout.DialViewAngle;

    // How far from the window a digit is still shown. The next one is 36 degrees away.
    private const float NearestNeighbour = 30;

    // The crank rests with its handle towards the reader.
    private const float CrankRestAngle = 75.6f;

    private static readonly Color Enamel = new(0.16f, 0.17f, 0.17f);
    private static readonly Color Nickel = new(0.66f, 0.66f, 0.63f);
    private static readonly Color Brass = new(0.62f, 0.50f, 0.28f);
    private static readonly Color Ivory = new(0.80f, 0.76f, 0.66f);
    private static readonly Color DimIvory = new(0.55f, 0.52f, 0.46f);
    private static readonly Color Ink = new(0.10f, 0.09f, 0.08f);
    private static readonly Color Slot = new(0.06f, 0.06f, 0.06f);
    private static readonly Color Red = new(0.68f, 0.24f, 0.18f);
    private static readonly Color Gilt = new(0.88f, 0.74f, 0.46f);
    // The digit a lever points at is lit, and the others on its column stand back.
    private static readonly Color Lit = new(1.00f, 0.97f, 0.86f);
    private static readonly Color Unlit = new(0.60f, 0.50f, 0.31f);
    private static readonly Color PointerBrass = new(1.00f, 0.80f, 0.34f);
    private static readonly Color PointerRed = new(0.95f, 0.34f, 0.22f);
    private static readonly Color Wood = new(0.43f, 0.29f, 0.19f);

    private readonly Shapes _shapes;
    private readonly Transform _carriage;
    private readonly Transform _crank;
    private readonly Transform[] _levers = new Transform[CrankMachine.LeverCount];
    private readonly Transform[] _wings = new Transform[2];
    private readonly TextMeshPro[,] _leverDigits = new TextMeshPro[CrankMachine.LeverCount, 10];
    private readonly int[] _lit = new int[CrankMachine.LeverCount];
    private readonly Dial[] _result = new Dial[CrankMachine.ResultDigits];
    private readonly Dial[] _turns = new Dial[CrankMachine.TurnDigits];

    public CalculatorModel(Transform parent, Shapes shapes)
    {
        _shapes = shapes;
        Root = Shapes.Child("Calculator", parent);
        BuildHousing();
        BuildLevers();

        _carriage = Shapes.Child("Carriage", Root);
        BuildCarriage();

        _crank = Shapes.Child("Crank", Root);
        _crank.localPosition = new Vector3(Right + 0.008f, Height, 0);
        shapes.Cylinder("Hub", _crank, Nickel, 0, 0.016f, 0.012f);
        shapes.Box("Arm", _crank, Nickel, new Vector3(0.010f, -0.076f, -0.005f), new Vector3(0.016f, 0.004f, 0.005f));
        shapes.Cylinder("Handle", _crank, Wood, 0.016f, 0.062f, 0.0095f, -0.070f);
        shapes.Cylinder("Handle cap", _crank, Brass, 0.062f, 0.066f, 0.0098f, -0.070f);
        SetCrank(0);
    }

    public Transform Root { get; }

    /// <summary>The middle of the crank's circle, to drag around.</summary>
    public Vector3 CrankHub => Root.TransformPoint(_crank.localPosition);

    public void SetLever(int index, float digit)
    {
        _levers[index].localRotation = Quaternion.Euler((float)CalculatorLayout.LeverAngle(digit), 0, 0);
        int nearest = Mathf.Clamp(Mathf.RoundToInt(digit), 0, 9);
        if (nearest != _lit[index])
        {
            _leverDigits[index, _lit[index]].color = Unlit;
            _leverDigits[index, nearest].color = Lit;
            _lit[index] = nearest;
        }
    }

    public void SetResultDial(int place, float digit) => _result[place].Show(digit);

    public void SetTurnDial(int place, float digit) => _turns[place].Show(digit);

    /// <param name="place">The carriage's place, in between while it moves.</param>
    public void SetCarriage(float place) => _carriage.localPosition = new Vector3(place * Pitch, 0, 0);

    public void SetCrank(float turns) => _crank.localRotation = Quaternion.Euler(CrankRestAngle + (turns * 360), 0, 0);

    /// <param name="wing">0 clears the turn counter and 1 the result.</param>
    public void SetWing(int wing, float turns) => _wings[wing].localRotation = Quaternion.Euler(turns * 360, 0, 0);

    /// <summary>The shelf it lives on. It stays behind when the machine is picked up.</summary>
    public static GameObject BuildShelf(Transform parent, Shapes shapes)
    {
        GameObject shelf = Shapes.Child("Balistics calculator shelf", parent).gameObject;
        Transform place = shelf.transform;
        shapes.Box("Top", place, Nickel, new Vector3(-0.27f, -0.024f, -0.12f), new Vector3(0.25f, -0.012f, 0.09f));
        shapes.Box("Lip", place, Nickel, new Vector3(-0.27f, -0.024f, -0.12f), new Vector3(0.25f, 0.004f, -0.116f));
        foreach (float x in new[] { -0.20f, 0.18f })
        {
            shapes.Box("Bracket", place, Nickel, new Vector3(x - 0.008f, -0.14f, 0.078f), new Vector3(x + 0.008f, -0.024f, 0.09f));
        }

        shapes.Box("Arm", place, Brass, new Vector3(-0.37f, -0.022f, 0.07f), new Vector3(-0.27f, -0.014f, 0.08f));
        return shelf;
    }

    private static List<Vector2> Arc(float height, float radius, float fromDegrees, float toDegrees, int steps)
    {
        List<Vector2> points = new();
        for (int step = 0; step <= steps; step++)
        {
            float angle = Mathf.Lerp(fromDegrees, toDegrees, (float)step / steps) * Mathf.Deg2Rad;
            points.Add(new Vector2(height + (radius * Mathf.Sin(angle)), -radius * Mathf.Cos(angle)));
        }

        return points;
    }

    // Lettering on a drum's surface, facing out at this angle.
    private void OnDrum(string text, float x, float angle, float radius, float letterSize, Color color)
    {
        TextMeshPro label = _shapes.Label(text, Root, color, text, letterSize);
        float radians = angle * Mathf.Deg2Rad;
        label.transform.localPosition = new Vector3(x, Height + (radius * Mathf.Sin(radians)), -radius * Mathf.Cos(radians));
        label.transform.localRotation = Quaternion.Euler(angle, 0, 0);
    }

    private void BuildHousing()
    {
        _shapes.Prism("Drum", Root, Enamel, Left, Right, Arc(Height, Radius, -14, 200, 40));
        foreach (float x in new[] { Left - 0.008f, Right })
        {
            _shapes.Cylinder("End plate", Root, Enamel, x, x + 0.008f, Radius + 0.004f, Height);
            _shapes.Box("End foot", Root, Enamel, new Vector3(x, 0, -0.05f), new Vector3(x + 0.008f, Height, 0.055f));
        }

        _shapes.Box("Base", Root, Wood, new Vector3(Left - 0.022f, -0.012f, -0.113f), new Vector3(Right + 0.022f, 0, 0.07f));
        _shapes.Box("Back", Root, Enamel, new Vector3(Left, 0, 0.05f), new Vector3(Right, Height, 0.062f));
        _shapes.Box("Rail", Root, Nickel, new Vector3(Left - 0.008f, 0.006f, -0.052f), new Vector3(Right + 0.008f, 0.012f, -0.044f));

        float middle = (float)((CalculatorLayout.HousingLeft + CalculatorLayout.UnitsLeverX - (5.6 * CalculatorLayout.Pitch)) / 2);
        OnDrum("IRON NEST", middle, 52, Radius + 0.0012f, 0.026f, Gilt);
        OnDrum("ARITHMOMETER", middle, 33, Radius + 0.0012f, 0.0165f, Gilt);
        OnDrum("No. 17", middle, 18, Radius + 0.0012f, 0.014f, Gilt);
    }

    private void BuildLevers()
    {
        float top = (float)CalculatorLayout.LeverZeroAngle + 6;
        float bottom = top - (9 * (float)CalculatorLayout.LeverStep) - 6;
        for (int lever = 0; lever < CrankMachine.LeverCount; lever++)
        {
            float x = (float)CalculatorLayout.LeverX(lever);
            _shapes.Prism("Slot", Root, Slot, x - 0.0013f, x + 0.0013f, Arc(Height, Radius + 0.0003f, bottom, top, 14));
            for (int digit = 0; digit <= 9; digit++)
            {
                Point3 place = CalculatorLayout.LeverDigit(lever, digit);
                double angle = Math.Atan2(place.Y - CalculatorLayout.DrumHeight, -place.Z) * 180 / Math.PI;
                TextMeshPro label = _shapes.Label(
                    "Digit",
                    Root,
                    digit == 0 ? Lit : Unlit,
                    digit.ToString(System.Globalization.CultureInfo.InvariantCulture),
                    0.0125f);
                _leverDigits[lever, digit] = label;
                label.transform.localPosition = new Vector3((float)place.X, (float)place.Y, (float)place.Z);
                label.transform.localRotation = Quaternion.Euler((float)angle, 0, 0);
            }

            // A pointer at the same depth as the digits, so that it is level with its number from wherever it is seen.
            // The red one is the ones digit of an elevation or a range, so that the decimals are easy to line up.
            _levers[lever] = Shapes.Child($"Lever {lever}", Root);
            _levers[lever].localPosition = new Vector3(x, Height, 0);
            _shapes.Triangle(
                "Pointer",
                _levers[lever],
                lever == 2 ? PointerRed : PointerBrass,
                new Vector2(-0.008f, 0.0052f),
                new Vector2(0.0056f, 0),
                new Vector2(-0.008f, -0.0052f),
                -(Radius + 0.0018f),
                -(Radius + 0.0004f));
            SetLever(lever, 0);
        }
    }

    private void BuildCarriage()
    {
        List<Vector2> outline = new()
        {
            new Vector2(0.003f, -0.050f),
            new Vector2(0.003f, -0.104f),
            new Vector2(0.024f, -0.104f),
            new Vector2(0.060f, -0.076f),
            new Vector2(0.060f, -0.056f),
            new Vector2(0.054f, -0.050f),
        };
        _shapes.Prism("Body", _carriage, Enamel, CarriageLeft - 0.004f, UnitsX + 0.014f, outline);

        Window((float)CalculatorLayout.ResultDialX(0), CrankMachine.ResultDigits);
        Window((float)CalculatorLayout.TurnDialX(0), CrankMachine.TurnDigits);
        for (int place = 0; place < CrankMachine.ResultDigits; place++)
        {
            // The last two places only build up hundredths, so they are darker.
            _result[place] = new Dial(_shapes, _carriage, (float)CalculatorLayout.ResultDialX(place), place < 2 ? DimIvory : Ivory);
        }

        for (int place = 0; place < CrankMachine.TurnDigits; place++)
        {
            _turns[place] = new Dial(_shapes, _carriage, (float)CalculatorLayout.TurnDialX(place), Ivory);
        }

        FrontText("RESULT", UnitsX - (3.5f * Pitch));
        FrontText("TURNS", UnitsX - (10.05f * Pitch));
        _shapes.Box(
            "Decimal point",
            _carriage,
            Red,
            new Vector3(UnitsX - (3.5f * Pitch) - 0.0016f, 0.0246f, -0.1062f),
            new Vector3(UnitsX - (3.5f * Pitch) + 0.0016f, 0.0278f, -0.103f));

        _wings[0] = Wing(CarriageLeft - 0.004f, -1);
        _wings[1] = Wing(UnitsX + 0.014f, 1);
        _shapes.Box(
            "Shift key",
            _carriage,
            Red,
            new Vector3(CarriageLeft + 0.006f, 0.006f, -0.114f),
            new Vector3(CarriageLeft + 0.018f, 0.018f, -0.104f));
    }

    private void FrontText(string text, float x)
    {
        TextMeshPro label = _shapes.Label(text, _carriage, Gilt, text, 0.018f);
        label.transform.localPosition = new Vector3(x, 0.0135f, -0.1046f);
    }

    private Transform Wing(float x, int side)
    {
        Transform wing = Shapes.Child("Wing nut", _carriage);
        wing.localPosition = new Vector3(x, 0.030f, -0.074f);
        _shapes.Cylinder("Shaft", wing, Nickel, Math.Min(0, side * 0.012f), Math.Max(0, side * 0.012f), 0.0035f);
        _shapes.Box(
            "Wing",
            wing,
            Nickel,
            new Vector3(Math.Min(side * 0.008f, side * 0.012f), -0.015f, -0.004f),
            new Vector3(Math.Max(side * 0.008f, side * 0.012f), 0.015f, 0.004f));
        return wing;
    }

    // A brass frame on the sloping face, around a row of dials.
    private void Window(float unitsX, int count)
    {
        Transform frame = Shapes.Child("Window", _carriage);
        float width = count * Pitch;
        frame.localPosition = new Vector3(unitsX - ((count - 1) * Pitch / 2), 0.041f, -0.087f);
        frame.localRotation = Quaternion.Euler(39.3f, 0, 0);
        float half = width / 2;
        _shapes.Box("Glass", frame, Slot, new Vector3(-half, -0.0122f, -0.0006f), new Vector3(half, 0.0122f, -0.0002f));
        _shapes.Box("Top", frame, Brass, new Vector3(-half - 0.002f, 0.012f, -0.0022f), new Vector3(half + 0.002f, 0.0142f, 0));
        _shapes.Box("Bottom", frame, Brass, new Vector3(-half - 0.002f, -0.0142f, -0.0022f), new Vector3(half + 0.002f, -0.012f, 0));
        _shapes.Box("Side", frame, Brass, new Vector3(-half - 0.002f, -0.0142f, -0.0022f), new Vector3(-half, 0.0142f, 0));
        _shapes.Box("Side", frame, Brass, new Vector3(half, -0.0142f, -0.0022f), new Vector3(half + 0.002f, 0.0142f, 0));
    }

    /// <summary>
    /// A number drum. Only the digits near the window are lettered, and they move round as the drum turns.
    /// </summary>
    private sealed class Dial
    {
        private readonly TextMeshPro[] _digits = new TextMeshPro[4];
        private readonly float _x;
        private float _shown = float.NaN;

        public Dial(Shapes shapes, Transform parent, float x, Color color)
        {
            _x = x;
            shapes.Cylinder("Drum", parent, color, x - 0.0105f, x + 0.0105f, DialRadius, DialHeight, DialDepth);
            for (int index = 0; index < _digits.Length; index++)
            {
                _digits[index] = shapes.Label("Digit", parent, Ink, "0", 0.019f);
            }

            Show(0);
        }

        /// <param name="value">The digit in the window, in between while the drum turns. Any multiple of 10 is 0.</param>
        public void Show(float value)
        {
            if (value == _shown)
            {
                return;
            }

            _shown = value;
            int below = Mathf.FloorToInt(value) - 1;
            for (int index = 0; index < _digits.Length; index++)
            {
                int digit = below + index;
                float angle = ViewAngle + ((digit - value) * 36);
                float radians = angle * Mathf.Deg2Rad;
                const float radius = DialRadius + 0.0004f;
                // A neighbour shows only while the drum is turning towards it, or it would crowd the digit being read.
                _digits[index].gameObject.SetActive(Math.Abs(angle - ViewAngle) <= NearestNeighbour);
                Transform label = _digits[index].transform;
                label.localPosition = new Vector3(
                    _x, DialHeight + (radius * Mathf.Sin(radians)), DialDepth - (radius * Mathf.Cos(radians)));
                label.localRotation = Quaternion.Euler(angle, 0, 0);
                _digits[index].text = (((digit % 10) + 10) % 10).ToString(System.Globalization.CultureInfo.InvariantCulture);
            }
        }
    }
}
