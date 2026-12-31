using Ballistics.Core;
using Il2Cpp;
using Il2CppFMODUnity;
using Il2CppTMPro;
using MelonLoader;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Ballistics.Mod;

/// <summary>
/// The crank calculator on its shelf by the artillery computer, with the card it fills in. Levers and the carriage
/// key are dragged, the crank is clicked, with Shift to go back, and a click on the result prints the card.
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
    private const float CardSize = 0.75f;
    // Smaller than life and to the right, to leave the left half to the book.
    private const float HeldScale = 0.694f;
    // A press that moves less than this many pixels, on a 1964 pixel high screen, is a click.
    private const float ClickPixels = 14;
    private static readonly string[] NoteTags = { "MainNotes", "MarkerNotes" };
    private static readonly (Key Key, char Letter)[] TypingKeys =
    {
        (Key.Digit0, '0'), (Key.Digit1, '1'), (Key.Digit2, '2'), (Key.Digit3, '3'), (Key.Digit4, '4'),
        (Key.Digit5, '5'), (Key.Digit6, '6'), (Key.Digit7, '7'), (Key.Digit8, '8'), (Key.Digit9, '9'),
        (Key.Numpad0, '0'), (Key.Numpad1, '1'), (Key.Numpad2, '2'), (Key.Numpad3, '3'), (Key.Numpad4, '4'),
        (Key.Numpad5, '5'), (Key.Numpad6, '6'), (Key.Numpad7, '7'), (Key.Numpad8, '8'), (Key.Numpad9, '9'),
        (Key.Period, '.'), (Key.NumpadPeriod, '.'), (Key.Comma, '.'),
    };

    private readonly HandCard _card;
    private readonly CrankMachine _machine = new();
    private readonly SheetEntry _entry = new();
    private readonly float[] _shownLevers = new float[CrankMachine.LeverCount];
    private readonly float[] _shownResult = new float[CrankMachine.ResultDigits];
    private readonly float[] _resultGoal = new float[CrankMachine.ResultDigits];
    private readonly float[] _shownTurns = new float[CrankMachine.TurnDigits];
    private readonly float[] _turnsGoal = new float[CrankMachine.TurnDigits];
    private readonly float[] _wings = new float[2];
    private readonly float[] _wingGoals = new float[2];
    private CalculatorModel? _model;
    private CardModel? _cardModel;
    private Shapes? _shapes;
    // Under the line of the clipboard that a click would take.
    private GameObject? _underline;
    private StudioEventEmitter? _clunk;
    private StudioEventEmitter? _roll;
    private readonly ScrollGate _scrolls = new();
    private Drag? _drag;
    // Where the carriage is while its key is being dragged, between places.
    private float _draggedCarriage;
    private float _shownCarriage;
    private float _shownCrank;
    private int _crankTurns;
    private float _tilt;

    private readonly ClipboardDock _dock;

    public CalculatorItem(MelonLogger.Instance log, HandCard card)
        : base(log)
    {
        _card = card;
        _dock = new ClipboardDock(log);
    }

    /// <summary>Puts the clipboard on the right page while the calculator is up. Call after the game's animations.</summary>
    public void LateUpdate()
    {
        // Held until the calculator has settled, so that the page doesn't ride along with it.
        if (IsHeld && !IsMoving && _cardModel != null)
        {
            _dock.Hold(_cardModel.Root);
        }
        else
        {
            _dock.Release();
        }
    }

    public CrankMachine Machine => _machine;

    /// <summary>What is being typed on the worksheet.</summary>
    public SheetEntry Entry => _entry;

    protected override string Name => "Crank calculator";

    // Under the firing table book, well back on the desk.
    protected override Vector3 RestingPlace => new(-3.607f, -0.52f, -16.009f);

    protected override float RestingSize => 1;

    protected override Vector3 HeldPosition => new(0.170f, -0.036f, 0.44f);

    protected override float HeldSize => HeldScale;

    protected override (Vector3 Middle, Vector3 Size)? ClickBox => (new Vector3(0, 0.07f, -0.02f), new Vector3(0.42f, 0.16f, 0.20f));

    // Wide enough to lie behind the card too, so that the cursor changes over it.
    protected override Vector3 ShieldSize => new(0.95f / HeldScale, 0.02f, 0.7f / HeldScale);

    private enum DragKind
    {
        Lever,
        ShiftKey,
        Note,
    }

    /// <summary>Something the mouse button is held down on.</summary>
    private sealed class Drag
    {
        public DragKind Kind { get; init; }

        public int Index { get; init; }

        public Vector2 Start { get; init; }

        public string Text { get; init; } = "";

        public float Travelled { get; set; }
    }

    /// <summary>Call every frame.</summary>
    /// <param name="isAvailable">True while a mission runs.</param>
    public void Update(bool isAvailable)
    {
        if (!Prepare(isAvailable))
        {
            return;
        }

        HandleMouse();
        Animate();
        _cardModel!.Root.gameObject.SetActive(IsHeld);
        if (IsHeld)
        {
            HandleTyping();
            SheetField hovered = Cursor == null ? SheetField.None : CardAt(Cursor.Value).Field;
            _cardModel.Show(_card, GameState.Conditions, _entry, hovered);
        }
        else
        {
            // Esc puts the machine down without telling us, and what was typed still counts.
            _entry.Commit(_card);
        }
    }

    public override void PutBack()
    {
        _drag = null;
        base.PutBack();
    }

    protected override GameObject BuildContents(Transform pageSpace, Transform stand, Shapes shapes)
    {
        _model = new CalculatorModel(pageSpace, shapes);
        _cardModel = new CardModel(pageSpace, shapes);
        _shapes = shapes;
        // At the left while held, where it was drawn. From the camera it is at -0.28, 0.026, whatever the item's size.
        _cardModel.Root.localPosition = (new Vector3(-0.2815f, 0.026f, 0.43f) - HeldPosition) / HeldScale;
        _cardModel.Root.localScale = Vector3.one * (CardSize / HeldScale);
        _cardModel.Root.gameObject.SetActive(false);
        _clunk = CopySound("FMOD move hit limit", pageSpace);
        _roll = CopySound("FMOD SFX_Rolling_Counter_One_Shot", pageSpace);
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

    private void HandleTyping()
    {
        Keyboard keyboard = Keyboard.current;
        if (_entry.Field == SheetField.None || keyboard == null)
        {
            return;
        }

        foreach ((Key key, char letter) in TypingKeys)
        {
            if (keyboard[key].wasPressedThisFrame)
            {
                _entry.Type(letter);
                Tick(_cardModel!.Root);
            }
        }

        if (keyboard[Key.Backspace].wasPressedThisFrame)
        {
            _entry.Backspace();
        }

        if (keyboard[Key.Enter].wasPressedThisFrame || keyboard[Key.NumpadEnter].wasPressedThisFrame)
        {
            PressEnter();
        }
    }

    /// <summary>Writes down what was typed. Enter on the elevation prints the card, as the result does.</summary>
    public void PressEnter()
    {
        if (_entry.Commit(_card) == SheetField.Elevation)
        {
            PrintCard();
        }
    }

    private void HandleMouse()
    {
        if (!IsHeld || IsMoving || Cursor == null)
        {
            _drag = null;
            ShowPointer(Pointer.Normal);
            HideUnderline();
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

        ShowPointer(PointerAt(screen));
        UnderlineNote(screen);
    }

    /// <summary>A hand over what can be worked, and arrows while it is being dragged.</summary>
    public Pointer PointerAt(Vector2 screen)
    {
        if (_drag != null)
        {
            return _drag.Kind == DragKind.Lever ? Pointer.DragUpDown : Pointer.Drag;
        }

        string? note = NoteAt(screen);
        if (note != null)
        {
            // Only a measurement can be taken from the clipboard.
            return MapMeasurement.Read(note) != null ? Pointer.Pencil : Pointer.Normal;
        }

        CardHit onCard = CardAt(screen);
        if (onCard.Spot != CardSpot.Outside)
        {
            return onCard.Spot == CardSpot.Field ? Pointer.Pencil : Pointer.Normal;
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
        // A click anywhere finishes what was being typed.
        _entry.Commit(_card);

        // The clipboard is in front of everything, so it comes first. A click beside a line on it does nothing.
        string? note = NoteAt(screen);
        if (note != null)
        {
            _drag = new Drag { Kind = DragKind.Note, Start = screen, Text = note };
            return;
        }

        // The rest of the clipboard's page is the game's to work.
        if (_dock.IsDocked && TryFindOn(_cardModel!.Root, screen, out Vector2 onBook) &&
            ClipboardDock.IsOnRightPage(onBook.x, onBook.y))
        {
            return;
        }

        CardHit onCard = CardAt(screen);
        if (onCard.Spot == CardSpot.Field)
        {
            _entry.Start(onCard.Field);
            return;
        }

        if (onCard.Spot == CardSpot.Card)
        {
            return;
        }

        CalculatorHit hit = ControlAt(screen);
        switch (hit.Control)
        {
            case CalculatorControl.Lever:
                _drag = new Drag { Kind = DragKind.Lever, Index = hit.Lever, Start = screen };
                Move(screen);
                break;
            case CalculatorControl.Crank:
                Turn(isShifted ? -1 : 1);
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
            case DragKind.Note when isClick || CardAt(screen).Spot != CardSpot.Outside:
                MapMeasurement? measurement = MapMeasurement.Read(drag.Text);
                if (measurement != null)
                {
                    _card.Measure(measurement);
                    Play(_clunk);
                }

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

    /// <summary>Where a point of the card is on screen.</summary>
    public Vector2 ScreenPointOnCard(double x, double y)
    {
        return Eye!.WorldToScreenPoint(_cardModel!.Root.TransformPoint(new Vector3((float)x, (float)y, 0)));
    }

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
        Play(_clunk);
        Play(_roll);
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
        Play(_roll);
    }

    private void WriteAndPrint()
    {
        _card.WriteElevation(_machine.Reading);
        Play(_clunk);
        PrintCard();
    }

    private void PrintCard()
    {
        if (!_card.CanPrint)
        {
            return;
        }

        if (CardPrinter.Print(_card) == null)
        {
            Log.Warning("The card printer was not found, so no card was printed.");
            return;
        }

        Log.Msg($"Printed your card: {_card.ShellText}, charge {_card.ChargeText}, {_card.ElevationText} degrees.");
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

    private CardHit CardAt(Vector2 screen)
    {
        return TryFindOn(_cardModel!.Root, screen, out Vector2 point)
            ? CardLayout.Hit(point.x, point.y)
            : new CardHit(CardSpot.Outside);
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

    /// <summary>
    /// The line of the clipboard's notes under this point, empty between lines, or null off the clipboard.
    /// </summary>
    private string? NoteAt(Vector2 screen) => NoteAt(screen, out _, out _);

    // A line under a map line on the clipboard shows that it can be clicked.
    private void UnderlineNote(Vector2 screen)
    {
        string? note = NoteAt(screen, out TMP_Text? text, out TMP_LineInfo line);
        if (text == null || note == null || MapMeasurement.Read(note) == null)
        {
            HideUnderline();
            return;
        }

        if (_underline == null)
        {
            Vector3 half = Vector3.one * 0.5f;
            _underline = _shapes!.Box("Underline", text.transform, new Color(0.75f, 0.10f, 0.06f), -half, half);
        }

        // In the text's own units, whatever size the game draws its clipboard.
        float height = line.ascender - line.descender;
        float thickness = height * 0.09f;
        float left = line.lineExtents.min.x;
        float right = line.lineExtents.max.x;
        _underline.transform.SetParent(text.transform, false);
        _underline.transform.localRotation = Quaternion.identity;
        _underline.transform.localPosition = new Vector3((left + right) / 2, line.descender, -thickness);
        _underline.transform.localScale = new Vector3(right - left, thickness, thickness);
        _underline.SetActive(true);
    }

    private void HideUnderline()
    {
        if (_underline != null)
        {
            _underline.SetActive(false);
        }
    }

    private string? NoteAt(Vector2 screen, out TMP_Text? onText, out TMP_LineInfo onLine)
    {
        onText = null;
        onLine = default;
        string? found = null;
        foreach (string tag in NoteTags)
        {
            NotepadSection section = NotepadSection.ResolveByTag(tag);
            if (section == null || section.TargetText == null || !section.TargetText.isActiveAndEnabled)
            {
                continue;
            }

            TMP_Text text = section.TargetText;
            if (!TryFindOn(text.transform, screen, out Vector2 point) || !text.rectTransform.rect.Contains(point))
            {
                continue;
            }

            found ??= "";
            TMP_TextInfo letters = text.textInfo;
            for (int line = 0; line < letters.lineCount; line++)
            {
                TMP_LineInfo info = letters.lineInfo[line];
                if (point.y > info.ascender || point.y < info.descender)
                {
                    continue;
                }

                System.Text.StringBuilder words = new();
                for (int index = info.firstCharacterIndex; index <= info.lastCharacterIndex; index++)
                {
                    words.Append(letters.characterInfo[index].character);
                }

                string written = words.ToString().Trim();
                if (written.Length > 0)
                {
                    onText = text;
                    onLine = info;
                    return written;
                }
            }
        }

        return found;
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

        for (int place = 0; place < CrankMachine.ResultDigits; place++)
        {
            _shownResult[place] = Mathf.MoveTowards(_shownResult[place], _resultGoal[place], DialDigitsPerSecond * seconds);
            _model.SetResultDial(place, _shownResult[place]);
        }

        for (int place = 0; place < CrankMachine.TurnDigits; place++)
        {
            _shownTurns[place] = Mathf.MoveTowards(_shownTurns[place], _turnsGoal[place], DialDigitsPerSecond * seconds);
            _model.SetTurnDial(place, _shownTurns[place]);
        }

        // While its key is held the carriage follows the cursor, and let go it slides into the nearest place.
        bool isSliding = _drag != null && _drag.Kind == DragKind.ShiftKey;
        _shownCarriage = isSliding
            ? _draggedCarriage
            : Mathf.MoveTowards(_shownCarriage, _machine.Carriage, CarriagePlacesPerSecond * seconds);
        _model.SetCarriage(_shownCarriage);

        _shownCrank = Mathf.MoveTowards(_shownCrank, _crankTurns, TurnsPerSecond * seconds);
        _model.SetCrank(_shownCrank);

        for (int wing = 0; wing < _wings.Length; wing++)
        {
            _wings[wing] = Mathf.MoveTowards(_wings[wing], _wingGoals[wing], 2 * seconds);
            _model.SetWing(wing, _wings[wing]);
        }
    }
}
