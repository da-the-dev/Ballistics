using Ballistics.Core;
using Il2Cpp;
using Il2CppFMODUnity;
using Il2CppTMPro;
using MelonLoader;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Ballistics.Mod;

/// <summary>
/// The crank calculator on its shelf by the artillery computer. Levers and the carriage key are dragged, the crank is
/// circled with the cursor or clicked, with Shift to go back, and a click on the result prints the card.
/// </summary>
internal sealed class CalculatorItem : DeskItem
{
    // How fast things move on screen, per second.
    private const float LeverDigitsPerSecond = 45;
    private const float DialDigitsPerSecond = 24;
    private const float TurnsPerSecond = 2.2f;
    private const float CarriagePlacesPerSecond = 6;
    private const float HeldTilt = -32;
    private const float TiltDegreesPerSecond = 60;
    private const float HeldScale = 0.88f;
    // Where the machine's middle is held, as parts of the screen's height from the bottom: forward, and out of the
    // way of the book with only its top showing.
    private const float ForwardHeight = 0.25f;
    private const float AwayHeight = -0.135f;
    private const float HeldDistance = 0.44f;
    private const float ViewsPerSecond = 4;
    private const float SecondsBetweenTicks = 0.06f;
    // With the book left on the map there is nothing to make room for, and the machine is held as it used to be: full
    // size, a little right of the middle.
    private const float AloneRight = 0.055f;
    private const float AloneUp = -0.055f;
    // A press that moves less than this many pixels, on a 1964 pixel high screen, is a click.
    private const float ClickPixels = 14;
    private readonly HandCard _card;
    private readonly CrankMachine _machine = new();
    private readonly float[] _shownLevers = new float[CrankMachine.LeverCount];
    private readonly float[] _shownResult = new float[CrankMachine.ResultDigits];
    private readonly float[] _resultGoal = new float[CrankMachine.ResultDigits];
    private readonly float[] _shownTurns = new float[CrankMachine.TurnDigits];
    private readonly float[] _turnsGoal = new float[CrankMachine.TurnDigits];
    private readonly float[] _wings = new float[2];
    private readonly float[] _wingGoals = new float[2];
    private CalculatorModel? _model;
    private StudioEventEmitter? _clunk;
    private float _nextTick;
    private CrankSound? _squeak;
#if SELFTEST
    /// <summary>The fastest the crank's sound has been told it turns.</summary>
    public float Squeaked { get; private set; }
#endif
    // 1 with the machine forward and 0 with it out of the way.
    private float _forward = 1;
    private readonly ScrollGate _scrolls = new();
    private Drag? _drag;
    // Where the carriage is while its key is being dragged, between places.
    private float _draggedCarriage;
    private float _shownCarriage;
    private float _shownCrank;
    private int _crankTurns;
    private float _lastCrank;
    private float _tilt;

    private readonly HandBook _book;

    public CalculatorItem(MelonLogger.Instance log, HandCard card, HandBook book)
        : base(log)
    {
        _card = card;
        _book = book;
    }

    public CrankMachine Machine => _machine;

    /// <summary>Whether the book or this machine is brought forward.</summary>
    public DeskView View { get; private set; } = DeskView.Machine;

#if SELFTEST
    /// <summary>Holds a view for a picture, whatever the real cursor does.</summary>
    public DeskView? TestView { get; set; }
#endif

    protected override string Name => "Crank calculator";

    // Under the firing table book, well back on the desk.
    protected override Vector3 RestingPlace => new(-3.607f, -0.52f, -16.009f);

    protected override float RestingSize => 1;

    protected override Vector3 HeldPosition => new(0, (ForwardHeight - 0.5f) * ScreenHeight, HeldDistance);

    protected override float HeldSize => HeldScale;

    // The height of what is seen at the distance the machine is held, in metres, with the game's 60 degree lens.
    private static float ScreenHeight => 2 * HeldDistance * Mathf.Tan(30 * Mathf.Deg2Rad);

    protected override (Vector3 Middle, Vector3 Size)? ClickBox => (new Vector3(0, 0.07f, -0.02f), new Vector3(0.42f, 0.16f, 0.20f));

    // Wide enough to lie behind the card too, so that the cursor changes over it.
    protected override Vector3 ShieldSize => new(0.95f / HeldScale, 0.02f, 0.7f / HeldScale);

    private enum DragKind
    {
        Lever,
        ShiftKey,
        Crank,
    }

