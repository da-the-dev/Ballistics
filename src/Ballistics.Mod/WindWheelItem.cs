using System.Globalization;
using Ballistics.Core;
using Il2CppFMODUnity;
using Il2CppTMPro;
using MelonLoader;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Ballistics.Mod;

/// <summary>
/// A brass wheel that shows what today's wind makes of the tables' HEAD and CROSS. Its needle is dragged to the
/// target's bearing, the scroll wheel trims it by a tenth, and a click on the windows writes them on the worksheet.
/// </summary>
internal sealed class WindWheelItem : DeskItem
{
    private const float Radius = (float)WindWheelLayout.Radius;

    private static readonly Color Brass = new(0.56f, 0.43f, 0.20f);
    private static readonly Color Lit = new(1.00f, 0.80f, 0.20f);
    private static readonly Color Face = new(0.80f, 0.75f, 0.63f);
    private static readonly Color Print = new(0.10f, 0.09f, 0.08f);
    private static readonly Color Dark = new(0.07f, 0.06f, 0.05f);
    private static readonly Color Gilt = new(0.88f, 0.74f, 0.46f);
    private static readonly Color Ivory = new(0.86f, 0.83f, 0.74f);
    private static readonly Color Red = new(0.62f, 0.12f, 0.08f);
    private static readonly Color Blue = new(0.12f, 0.24f, 0.46f);

    private readonly HandCard _card;
    private readonly ScrollGate _scrolls = new();
    private Transform? _dial;
    private Transform? _needle;
    private Transform? _wind;
    private TextMeshPro? _head;
    private TextMeshPro? _cross;
    private TextMeshPro? _target;
    private TextMeshPro? _weather;
    private TextMeshPro? _map;
    private GameObject? _underCursor;
    private StudioEventEmitter? _clunk;
    private bool _isDragging;

    public WindWheelItem(MelonLogger.Instance log, HandCard card)
        : base(log) => _card = card;

    /// <summary>Where the needle points.</summary>
    public double BearingDegrees { get; private set; }

    protected override string Name => "Wind wheel";

    // On the desk's back board, under the guide.
    protected override Vector3 RestingPlace => new(-3.69f, -0.36f, -15.76f);

    protected override float RestingSize => 0.45f;

    protected override Vector3 HeldPosition => new(0, 0, 0.40f);

    protected override (Vector3 Middle, Vector3 Size)? ClickBox =>
        (Vector3.zero, new Vector3(Radius * 2, Radius * 2, 0.04f));

    /// <summary>Call every frame.</summary>
    /// <param name="isAvailable">True while a mission runs.</param>
    public void Update(bool isAvailable)
    {
        if (!Prepare(isAvailable))
        {
            return;
        }

        Show(GameState.Conditions);
        if (!IsHeld || IsMoving || Cursor == null)
        {
            _isDragging = false;
            ShowPointer(Pointer.Normal);
            return;
        }

        HandleMouse(Cursor.Value);
    }

    /// <summary>The mouse button went down here.</summary>
    public void Press(Vector2 screen)
    {
        switch (SpotAt(screen, out Vector2 point))
        {
            case WheelSpot.Windows:
                _card.TakeWind(WindShares.On(GameState.Conditions, BearingDegrees));
                Tick();
                break;
            case WheelSpot.Dial:
                _isDragging = true;
                BearingDegrees = WindWheelLayout.BearingAt(point.x, point.y);
                break;
            default:
                PutBack();
                break;
        }
    }

    /// <summary>Where a point of the wheel is on screen. The self-test clicks there.</summary>
    public Vector2 ScreenPointOf(double x, double y)
    {
        return Eye!.WorldToScreenPoint(_dial!.TransformPoint(new Vector3((float)x, (float)y, 0)));
    }

