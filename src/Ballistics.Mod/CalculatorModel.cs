using Ballistics.Core;
using Il2CppTMPro;
using UnityEngine;

namespace Ballistics.Mod;

/// <summary>
/// The crank calculator, put together from the parts modelled in Blender. In its own space x points right, y up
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

    private static readonly Color Ink = new(0.10f, 0.09f, 0.08f);
    private static readonly Color Gilt = new(0.88f, 0.74f, 0.46f);
    // The digit a lever points at is lit, and the others on its column stand back.
    private static readonly Color Lit = new(1.00f, 0.97f, 0.86f);
    private static readonly Color Unlit = new(0.60f, 0.50f, 0.31f);

    private readonly Shapes _shapes;
    private readonly Transform _carriage;
    private readonly Transform _crank;
    private readonly Transform[] _levers = new Transform[CrankMachine.LeverCount];
    private readonly Transform[] _wings = new Transform[2];
    private readonly TextMeshPro[,] _leverDigits = new TextMeshPro[CrankMachine.LeverCount, 10];
    private readonly int[] _lit = new int[CrankMachine.LeverCount];
    private readonly Dial[] _result = new Dial[CrankMachine.ResultDigits];
    private readonly Dial[] _turns = new Dial[CrankMachine.TurnDigits];
    private readonly TextMeshPro[] _turnWorth = new TextMeshPro[CrankMachine.TurnDigits];

    public CalculatorModel(Transform parent, Shapes shapes)
    {
        _shapes = shapes;
        Root = Shapes.Child("Calculator", parent);
        Add("Housing", Root);
        LetterNamePlate();
        BuildLevers();

        _carriage = Shapes.Child("Carriage", Root);
        BuildCarriage();

        _crank = Shapes.Child("Crank", Root);
        _crank.localPosition = new Vector3(Right + 0.008f, Height, 0);
        Add("Crank", _crank);
        SetCrank(0);
    }

    public Transform Root { get; }

    /// <summary>The turn counter's window under the arrow, where the next turn counts. 0 is the rightmost.</summary>
    public int LitTurnPlace { get; private set; }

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
    public void SetCarriage(float place)
    {
        _carriage.localPosition = new Vector3(place * Pitch, 0, 0);
        int nearest = Mathf.Clamp(Mathf.RoundToInt(place), 0, CrankMachine.TurnDigits - 1);
        if (nearest != LitTurnPlace)
        {
            _turnWorth[LitTurnPlace].color = Unlit;
            _turnWorth[nearest].color = Lit;
            LitTurnPlace = nearest;
        }
    }

    public void SetCrank(float turns) => _crank.localRotation = Quaternion.Euler(CrankRestAngle + (turns * 360), 0, 0);

    /// <param name="wing">0 clears the turn counter and 1 the result.</param>
    public void SetWing(int wing, float turns) => _wings[wing].localRotation = Quaternion.Euler(turns * 360, 0, 0);

    // Lettering on a drum's surface, facing out at this angle.
    private void OnDrum(string text, float x, float angle, float radius, float letterSize, Color color)
    {
        TextMeshPro label = _shapes.Label(text, Root, color, text, letterSize);
        float radians = angle * Mathf.Deg2Rad;
        label.transform.localPosition = new Vector3(x, Height + (radius * Mathf.Sin(radians)), -radius * Mathf.Cos(radians));
        label.transform.localRotation = Quaternion.Euler(angle, 0, 0);
    }

    private void Add(string part, Transform parent) => BunkerModels.Add("calculator", part, parent, _shapes);

    private void LetterNamePlate()
    {
        float middle = (float)((CalculatorLayout.HousingLeft + CalculatorLayout.UnitsLeverX - (5.6 * CalculatorLayout.Pitch)) / 2);
        OnDrum("IRON NEST", middle, 48, Radius + 0.0012f, 0.024f, Gilt);
        OnDrum("ARITHMOMETER", middle, 31, Radius + 0.0012f, 0.0155f, Gilt);
        OnDrum("No. 17", middle, 17, Radius + 0.0012f, 0.013f, Gilt);
    }

    private void BuildLevers()
    {
        for (int lever = 0; lever < CrankMachine.LeverCount; lever++)
        {
            float x = (float)CalculatorLayout.LeverX(lever);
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
            Add(lever == 2 ? "LeverRed" : "Lever", _levers[lever]);
            SetLever(lever, 0);
        }
    }

    private void BuildCarriage()
    {
        Add("Carriage", _carriage);
        Add("ShiftKey", _carriage);

        for (int place = 0; place < CrankMachine.ResultDigits; place++)
        {
            // The last two places only build up hundredths, so they are darker.
            _result[place] = new Dial(_shapes, _carriage, (float)CalculatorLayout.ResultDialX(place), isDim: place < 2);
        }

        for (int place = 0; place < CrankMachine.TurnDigits; place++)
        {
            _turns[place] = new Dial(_shapes, _carriage, (float)CalculatorLayout.TurnDialX(place), isDim: false);
        }

        LetterTurnWorths();

        FrontText("RESULT", UnitsX - (3.5f * Pitch));
        FrontText("TURNS", UnitsX - (10.05f * Pitch));

        _wings[0] = Wing("WingTurns", CarriageLeft - 0.004f);
        _wings[1] = Wing("WingResult", UnitsX + 0.014f);
    }

    // What a turn is worth, above each window of the turn counter. The one under the arrow is lit.
    private void LetterTurnWorths()
    {
        const float slope = 39.3f;
        const float up = 0.0203f;
        const float outwards = 0.0075f;
        float cosine = Mathf.Cos(slope * Mathf.Deg2Rad);
        float sine = Mathf.Sin(slope * Mathf.Deg2Rad);
        int worth = 1;
        for (int place = 0; place < CrankMachine.TurnDigits; place++)
        {
            string text = worth.ToString(System.Globalization.CultureInfo.InvariantCulture);
            // The longer numbers are smaller, to stay over their own window.
            float size = place < 2 ? 0.0095f : place == 2 ? 0.0088f : 0.0078f;
            TextMeshPro label = _shapes.Label("Turn worth", _carriage, place == 0 ? Lit : Unlit, text, size);
            label.transform.localPosition = new Vector3(
                (float)CalculatorLayout.TurnDialX(place),
                0.041f + (up * cosine) + (outwards * sine),
                -0.087f + (up * sine) - (outwards * cosine));
            label.transform.localRotation = Quaternion.Euler(slope, 0, 0);
            _turnWorth[place] = label;
            worth *= 10;
        }
    }

    private void FrontText(string text, float x)
    {
        TextMeshPro label = _shapes.Label(text, _carriage, Gilt, text, 0.016f);
        label.transform.localPosition = new Vector3(x, 0.0135f, -0.1052f);
    }

    private Transform Wing(string part, float x)
    {
        Transform wing = Shapes.Child("Wing nut", _carriage);
        wing.localPosition = new Vector3(x, 0.030f, -0.074f);
        Add(part, wing);
        return wing;
    }

    /// <summary>
    /// A number drum. Only the digits near the window are lettered, and they move round as the drum turns.
    /// </summary>
    private sealed class Dial
    {
        private readonly TextMeshPro[] _digits = new TextMeshPro[4];
        private readonly float _x;
        private float _shown = float.NaN;

        public Dial(Shapes shapes, Transform parent, float x, bool isDim)
        {
            _x = x;
            Transform drum = Shapes.Child("Drum", parent);
            drum.localPosition = new Vector3(x, DialHeight, DialDepth);
            BunkerModels.Add("calculator", "Dial", drum, shapes, isDim);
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