    /// <summary>Something the mouse button is held down on.</summary>
    private sealed class Drag
    {
        public DragKind Kind { get; init; }

        public int Index { get; init; }

        public Vector2 Start { get; init; }

        public float Travelled { get; set; }

        public bool IsShifted { get; init; }

        public CrankTurn? Turn { get; init; }
    }

    /// <summary>Call every frame.</summary>
    /// <param name="isAvailable">True while a mission runs.</param>
    public void Update(bool isAvailable)
    {
        if (!Prepare(isAvailable))
        {
            return;
        }

        ChooseView();
        HandleMouse();
        Animate();
    }

    public override void PutBack()
    {
        _drag = null;
        _squeak?.Stop();
        base.PutBack();
    }

    protected override GameObject BuildContents(Transform pageSpace, Transform stand, Shapes shapes)
    {
        _model = new CalculatorModel(pageSpace, shapes);
        _clunk = CopySound("FMOD move hit limit", pageSpace);
        _squeak = CrankSound.Find(pageSpace);
        if (_squeak == null)
        {
            Log.Warning("Not found in the game: the sound of a handwheel. The crank turns without it.");
        }
        // The desk goes where the calculator does: it is built with it and hidden with it.
        return GunneryDesk.Build(stand, shapes);
    }

    protected override void OnBuilt()
    {
        _drag = null;
        _tilt = 0;
        _crankTurns = 0;
        _shownCrank = 0;
        Settle();
        Log.Msg("The crank calculator is on the gunnery desk, to the right of the artillery computer.");
    }

    // The game's own sounds, played from where our machine is.
    internal static StudioEventEmitter? CopySound(string objectName, Transform parent)
    {
        foreach (UnityEngine.Object found in Resources.FindObjectsOfTypeAll(Il2CppInterop.Runtime.Il2CppType.Of<StudioEventEmitter>()))
        {
            StudioEventEmitter original = found.Cast<StudioEventEmitter>();
            if (original.gameObject.name == objectName)
            {
                StudioEventEmitter copy = Shapes.Child("Sound", parent).gameObject.AddComponent<StudioEventEmitter>();
                copy.EventReference = original.EventReference;
                return copy;
            }
        }

        return null;
    }

    /// <summary>The click of the gun's dials, for anything that moves a figure along.</summary>
    internal static void Tick(Transform place)
    {
        RuntimeManager.PlayOneShot("event:/Odometer_dials/odometerDials_play", place.position);
    }

    private static void Play(StudioEventEmitter? sound)
    {
        if (sound != null)
        {
            sound.Play();
        }
    }

    private void ChooseView()
    {
        // Each time it is picked up, the machine comes first, and without the book it is all there is.
        if (!IsHeld || _book.IsSetDown)
        {
            View = DeskView.Machine;
        }
        else if (Cursor != null)
        {
            View = DeskFocus.Next(View, Cursor.Value.y / Screen.height, IsPressed || _drag != null);
        }

#if SELFTEST
        View = TestView ?? View;
#endif
    }

    // Holds the machine lower while the book is forward, or as it was before the book if that is elsewhere.
    private void Lower()
    {
        _forward = IsHeld
            ? Mathf.MoveTowards(_forward, View == DeskView.Machine ? 1 : 0, ViewsPerSecond * Time.unscaledDeltaTime)
            : 1;
        bool isAlone = IsHeld && _book.IsSetDown;
        Transform pageSpace = _model!.Root.parent;
        Camera? camera = Eye;
        float right = isAlone ? AloneRight : 0;
        float up = isAlone
            ? AloneUp - HeldPosition.y
            : -(1 - _forward) * (ForwardHeight - AwayHeight) * ScreenHeight;
        _model.Root.localScale = Vector3.one * (isAlone ? 1 / HeldScale : 1);
        _model.Root.localPosition = camera == null || (up == 0 && right == 0)
            ? Vector3.zero
            : pageSpace.InverseTransformVector((camera.transform.up * up) + (camera.transform.right * right));
    }

    private void HandleMouse()
    {
        if (!IsHeld || IsMoving || Cursor == null)
        {
            _drag = null;
            ShowPointer(Pointer.Normal);
            return;
        }

        Vector2 screen = Cursor.Value;
        Mouse mouse = Mouse.current;
        float scrolled = mouse == null ? 0 : mouse.scroll.ReadValue().y;
        if (scrolled != 0 && _drag == null && _scrolls.Starts(Time.unscaledTime))
        {
            Scroll(screen, Math.Sign(scrolled));
        }

        if (_drag == null)
        {
            if (IsClick)
            {
                Keyboard keyboard = Keyboard.current;
                Press(screen, keyboard != null && keyboard.shiftKey.isPressed);
            }
        }
        else if (IsPressed)
        {
            Move(screen);
        }
        else
        {
            Release(screen);
        }

        // Off the machine's controls the cursor is the game's own.
        ShowPointer(PointerAt(screen));
    }