    protected override GameObject BuildContents(Transform pageSpace, Transform stand, Shapes shapes)
    {
        _dial = Shapes.Child("Dial", pageSpace);
        shapes.Rod("Rim", _dial, Brass, new Vector3(0, 0, 0.008f), new Vector3(0, 0, -0.001f), Radius);
        shapes.Rod("Face", _dial, Face, new Vector3(0, 0, -0.001f), new Vector3(0, 0, -0.002f), Radius * 0.945f);
        shapes.Rod("Middle", _dial, Brass, new Vector3(0, 0, -0.002f), new Vector3(0, 0, -0.003f), Radius * 0.74f);
        AddScale(shapes);
        _wind = AddWindArrow(shapes);
        _needle = AddNeedle(shapes);
        _head = AddWindow(shapes, "HEAD TIMES", (float)WindWheelLayout.HeadWindowY);
        _cross = AddWindow(shapes, "CROSS TIMES", (float)WindWheelLayout.CrossWindowY);
        _target = Label(shapes, Print, "", 0.0085f, new Vector3(0, -0.49f * Radius, -0.0075f));
        _map = Label(shapes, Red, "", 0.0072f, new Vector3(0, -0.58f * Radius, -0.0075f));
        _weather = Label(shapes, Print, "", 0.0064f, new Vector3(0, -0.66f * Radius, -0.0075f));
        Label(shapes, Print, "CLICK A WINDOW TO NOTE IT", 0.0055f, new Vector3(0, 0.49f * Radius, -0.0075f));
        _underCursor = AddWindowFrames(shapes);
        _clunk = CalculatorItem.CopySound("FMOD move hit limit", pageSpace);

        // The nail it hangs on.
        GameObject nail = Shapes.Child("Ballistics wind wheel nail", stand).gameObject;
        shapes.Rod("Nail", nail.transform, Brass, new Vector3(0, 0.058f, 0.01f), new Vector3(0, 0.058f, -0.008f), 0.004f);
        return nail;
    }

    protected override void OnBuilt()
    {
        _isDragging = false;
        Log.Msg("The wind wheel hangs under the gunnery guide.");
    }

    private void HandleMouse(Vector2 screen)
    {
        if (_isDragging)
        {
            if (IsPressed && TryFindOn(_dial!, screen, out Vector2 dragged))
            {
                BearingDegrees = WindWheelLayout.BearingAt(dragged.x, dragged.y);
            }
            else
            {
                _isDragging = false;
            }
        }
        else if (IsClick)
        {
            Press(screen);
        }

        double before = BearingDegrees;
        Mouse mouse = Mouse.current;
        float scrolled = mouse == null ? 0 : mouse.scroll.ReadValue().y;
        if (scrolled != 0 && _scrolls.Starts(Time.unscaledTime))
        {
            BearingDegrees = Bearing.Normalize(Math.Round(BearingDegrees + (Math.Sign(scrolled) * 0.1), 1));
        }

        if (BearingDegrees != before)
        {
            Tick();
        }

        WheelSpot spot = SpotAt(screen, out _);
        _underCursor!.SetActive(spot == WheelSpot.Windows);
        ShowPointer(spot switch
        {
            WheelSpot.Windows => Pointer.Hand,
            WheelSpot.Dial => Pointer.Drag,
            _ => Pointer.Normal,
        });
    }

    private void Tick()
    {
        if (_clunk != null)
        {
            _clunk.Play();
        }
    }

    private WheelSpot SpotAt(Vector2 screen, out Vector2 point)
    {
        return TryFindOn(_dial!, screen, out point) ? WindWheelLayout.Hit(point.x, point.y) : WheelSpot.Outside;
    }

    private void Show(Conditions weather)
    {
        WindShares wind = WindShares.On(weather, BearingDegrees);
        // Adding zero turns a rounded -0 into 0.
        double head = Math.Round(wind.Head, 1) + 0.0;
        double cross = Math.Round(wind.Cross, 1) + 0.0;
        string side = cross > 0 ? " RIGHT" : cross < 0 ? " LEFT" : "";
        Set(_head!, head.ToString("0.0", CultureInfo.InvariantCulture));
        Set(_cross!, Math.Abs(cross).ToString("0.0", CultureInfo.InvariantCulture) + side);
        Set(_target!, "TARGET " + BearingDegrees.ToString("0.0", CultureInfo.InvariantCulture));

        // Beside the setting, so that a needle left in the wrong place shows.
        Set(_map!, _card.Measured == null
            ? ""
            : "MAP SAYS " + _card.Measured.BearingDegrees.ToString("0.0", CultureInfo.InvariantCulture));

        bool isWindless = weather.WindMetresPerSecond == 0;
        Set(_weather!, isWindless
            ? "NO WIND"
            : string.Format(CultureInfo.InvariantCulture, "WIND {0:0} M/S FROM {1:0}", weather.WindMetresPerSecond, weather.WindFromDegrees));
        _wind!.gameObject.SetActive(!isWindless);
        _wind.localRotation = Quaternion.Euler(0, 0, -(float)weather.WindFromDegrees);
        _needle!.localRotation = Quaternion.Euler(0, 0, -(float)BearingDegrees);
    }

    private static void Set(TextMeshPro label, string text)
    {
        if (label.text != text)
        {
            label.text = text;
        }
    }