    /// <summary>A hand over what can be worked, and arrows while it is being dragged.</summary>
    public Pointer PointerAt(Vector2 screen)
    {
        if (_drag != null)
        {
            return _drag.Kind == DragKind.Lever ? Pointer.DragUpDown : Pointer.Drag;
        }

        return ControlAt(screen).Control is CalculatorControl.None or CalculatorControl.Body
            ? Pointer.Normal
            : Pointer.Hand;
    }

    /// <summary>The mouse button went down here.</summary>
    /// <param name="screen">Where.</param>
    /// <param name="isShifted">True while Shift is held, which turns the crank back.</param>
    public void Press(Vector2 screen, bool isShifted = false)
    {
        CalculatorHit hit = ControlAt(screen);
        bool isControl = hit.Control is not (CalculatorControl.None or CalculatorControl.Body);
        if (_book.IsUnder(screen))
        {
            // The book works its own clicks. The layout keeps it clear of the controls, so both at once is a fault.
            if (!isControl)
            {
                return;
            }

            Log.Warning($"The book claimed a click on the calculator's {hit.Control} at {screen.x:F0}, {screen.y:F0}.");
        }

        switch (hit.Control)
        {
            case CalculatorControl.Lever:
                _drag = new Drag { Kind = DragKind.Lever, Index = hit.Lever, Start = screen };
                Move(screen);
                break;
            case CalculatorControl.Crank:
                Vector2 hub = ScreenPointOf(CrankHub);
                _drag = new Drag
                {
                    Kind = DragKind.Crank,
                    Start = screen,
                    IsShifted = isShifted,
                    Turn = new CrankTurn(hub.x, hub.y, screen.x, screen.y),
                };
                break;
            case CalculatorControl.ShiftKey:
                _draggedCarriage = _machine.Carriage;
                _drag = new Drag { Kind = DragKind.ShiftKey, Index = _machine.Carriage, Start = screen };
                break;
            case CalculatorControl.ClearTurns:
                Clear(0);
                break;
            case CalculatorControl.ClearResult:
                Clear(1);
                break;
            case CalculatorControl.ResultWindow:
                WriteAndPrint();
                break;
            case CalculatorControl.None:
                PutBack();
                break;
        }
    }

    /// <summary>The mouse moved with the button down.</summary>
    public void Move(Vector2 screen)
    {
        if (_drag == null)
        {
            return;
        }

        _drag.Travelled = Math.Max(_drag.Travelled, (screen - _drag.Start).magnitude);
        switch (_drag.Kind)
        {
            case DragKind.Lever:
                SetLever(_drag.Index, NearestDigit(_drag.Index, screen.y));
                break;
            case DragKind.ShiftKey:
                SlideCarriage(_drag, screen);
                break;
            case DragKind.Crank:
                TurnBy(_drag.Turn!.Move(screen.x, screen.y));
                break;
        }
    }

    /// <summary>The mouse button came up here.</summary>
    public void Release(Vector2 screen)
    {
        Drag? drag = _drag;
        _drag = null;
        if (drag == null)
        {
            return;
        }

        bool isClick = drag.Travelled < ClickPixels * Screen.height / 1964f;
        switch (drag.Kind)
        {
            // A click moves the carriage on one place, and round to the start from the last. A drag has already
            // chosen the place, so the carriage only has to settle into it.
            case DragKind.ShiftKey when isClick:
                _machine.ShiftCarriage(1);
                Play(_clunk);
                break;
            case DragKind.Crank when isClick && !drag.Turn!.HasTurned:
                Turn(drag.IsShifted ? -1 : 1);
                break;
            case DragKind.Crank:
                TurnBy(drag.Turn!.Release());
                // The crank stays where the hand left it, and goes on from there to its rest.
                _shownCrank = _crankTurns + (float)(drag.Turn.Turns - Math.Round(drag.Turn.Turns));
                break;
        }
    }