    private static Vector3 Around(float degrees, float radius, float depth)
    {
        float angle = degrees * Mathf.Deg2Rad;
        return new Vector3(radius * Mathf.Sin(angle), radius * Mathf.Cos(angle), depth);
    }

    private TextMeshPro Label(Shapes shapes, Color colour, string text, float size, Vector3 place)
    {
        TextMeshPro label = shapes.Label("Words", _dial!, colour, text, size);
        label.transform.localPosition = place;
        return label;
    }

    // A tick every five degrees, longer and numbered every thirty.
    private void AddScale(Shapes shapes)
    {
        for (int degrees = 0; degrees < 360; degrees += 5)
        {
            bool isNumbered = degrees % 30 == 0;
            Transform tick = Shapes.Child("Tick", _dial!);
            tick.localRotation = Quaternion.Euler(0, 0, -degrees);
            float halfWidth = isNumbered ? 0.0008f : 0.0004f;
            float inner = Radius * (isNumbered ? 0.87f : 0.905f);
            shapes.Box("Line", tick, Print, new Vector3(-halfWidth, inner, -0.0026f), new Vector3(halfWidth, Radius * 0.94f, -0.002f));
            if (isNumbered)
            {
                Label(shapes, Print, degrees.ToString(CultureInfo.InvariantCulture), 0.0072f, Around(degrees, Radius * 0.81f, -0.0035f));
            }
        }
    }

    // It comes in from the bearing the wind blows from, and is drawn pointing north to be turned there.
    private Transform AddWindArrow(Shapes shapes)
    {
        Transform arrow = Shapes.Child("Wind", _dial!);
        shapes.Box("Shaft", arrow, Blue, new Vector3(-0.003f, Radius * 0.62f, -0.004f), new Vector3(0.003f, Radius * 0.93f, -0.003f));
        shapes.Triangle(
            "Head",
            arrow,
            Blue,
            new Vector2(0, Radius * 0.55f),
            new Vector2(-0.01f, Radius * 0.66f),
            new Vector2(0.01f, Radius * 0.66f),
            -0.004f,
            -0.003f);
        return arrow;
    }

    // Short, so that it never covers the wind arrow. The mark on the rim shows the bearing.
    private Transform AddNeedle(Shapes shapes)
    {
        Transform needle = Shapes.Child("Needle", _dial!);
        shapes.Triangle(
            "Point",
            needle,
            Red,
            new Vector2(0, Radius * 0.54f),
            new Vector2(-0.008f, 0),
            new Vector2(0.008f, 0),
            -0.005f,
            -0.0042f);
        shapes.Triangle(
            "Rim mark",
            needle,
            Red,
            new Vector2(0, Radius * 0.93f),
            new Vector2(-0.006f, Radius * 1.04f),
            new Vector2(0.006f, Radius * 1.04f),
            -0.006f,
            -0.0042f);
        shapes.Rod("Hub", _dial!, Brass, new Vector3(0, 0, -0.005f), new Vector3(0, 0, -0.0062f), 0.01f);
        return needle;
    }

    // Gold round both windows while the cursor is on one.
    private GameObject AddWindowFrames(Shapes shapes)
    {
        Transform frames = Shapes.Child("Under the cursor", _dial!);
        const float half = (float)WindWheelLayout.WindowHalfWidth + 0.003f;
        const float high = (float)WindWheelLayout.WindowHalfHeight + 0.003f;
        foreach (double middle in new[] { WindWheelLayout.HeadWindowY, WindWheelLayout.CrossWindowY })
        {
            float y = (float)middle;
            shapes.Box("Gold", frames, Lit, new Vector3(-half, y - high, -0.0064f), new Vector3(half, y + high, -0.003f));
        }

        frames.gameObject.SetActive(false);
        return frames.gameObject;
    }

    private TextMeshPro AddWindow(Shapes shapes, string title, float y)
    {
        const float half = (float)WindWheelLayout.WindowHalfWidth;
        const float high = (float)WindWheelLayout.WindowHalfHeight;
        shapes.Box("Frame", _dial!, Gilt, new Vector3(-half, y - high, -0.0066f), new Vector3(half, y + high, -0.003f));
        shapes.Box(
            "Window",
            _dial!,
            Dark,
            new Vector3(-half + 0.0015f, y - high + 0.0015f, -0.007f),
            new Vector3(half - 0.0015f, y + high - 0.0015f, -0.0066f));
        Label(shapes, Gilt, title, 0.0058f, new Vector3(0, y + (high * 0.5f), -0.0075f));
        return Label(shapes, Ivory, "", 0.0125f, new Vector3(0, y - (high * 0.33f), -0.0075f));
    }
}