    /// <summary>The wheel was rolled over this point, up being 1 and down -1.</summary>
    public void Scroll(Vector2 screen, int steps)
    {
        CalculatorHit hit = ControlAt(screen);
        switch (hit.Control)
        {
            case CalculatorControl.Lever:
                SetLever(hit.Lever, _machine.Lever(hit.Lever) + steps);
                break;
            case CalculatorControl.Crank:
                Turn(steps);
                break;
            case CalculatorControl.ShiftKey:
                _machine.ShiftCarriage(steps);
                Play(_clunk);
                break;
        }
    }

    /// <summary>Where a point of the machine is on screen. The self-test clicks there.</summary>
    public Vector2 ScreenPointOf(Point3 point)
    {
        Vector3 world = _model!.Root.TransformPoint(new Vector3((float)point.X, (float)point.Y, (float)point.Z));
        return Eye!.WorldToScreenPoint(world);
    }

    public int LitTurnPlace => _model!.LitTurnPlace;

    private void SetLever(int lever, int digit)
    {
        int before = _machine.Lever(lever);
        _machine.SetLever(lever, digit);
        if (_machine.Lever(lever) != before)
        {
            Tick(_model!.Root);
        }
    }

    private void Turn(int direction)
    {
        _machine.Crank(direction);
        _crankTurns += Math.Sign(direction);
        SetGoals(Math.Sign(direction));
    }

    private void TurnBy(int turns)
    {
        for (int turn = 0; turn < Math.Abs(turns); turn++)
        {
            Turn(Math.Sign(turns));
        }
    }

    private void Clear(int wing)
    {
        if (wing == 0)
        {
            _machine.ClearTurns();
        }
        else
        {
            _machine.ClearResult();
        }

        _wingGoals[wing] += 1;
        SetGoals(1);
    }

    private void WriteAndPrint()
    {
        _card.WriteElevation(_machine.Reading);
        Play(_clunk);
        _book.PrintCard();
    }

    private void SlideCarriage(Drag drag, Vector2 screen)
    {
        float width = ScreenPointOf(CalculatorLayout.ControlPoint(CalculatorControl.ShiftKey, 1)).x -
            ScreenPointOf(CalculatorLayout.ControlPoint(CalculatorControl.ShiftKey, 0)).x;
        _draggedCarriage = (float)CalculatorLayout.DraggedCarriage(drag.Index, screen.x - drag.Start.x, width);

        int nearest = Mathf.RoundToInt(_draggedCarriage);
        if (nearest != _machine.Carriage)
        {
            _machine.MoveCarriageTo(nearest);
            Play(_clunk);
        }
    }

    // The middle of the circle the handle goes round.
    private static Point3 CrankHub
    {
        get
        {
            Point3 handle = CalculatorLayout.ControlPoint(CalculatorControl.Crank, 0);
            return new Point3(handle.X, CalculatorLayout.DrumHeight, 0);
        }
    }

    private int NearestDigit(int lever, float screenY)
    {
        int nearest = 0;
        float closest = float.MaxValue;
        for (int digit = 0; digit <= 9; digit++)
        {
            float away = Math.Abs(ScreenPointOf(CalculatorLayout.LeverDigit(lever, digit)).y - screenY);
            if (away < closest)
            {
                closest = away;
                nearest = digit;
            }
        }

        return nearest;
    }

    private CalculatorHit ControlAt(Vector2 screen)
    {
        Camera? camera = Eye;
        if (camera == null)
        {
            return new CalculatorHit(CalculatorControl.Body, -1);
        }

        Ray ray = camera.ScreenPointToRay(screen);
        Vector3 origin = _model!.Root.InverseTransformPoint(ray.origin);
        Vector3 direction = _model.Root.InverseTransformDirection(ray.direction);
        return CalculatorLayout.Hit(
            new Point3(origin.x, origin.y, origin.z), new Point3(direction.x, direction.y, direction.z), _machine.Carriage);
    }

    // The dials turn the way the crank went: forwards rolls 9 on to 0, backwards 0 back to 9.
    private void SetGoals(int direction)
    {
        for (int place = 0; place < CrankMachine.ResultDigits; place++)
        {
            _resultGoal[place] = Goal(_resultGoal[place], CrankMachine.Digit(_machine.Result, place), direction);
        }

        for (int place = 0; place < CrankMachine.TurnDigits; place++)
        {
            _turnsGoal[place] = Goal(_turnsGoal[place], CrankMachine.Digit(_machine.Turns, place), direction);
        }
    }

    private static float Goal(float from, int digit, int direction)
    {
        float ahead = Mathf.Repeat((digit - from) * direction, 10);
        return from + (direction * ahead);
    }

    // Puts everything where the machine says, without the movement.
    private void Settle()
    {
        for (int lever = 0; lever < CrankMachine.LeverCount; lever++)
        {
            _shownLevers[lever] = _machine.Lever(lever);
            _model!.SetLever(lever, _shownLevers[lever]);
        }

        for (int place = 0; place < CrankMachine.ResultDigits; place++)
        {
            _resultGoal[place] = _shownResult[place] = CrankMachine.Digit(_machine.Result, place);
            _model!.SetResultDial(place, _shownResult[place]);
        }

        for (int place = 0; place < CrankMachine.TurnDigits; place++)
        {
            _turnsGoal[place] = _shownTurns[place] = CrankMachine.Digit(_machine.Turns, place);
            _model!.SetTurnDial(place, _shownTurns[place]);
        }

        _shownCarriage = _machine.Carriage;
        _model!.SetCarriage(_shownCarriage);
    }

    // In the hand the crank goes where the cursor takes it, and let go it finishes its turn by itself.
    private void AnimateCrank(float seconds)
    {
        CrankTurn? held = _drag?.Turn;
        if (held != null)
        {
            // The turns already counted are in _crankTurns, so only what is over is added.
            _shownCrank = _crankTurns + (float)(held.Turns - Math.Truncate(held.Turns));
        }
        else
        {
            _shownCrank = Mathf.MoveTowards(_shownCrank, _crankTurns, TurnsPerSecond * seconds);
        }

        _model!.SetCrank(_shownCrank);
        float speed = seconds > 0 ? Math.Abs(_shownCrank - _lastCrank) / seconds / TurnsPerSecond : 0;
        _lastCrank = _shownCrank;
        _squeak?.Update(speed);
#if SELFTEST
        Squeaked = Math.Max(Squeaked, _squeak?.Heard ?? 0);
#endif
    }

    private void Animate()
    {
        float seconds = Time.unscaledDeltaTime;
        _tilt = Mathf.MoveTowards(_tilt, IsHeld ? HeldTilt : 0, TiltDegreesPerSecond * seconds);
        _model!.Root.localRotation = Quaternion.Euler(_tilt, 0, 0);

        for (int lever = 0; lever < CrankMachine.LeverCount; lever++)
        {
            _shownLevers[lever] = Mathf.MoveTowards(_shownLevers[lever], _machine.Lever(lever), LeverDigitsPerSecond * seconds);
            _model.SetLever(lever, _shownLevers[lever]);
        }

        bool hasRolled = false;
        for (int place = 0; place < CrankMachine.ResultDigits; place++)
        {
            float before = _shownResult[place];
            _shownResult[place] = Mathf.MoveTowards(before, _resultGoal[place], DialDigitsPerSecond * seconds);
            hasRolled |= Mathf.Floor(before) != Mathf.Floor(_shownResult[place]);
            _model.SetResultDial(place, _shownResult[place]);
        }

        for (int place = 0; place < CrankMachine.TurnDigits; place++)
        {
            float before = _shownTurns[place];
            _shownTurns[place] = Mathf.MoveTowards(before, _turnsGoal[place], DialDigitsPerSecond * seconds);
            hasRolled |= Mathf.Floor(before) != Mathf.Floor(_shownTurns[place]);
            _model.SetTurnDial(place, _shownTurns[place]);
        }

        // The wheels click past their figures like the gun's dials. Many pass at once, so the clicks are spaced out to
        // sound like a train of gears and not one loud knock.
        if (hasRolled && Time.unscaledTime >= _nextTick)
        {
            _nextTick = Time.unscaledTime + SecondsBetweenTicks;
            Tick(_model.Root);
        }

        // While its key is held the carriage follows the cursor, and let go it slides into the nearest place.
        bool isSliding = _drag != null && _drag.Kind == DragKind.ShiftKey;
        _shownCarriage = isSliding
            ? _draggedCarriage
            : Mathf.MoveTowards(_shownCarriage, _machine.Carriage, CarriagePlacesPerSecond * seconds);
        _model.SetCarriage(_shownCarriage);

        AnimateCrank(seconds);
        Lower();

        for (int wing = 0; wing < _wings.Length; wing++)
        {
            _wings[wing] = Mathf.MoveTowards(_wings[wing], _wingGoals[wing], 2 * seconds);
            _model.SetWing(wing, _wings[wing]);
        }
    }
}
