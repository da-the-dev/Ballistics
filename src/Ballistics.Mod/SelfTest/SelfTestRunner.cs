using Ballistics.Core;
using Il2Cpp;
using Il2CppFMODUnity;
using Il2CppTMPro;
using MelonLoader;
using MelonLoader.Utils;
using UnityEngine;

namespace Ballistics.Mod.SelfTest;

/// <summary>
/// Checks the patches inside the running game, from the main menu, without loading a mission or writing a save.
/// It builds a hidden gun and computer and calls the game's own methods on them. Built only with -p:SelfTest=true.
/// </summary>
internal sealed class SelfTestRunner
{
    private const float SecondsBeforeStart = 15;
    private const int Charge = 3;
    private const float Elevation = 30;
    private const float Range = 10;

    private readonly MelonLogger.Instance _log;
    private readonly BallisticsMelon _melon;
    private readonly NotebookItem _notebook;
    private readonly CalculatorItem _calculator;
    private readonly HandBook _book;
    private uint? _bookHold;
    private readonly HandCard _card;
    private readonly GuideItem _guide;
    private readonly WindWheelItem _wheel;
    private readonly Station _station;
    private readonly StoryDirector _director;
    private readonly Queue<(float Seconds, Action Step)> _steps = new();
    private GameObject? _probe;
    private int _failures;
    private float _nextStep = SecondsBeforeStart;

    public SelfTestRunner(BallisticsMelon melon, NotebookItem notebook, CalculatorItem calculator, HandBook book, HandCard card, GuideItem guide, WindWheelItem wheel, Station station, StoryDirector director, ReportUnit report)
    {
        _melon = melon;
        _notebook = notebook;
        _calculator = calculator;
        _book = book;
        _card = card;
        _guide = guide;
        _wheel = wheel;
        _station = station;
        _director = director;
        _log = melon.LoggerInstance;

        // Each step waits for the seconds before it, so that animations can finish.
        _steps.Enqueue((0, Run));
        _steps.Enqueue((2, () =>
        {
            foreach (UnityEngine.Object found in Resources.FindObjectsOfTypeAll(Il2CppInterop.Runtime.Il2CppType.Of<Il2CppFMODUnity.StudioEventEmitter>()))
            {
                var emitter = found.Cast<Il2CppFMODUnity.StudioEventEmitter>();
                Transform at = emitter.transform;
                if (!at.name.Contains("Cog") && !at.name.Contains("heel"))
                {
                    continue;
                }

                string path = at.name;
                for (Transform above = at.parent; above != null; above = above.parent)
                {
                    path = above.name + "/" + path;
                }

                string parts = string.Join(" ", at.parent.GetComponents<Component>().Select(part => part.GetIl2CppType().Name));
                string own = string.Join(" ", at.GetComponents<Component>().Select(part => part.GetIl2CppType().Name));
                _log.Msg($"PROBE emitter {path} event={emitter.EventReference.Guid} params={emitter.Params?.Length} own=[{own}] parent=[{parts}]");
            }

            foreach (UnityEngine.Object found in Resources.FindObjectsOfTypeAll(Il2CppInterop.Runtime.Il2CppType.Of<FMODParameterSetter>()))
            {
                var setter = found.Cast<FMODParameterSetter>();
                string targets = setter.targetEmitters == null ? "null" : string.Join(",", setter.targetEmitters.Select(emitter => emitter == null ? "-" : emitter.name));
                _log.Msg($"PROBE setter {setter.name} under {setter.transform.parent?.name} param={setter.parameterName} " +
                    $"target={setter.target} emitters={targets} range={setter.fmodParamMin}..{setter.fmodParamMax} " +
                    $"input={setter.inputRangeMin}..{setter.inputRangeMax} property={setter.providerPropertyName}");
            }
        }
        ));
        _steps.Enqueue((1, PickUp));
        _steps.Enqueue((2, () => Check("The first time, the book is picked up closed", _notebook.IsHeld && !_notebook.IsOpen)));
        _steps.Enqueue((0.1f, () => Screenshot("closed")));
        _steps.Enqueue((1, _notebook.Open));
        _steps.Enqueue((2, () => Check("It opens at the notes", _notebook.IsOpen && _notebook.Spread == 0)));
        _steps.Enqueue((0.1f, () => Screenshot("notes")));
        _steps.Enqueue((1, () => _notebook.TurnTo(Notebook.SpreadOfTab(11))));
        _steps.Enqueue((0.2f, () => Screenshot("turning")));
        _steps.Enqueue((2, () => Check("A tab leads to its shell", !_notebook.IsTurning && _notebook.Spread == 32)));
        _steps.Enqueue((0.1f, () => _notebook.TurnTo(34)));
        _steps.Enqueue((2, () => Screenshot("table")));
        _steps.Enqueue((1, () => _notebook.TurnTo(33)));
        _steps.Enqueue((2, () => Check("Pages turn back", _notebook.Spread == 33)));
        _steps.Enqueue((0.1f, () => _notebook.TurnTo(1)));
        _steps.Enqueue((1.5f, () => Screenshot("wind")));
        _steps.Enqueue((0.5f, () => _notebook.TurnTo(33)));
        _steps.Enqueue((1.5f, CheckBookPointers));
        _steps.Enqueue((0.1f, CopyLines));
        _steps.Enqueue((0.1f, () => Screenshot("selection")));
        _steps.Enqueue((1.5f, CheckCopy));
        _steps.Enqueue((0.1f, _notebook.PutBack));
        _steps.Enqueue((0.1f, PressRealConsole));
        _steps.Enqueue((2, () => Check("The book goes back closed", !_notebook.IsHeld && !_notebook.IsOpen)));
        _steps.Enqueue((0.1f, _notebook.PickUp));
        _steps.Enqueue((3, () => Check("Picked up again, it opens where it was", _notebook.IsOpen && _notebook.Spread == 33)));
        _steps.Enqueue((0.1f, _notebook.PutBack));
        _steps.Enqueue((2, () => Check("It goes back again", !_notebook.IsHeld)));
        _steps.Enqueue((0.1f, FillCardFromBook));
        _steps.Enqueue((0.5f, _calculator.PickUp));
        _steps.Enqueue((2, () => Check("The calculator is picked up", _calculator.IsHeld)));
        _steps.Enqueue((0.1f, _calculator.PutBack));
        _steps.Enqueue((2, _wheel.PickUp));
        _steps.Enqueue((2, TurnTheWheel));
        _steps.Enqueue((1, () => Screenshot("wind-wheel")));
        _steps.Enqueue((0.5f, _wheel.PutBack));
        _steps.Enqueue((2, _calculator.PickUp));
        _steps.Enqueue((2, () => Check("The wheel goes back and the calculator comes up", !_wheel.IsHeld && _calculator.IsHeld)));
        _steps.Enqueue((0.1f, TakeMeasurement));
        _steps.Enqueue((0.5f, TypeOnTheSheet));
        _steps.Enqueue((2, () => Screenshot("worksheet-typing")));
        _steps.Enqueue((0.5f, FinishTyping));
        _steps.Enqueue((0.5f, TypeTheRest));
        _steps.Enqueue((1, () => Screenshot("worksheet-filled")));
        _steps.Enqueue((0.5f, () => _calculator.TestView = DeskView.Book));
        _steps.Enqueue((1.5f, () => Screenshot("desk-book")));
        _steps.Enqueue((0.5f, () => _calculator.TestView = DeskView.Machine));
        _steps.Enqueue((1.5f, WorkTheSum));
        _steps.Enqueue((2.5f, () => Screenshot("calculator")));
        _steps.Enqueue((0.5f, CheckPrintedCard));
        _steps.Enqueue((0.1f, ClickThePointers));
        _steps.Enqueue((0.1f, ShiftClickTheCrank));
        _steps.Enqueue((0.1f, DragTheKey));
        _steps.Enqueue((0.1f, CircleTheCrank));
        _steps.Enqueue((1, () => Check(
            $"The arrow's number is lit: place {_calculator.LitTurnPlace}",
            _calculator.LitTurnPlace == _calculator.Machine.Carriage)));
        _steps.Enqueue((0.5f, CheckPointers));
        _steps.Enqueue((0.1f, _calculator.PutBack));
        _steps.Enqueue((2, () => Check("The calculator goes back", !_calculator.IsHeld)));
        _steps.Enqueue((0.1f, () => _calculator.TestView = null));
        _steps.Enqueue((0.1f, () => HoldBook(true, false)));
        _steps.Enqueue((2, () => Screenshot("book-caps")));
        _steps.Enqueue((0.5f, () => HoldBook(true, true)));
        _steps.Enqueue((2, () => Screenshot("book-tab")));
        _steps.Enqueue((0.5f, () => Check("A box can be typed in away from the desk", TypeOnTheBook())));
        _steps.Enqueue((0.5f, () => HoldBook(false, false)));
        _steps.Enqueue((0.5f, _book.SetDownForTest));
        _steps.Enqueue((0.5f, LookAtMap));
        _steps.Enqueue((1.5f, () => Screenshot("book-table")));
        _steps.Enqueue((0.1f, () => Check("The book lies on the map station", _book.IsSetDown)));
        _steps.Enqueue((0.5f, () => UnityEngine.Object.Destroy(GameObject.Find("Desk camera"))));
        _steps.Enqueue((0.5f, _calculator.PickUp));
        _steps.Enqueue((1, () => Check("Without the book the calculator stays on the desk", !_calculator.IsHeld)));
        _steps.Enqueue((0.1f, () => Screenshot("thought")));
        _steps.Enqueue((0.5f, _book.PickBackUp));
        _steps.Enqueue((0.5f, ReleaseBook));
        _steps.Enqueue((0.1f, _guide.PickUp));
        _steps.Enqueue((2, () => Screenshot("guide-1")));
        for (int sheet = 2; sheet <= 4; sheet++)
        {
            string name = $"guide-{sheet}";
            int expected = sheet;
            _steps.Enqueue((0.5f, () => TurnTheGuide(expected)));
            _steps.Enqueue((1, () => Screenshot(name)));
        }
        _steps.Enqueue((0.5f, () => _guide.Click(false)));
        _steps.Enqueue((2, () => Check("The guide goes back", !_guide.IsHeld)));
        _steps.Enqueue((0.1f, LookFromStation));
        _steps.Enqueue((1, () => Screenshot("station")));
        _steps.Enqueue((0.1f, PrintWeather));
        _steps.Enqueue((1, LookAtDesk));
        _steps.Enqueue((1, () => Screenshot("rest")));
        // Its camera draws over the game's, so it must not outlive its one picture.
        _steps.Enqueue((0.5f, () => UnityEngine.Object.Destroy(GameObject.Find("Desk camera"))));
        _steps.Enqueue((13, CheckWeather));
        _steps.Enqueue((0.5f, UseStation));
        _steps.Enqueue((0.2f, CheckTheCameraGlides));
        _steps.Enqueue((2.5f, CheckWhereTheCameraEnds));
        _steps.Enqueue((0.1f, () => Screenshot("station-live")));
        _steps.Enqueue((0.5f, LookAtTheDesk));
        _steps.Enqueue((1, () => Screenshot("desk")));
        _steps.Enqueue((0.1f, LookAtTheLamp));
        _steps.Enqueue((1, () => Screenshot("lamp")));
        _steps.Enqueue((0.1f, ShowProbe));
        _steps.Enqueue((1, () => Screenshot("probe-1")));
        _steps.Enqueue((0.1f, MoveProbe));
        _steps.Enqueue((1, () => Screenshot("probe-2")));
        _steps.Enqueue((0.1f, CheckWhatWasBorrowed));
        _steps.Enqueue((0.1f, CheckTheLampHasItsBulb));
        _steps.Enqueue((0.1f, CheckTheDeskIsSolid));
        _steps.Enqueue((0.1f, CheckTheCanStandsOnTheDesk));
        new StoryChecks(_director, _station, _log, Check, Screenshot).Enqueue(_steps);
        new ReportChecks(report, _card, _notebook, _log, Check, Screenshot).Enqueue(_steps);
        _steps.Enqueue((1, () => _log.Msg($"SELFTEST finished with {_failures} failures.")));
        _steps.Enqueue((1, Application.Quit));
    }

    // A test shouldn't be heard. Muting the engine's top bus leaves the saved volume settings alone.
    private static void Mute()
    {
        if (RuntimeManager.HaveAllBanksLoaded)
        {
            RuntimeManager.GetBus("bus:/").setMute(true);
        }
    }

    // The game locks the pointer to its window. Whoever is at the Mac keeps it, as the test clicks in code.
    public static void FreeTheMouse()
    {
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }

    public void Update()
    {
        // Someone using the Mac takes the focus from the test's window, and the game then pauses itself, which stops
        // every animation. This is only ever a copy of the game.
        Application.runInBackground = true;
        FreeTheMouse();
        Mute();
        if (Time.timeScale == 0)
        {
            Time.timeScale = 1;
        }

        if (_steps.Count == 0 || Time.unscaledTime < _nextStep)
        {
            return;
        }

        try
        {
            _steps.Dequeue().Step();
        }
        // The test should report anything that goes wrong and still close the game.
        catch (Exception exception)
        {
            _failures++;
            _log.Error($"SELFTEST threw: {exception}");
        }

        if (_steps.Count > 0)
        {
            _nextStep = Time.unscaledTime + _steps.Peek().Seconds;
        }
    }

    // The menu is on another deck, so this looks at the artillery computer the way the player would.
    private void LookAtDesk()
    {
        Camera deskCamera = new GameObject("Desk camera").AddComponent<Camera>();
        deskCamera.CopyFrom(Camera.main);
        deskCamera.depth = 100;
        deskCamera.fieldOfView = 60;
        deskCamera.transform.position = new Vector3(-2.35f, 0.45f, -17.0f);
        deskCamera.transform.LookAt(new Vector3(-3.85f, -0.15f, -17.0f));
    }

    private void LookAtMap()
    {
        LookAtDesk();
        Transform surface = GameObject.Find("Tactical Map/Draggable Surface").transform;
        Transform eye = GameObject.Find("Desk camera").transform;
        eye.position = surface.position - (surface.forward * 1.2f);
        eye.rotation = Quaternion.LookRotation(surface.forward, Vector3.forward);
    }

    private void PickUp()
    {
        GameState.IsOn = true;
        _notebook.PickUp();
    }

    // Checked in one go, before the next frame reads the real mouse again.
    private void CheckBookPointers()
    {
        // The left page holds HE charge 3, and its seventh line is a row of the table.
        IReadOnlyList<FiringTableRow> rows = FiringTablePages.Page("HE", 3);
        string text = NotebookText.Table("HE", 3, rows);
        float left = (float)(-NotebookLayout.PageWidth / 2);
        Vector2 onRow = new(left, (float)NotebookLayout.LineY(text, 6));
        Vector2 onHeading = new(left, (float)NotebookLayout.LineY(text, 2));
        Check($"A pencil over a row: {_notebook.PointerAt(onRow)}", _notebook.PointerAt(onRow) == Pointer.Pencil);
        Check($"A hand over the heading: {_notebook.PointerAt(onHeading)}", _notebook.PointerAt(onHeading) == Pointer.Hand);
        _notebook.Hover(onRow);
        _notebook.ShowPointer(Pointer.Pencil);
        bool isPencil = false;
        foreach (UnityEngine.Object found in Resources.FindObjectsOfTypeAll(Il2CppInterop.Runtime.Il2CppType.Of<InteractableRuntimeCursorOverride>()))
        {
            InteractableRuntimeCursorOverride ours = found.Cast<InteractableRuntimeCursorOverride>();
            isPencil |= ours.gameObject.name == "Firing tables" && ours.HasHoverOverride;
        }

        Check("The game is given the pencil", isPencil);
    }

    private void CopyLines()
    {
        _notebook.ShowSelectionForTest(6, 8);
        Check("Lines can be copied", _notebook.CopyToClipboard("HE charge 3: 11 km = 18.70\u00b0"));
    }

    private void CheckCopy()
    {
        string notes = NotepadSection.ResolveByTag("MainNotes").TargetText.text;
        Check("The copy is on the clipboard", notes.Contains("HE charge 3: 11 km = 18.70\u00b0", StringComparison.Ordinal));
    }

    // Presses the button on the computer in the bunker, so that the game's compiled code calls the patches itself.
    // Calling the patched methods from here would also pass for ones that the game never calls.
    private void PressRealConsole()
    {
        ArtilleryComputer computer = UnityEngine.Object.FindFirstObjectByType<ArtilleryComputer>();
        FireMissionCardPrinter printer = UnityEngine.Object.FindFirstObjectByType<FireMissionCardPrinter>();
        int index = 0;
        while (printer.shellDefinitions[index].ShellId != "HE")
        {
            index++;
        }

        computer.rangeDial.accumulatedValue = 14;
        computer.powderChargeDial.accumulatedValue = Charge;
        printer.shellTypeDial.accumulatedValue = index;
        printer.bearingDial.accumulatedValue = 120;
        computer.OnCalculateButtonPressed();

        GameState.TryReadShell(printer.shellDefinitions[index], Charge, out Shell shell, out ChargeSpec spec);
        Solution solution = GameState.Solver.Solve(shell, spec, 14, 120, GameState.Conditions)!;
        Equal("The real computer's elevation", computer.lastValidElevation, solution.ElevationDegrees);
        Equal("The real flight time display", printer.timeToTargetCalculator.timeToTargetOdometer.targetNumber, solution.TimeSeconds);

        FireMissionCard card = UnityEngine.Object.FindFirstObjectByType<FireMissionCard>();
        if (card == null)
        {
            Check("The real console prints a card", false);
            return;
        }

        string bearing = solution.AimBearingDegrees.ToString(printer.bearingFormat, System.Globalization.CultureInfo.CurrentCulture);
        string seconds = solution.TimeSeconds.ToString(printer.timeToTargetFormat, System.Globalization.CultureInfo.CurrentCulture);
        _log.Msg($"SELFTEST info: card bearing '{card.savedBearingToTarget}', time '{card.savedTimeToTarget}', aim {solution.AimBearingDegrees:0.000}.");
        Check("The real card has the corrected bearing", card.savedBearingToTarget == bearing + printer.bearingSuffix && bearing != "120.0");
        Check("The real card has the flight time", card.savedTimeToTarget == seconds + printer.timeToTargetSuffix);
        UnityEngine.Object.Destroy(card.gameObject);
    }

    // A click on the 10 km row of the AP charge 3 page writes it on the card.
    private void FillCardFromBook()
    {
        GameState.IsOn = true;
        _card.Clear();
        _notebook.WriteOnCard(new NotebookPage("AP", 3), 4 + 10);
        _log.Msg($"SELFTEST info: card {_card.ShellText} {_card.ChargeText}, {_card.RowLabel} {_card.RowText}, gap {_card.GapText}.");
        Check("The row is on the card", _card.ShellText == "AP" && _card.RowLabel == "10 KM" && _card.RowText.Length > 0);
        NotepadSection.ResolveByTag("MarkerNotes").Write("87.3\u00b0 / 10.15km");
    }

    // Clicks the measurement on the clipboard. The menu keeps the clipboard out of sight, so it is brought into view
    // for the click and put back after.
    private void TakeMeasurement()
    {
        TMP_Text text = NotepadSection.ResolveByTag("MarkerNotes").TargetText;
        TMP_TextInfo letters = text.textInfo;
        if (!text.isActiveAndEnabled || letters.lineCount == 0)
        {
            Check("The clipboard's measurement is there to click", false);
            return;
        }

        TMP_LineInfo line = letters.lineInfo[letters.lineCount - 1];
        Vector3 onLine = new(text.rectTransform.rect.center.x, (line.ascender + line.descender) / 2, 0);
        _book.Press(_book.ScreenPointOnNotes(text, onLine));
        Check($"A clicked measurement goes on the card: {_card.RangeText}, {_card.BearingText}", _card.RangeText == "10.15 km" && _card.BearingText == "87.3");
        Check("The calculator stays up after a click on the clipboard", _calculator.IsHeld);
    }

    // The needle is dragged to a quarter turn past north, and the windows are clicked.
    private void TurnTheWheel()
    {
        _wheel.Press(_wheel.ScreenPointOf(0.6 * WindWheelLayout.Radius, 0));
        Check($"A click on the dial turns the needle: {_wheel.BearingDegrees}", Math.Abs(_wheel.BearingDegrees - 90) < 1);
        _wheel.Press(_wheel.ScreenPointOf(0, WindWheelLayout.HeadWindowY));
        WindShares wind = WindShares.On(GameState.Conditions, _wheel.BearingDegrees);
        Check($"The windows go on the card: {_card.HeadTimes} {_card.CrossTimes}", _card.HeadTimes == Math.Round(wind.Head, 1) && _card.CrossTimes == Math.Round(wind.Cross, 1));
    }

    // Types the head answer, then leaves the range box open for a screenshot.
    private void TypeOnTheSheet()
    {
        _card.TakeWind(new WindShares(0.9, 0.6));
        ClickSheet(CardLayout.X(100), CardLayout.LineY(SheetField.Head));
        Check($"A click on a line starts typing: {_book.Entry.Field}", _book.Entry.Field == SheetField.Head);
        TypeText("97");
        ClickSheet(CardLayout.X(100), CardLayout.LineY(SheetField.Range));
        Check($"The next click writes it down: {_card.HeadAnswer}", _card.HeadAnswer == 97);
        TypeText("1015");
        Check($"The figures fill the box from the right: '{_book.Entry.Cells}'", _book.Entry.Cells == "1015");
    }

    private void FinishTyping()
    {
        ClickSheet(0, CardLayout.Y(112));
        Check($"A typed range is written: {_card.RangeText}", _card.NewRange == 10.15 && _book.Entry.Field == SheetField.None);
    }

    // Fills the other boxes, leaving the elevation to the machine.
    private void TypeTheRest()
    {
        ClickSheet(0, CardLayout.LineY(SheetField.Cross));
        TypeText("28");
        _book.PressEnter();
        ClickSheet(0, CardLayout.LineY(SheetField.Bearing));
        TypeText("873");
        _book.PressEnter();
        Check($"Cross and bearing are written: {_card.CrossAnswer}, {_card.BearingText}", _card.CrossAnswer == 0.28 && _card.BearingText == "87.3");
    }

    private bool TypeOnTheBook()
    {
        ClickSheet(0, CardLayout.LineY(SheetField.Head));
        bool isTyping = _book.Entry.Field == SheetField.Head;
        _book.Entry.Cancel();
        return isTyping;
    }

    private void TypeText(string text)
    {
        foreach (char letter in text)
        {
            _book.Entry.Type(letter);
        }
    }

    private void ClickSheet(double x, double y) => _book.Press(_book.ScreenPointOnSheet(x, y));

    // Holds the clipboard as a player's keys would, for a picture of the book there.
    private void HoldBook(bool isRaised, bool isFocused)
    {
        ClipboardStateController controller = NotepadSection.ResolveByTag("MainNotes").TargetText
            .GetComponentInParent<ClipboardStateController>();
        ReleaseBook();
        _bookHold = controller.PushOverrideState(isRaised, isFocused, false, 1000);
    }

    private void ReleaseBook()
    {
        if (_bookHold != null)
        {
            NotepadSection.ResolveByTag("MainNotes").TargetText.GetComponentInParent<ClipboardStateController>()
                .CancelOverride(_bookHold.Value);
            _bookHold = null;
        }
    }

    private void ClickAt(Point3 point)
    {
        Vector2 screen = _calculator.ScreenPointOf(point);
        _calculator.Press(screen);
        _calculator.Release(screen);
    }

    private void Click(CalculatorControl control)
    {
        ClickAt(CalculatorLayout.ControlPoint(control, _calculator.Machine.Carriage));
    }

    private void SetLevers(int number)
    {
        for (int lever = 0; lever < CrankMachine.LeverCount; lever++)
        {
            ClickAt(CalculatorLayout.LeverDigit(lever, CrankMachine.Digit(number, lever)));
        }
    }

    // AP at 10.15 km, clicked through the machine's own controls.
    private void WorkTheSum()
    {
        SetLevers(1718);
        Check($"Levers clicked to 1718: {_calculator.Machine.Setting}", _calculator.Machine.Setting == 1718);
        Click(CalculatorControl.ShiftKey);
        Click(CalculatorControl.ShiftKey);
        Click(CalculatorControl.Crank);
        Click(CalculatorControl.ClearTurns);
        SetLevers(228);
        _calculator.Scroll(_calculator.ScreenPointOf(CalculatorLayout.ControlPoint(CalculatorControl.ShiftKey, 2)), -1);
        Click(CalculatorControl.Crank);
        _calculator.Scroll(_calculator.ScreenPointOf(CalculatorLayout.ControlPoint(CalculatorControl.ShiftKey, 1)), -1);
        for (int turn = 0; turn < 5; turn++)
        {
            Click(CalculatorControl.Crank);
        }

        CrankMachine machine = _calculator.Machine;
        Check($"The machine reads {machine.Result} after {machine.Turns} turns", machine.Result == 175220 && machine.Turns == 15);
        Click(CalculatorControl.ResultWindow);
        Check($"The card has the elevation: {_card.ElevationText}", _card.ElevationText == "17.52");
        Check("The calculator is still held", _calculator.IsHeld);
    }

    private void CheckPrintedCard()
    {
        FireMissionCardPrinter printer = UnityEngine.Object.FindFirstObjectByType<FireMissionCardPrinter>();
        if (printer.spawnedCardInstances == null || printer.spawnedCardInstances.Count == 0)
        {
            Check("A card came out of the printer", false);
            return;
        }

        // The real console's test card was destroyed, and its place in the list is left empty.
        GameObject instance = printer.spawnedCardInstances[printer.spawnedCardInstances.Count - 1];
        if (instance == null)
        {
            Check("A card came out of the printer", false);
            return;
        }

        FireMissionCard paper = instance.GetComponentInChildren<FireMissionCard>(true);
        _log.Msg($"SELFTEST info: printed '{paper.savedShellType}' '{paper.savedPowderCharge}' '{paper.savedGunElevation}' '{paper.savedDistanceToTarget}' '{paper.savedBearingToTarget}'.");
        Check("The printed card has the elevation", paper.savedGunElevation.StartsWith("17", StringComparison.Ordinal) && paper.savedGunElevation.EndsWith('\u00b0'));
        Check("The printed card has the range and bearing", paper.savedDistanceToTarget.EndsWith("km", StringComparison.Ordinal) && paper.savedBearingToTarget.StartsWith("87", StringComparison.Ordinal));
        printer.spawnedCardInstances.Remove(instance);
        UnityEngine.Object.Destroy(instance);
    }

    // Drags the carriage key two places right, and then far to the left.
    private void DragTheKey()
    {
        float width = _calculator.ScreenPointOf(CalculatorLayout.ControlPoint(CalculatorControl.ShiftKey, 1)).x -
            _calculator.ScreenPointOf(CalculatorLayout.ControlPoint(CalculatorControl.ShiftKey, 0)).x;
        DragKeyBy(width * 2.2f);
        Check($"The key drags two places: {_calculator.Machine.Carriage}", _calculator.Machine.Carriage == 2);
        DragKeyBy(width * -6);
        Check($"And stops at the far left: {_calculator.Machine.Carriage}", _calculator.Machine.Carriage == 0);
    }

    private void DragKeyBy(float across)
    {
        Vector2 start = _calculator.ScreenPointOf(
            CalculatorLayout.ControlPoint(CalculatorControl.ShiftKey, _calculator.Machine.Carriage));
        _calculator.Press(start);
        for (int step = 1; step <= 10; step++)
        {
            _calculator.Move(start + new Vector2(across * step / 10, 0));
        }

        _calculator.Release(start + new Vector2(across, 0));
    }

    // Checked in one go, before the next frame reads the real mouse again.
    private void CheckPointers()
    {
        Vector2 key = _calculator.ScreenPointOf(
            CalculatorLayout.ControlPoint(CalculatorControl.ShiftKey, _calculator.Machine.Carriage));
        Check("The book does not claim the carriage key", !_book.IsUnder(key));
        Vector2 lever = _calculator.ScreenPointOf(CalculatorLayout.LeverDigit(2, 5));
        Check($"A hand over a lever: {_calculator.PointerAt(lever)}", _calculator.PointerAt(lever) == Pointer.Hand);
        Vector2 empty = new(Screen.width * 0.97f, Screen.height * 0.97f);
        Check($"The ordinary cursor off the machine: {_calculator.PointerAt(empty)}", _calculator.PointerAt(empty) == Pointer.Normal);
        _calculator.Press(lever);
        Check($"Arrows while a lever is held: {_calculator.PointerAt(lever)}", _calculator.PointerAt(lever) == Pointer.DragUpDown);
        _calculator.ShowPointer(Pointer.DragUpDown);
        bool isSet = false;
        foreach (UnityEngine.Object found in Resources.FindObjectsOfTypeAll(Il2CppInterop.Runtime.Il2CppType.Of<InteractableRuntimeCursorOverride>()))
        {
            InteractableRuntimeCursorOverride ours = found.Cast<InteractableRuntimeCursorOverride>();
            isSet |= ours.gameObject.name == "Crank calculator" && ours.HasHoverOverride;
        }

        Check("The game is given the cursor's picture", isSet);
        _calculator.Release(lever);
    }

    private void TurnTheGuide(int expected)
    {
        Vector2 middle = new(Screen.width / 2f, Screen.height / 2f);
        Check("The guide is held in the middle of the view", _guide.IsHeld && _guide.IsOnPaper(middle));
        _guide.Click(true);
        Check($"A click turns to the next sheet: {_guide.Sheet + 1}", _guide.Sheet + 1 == expected);
    }

    private void LookFromStation()
    {
        CameraZoneTrigger? trigger = _station.Trigger;
        Check("The station is built", trigger != null && trigger.zoneCamera != null && trigger.zoneCamera.name == "Zone Camera" && trigger.zoneCamera.transform.parent.name == "Ballistics station");
        Camera camera = new GameObject("Station view").AddComponent<Camera>();
        camera.CopyFrom(Camera.main);
        camera.depth = 101;
        camera.fieldOfView = 60;
        camera.transform.position = Station.ViewFrom;
        camera.transform.LookAt(Station.ViewAt);
    }

    // Switches the station on with the game's own code, as pressing E there would.
    private void UseStation()
    {
        UnityEngine.Object.Destroy(GameObject.Find("Station view"));
        CameraZoneTrigger trigger = _station.Trigger!;
        trigger.ForceActivateImmediate();
        Check($"The station switches on: {trigger.consoleActive}", trigger.consoleActive);
    }

    private void CheckTheCameraGlides()
    {
        float away = Vector3.Distance(Camera.main.transform.position, Station.ViewFrom);
        Check($"The camera is still on its way: {away:0.00} m to go", away > 0.02f);
    }

    private void CheckWhereTheCameraEnds()
    {
        foreach (UnityEngine.Object found in Resources.FindObjectsOfTypeAll(Il2CppInterop.Runtime.Il2CppType.Of<CameraZoneTrigger>()))
        {
            CameraZoneTrigger zone = found.Cast<CameraZoneTrigger>();
            if (zone.zoneCamera != null && zone.zoneCamera.activeInHierarchy)
            {
                _log.Msg($"SELFTEST info: zone under '{zone.transform.parent.name}' is showing '{zone.zoneCamera.name}' at {zone.zoneCamera.transform.position}, active {zone.consoleActive}.");
            }
        }

        _log.Msg($"SELFTEST info: the view is at {Camera.main.transform.position}, looking {Camera.main.transform.forward}.");
        float away = Vector3.Distance(Camera.main.transform.position, Station.ViewFrom);
        Check($"The view ends at the station: {away:0.00} m off", away < 0.05f);
    }

    // From where the player walks up to it.
    private void LookAtTheDesk()
    {
        Camera camera = new GameObject("Desk view").AddComponent<Camera>();
        camera.CopyFrom(Camera.main);
        camera.depth = 102;
        camera.fieldOfView = 60;
        camera.transform.position = new Vector3(-2.05f, 0.12f, -14.85f);
        camera.transform.LookAt(new Vector3(-3.72f, -0.62f, -16.02f));
    }

    private void LookAtTheLamp()
    {
        Camera camera = new GameObject("Lamp view").AddComponent<Camera>();
        camera.CopyFrom(Camera.main);
        camera.depth = 103;
        camera.fieldOfView = 50;
        camera.transform.position = new Vector3(-2.7f, 0.75f, -15.25f);
        camera.transform.LookAt(new Vector3(-3.6f, 0.05f, -15.92f));
    }

    // A checkerboard on the computer's enamel, seen before and after it moves. If the squares stay put while the cube
    // moves, the game's shader paints from the world, and its textures would slide on anything picked up.
    private void ShowProbe()
    {
        Texture2D squares = new(8, 8) { filterMode = FilterMode.Point };
        for (int x = 0; x < 8; x++)
        {
            for (int y = 0; y < 8; y++)
            {
                squares.SetPixel(x, y, (x + y) % 2 == 0 ? Color.white : Color.red);
            }
        }

        squares.Apply();
        _probe = GameObject.CreatePrimitive(PrimitiveType.Cube);
        _probe.transform.position = new Vector3(-2.9f, -0.2f, -15.9f);
        _probe.transform.localScale = Vector3.one * 0.3f;
        Material enamel = new(GameProps.FindMaterial("Artistic black")!);
        enamel.SetTexture("_TriplanarAlbedo", squares);
        enamel.SetColor("_Color", Color.white);
        _probe.GetComponent<MeshRenderer>().sharedMaterial = enamel;

        Camera camera = new GameObject("Probe view").AddComponent<Camera>();
        camera.CopyFrom(Camera.main);
        camera.depth = 104;
        camera.fieldOfView = 40;
        camera.transform.position = new Vector3(-1.9f, 0.1f, -15.9f);
        camera.transform.LookAt(_probe.transform.position);
    }

    private void MoveProbe() => _probe!.transform.position += new Vector3(0, 0.04f, 0.07f);

    private void CheckWhatWasBorrowed()
    {
        Check($"Everything borrowed from the game was found {string.Join(", ", GameProps.Missing)}", GameProps.Missing.Count == 0);
    }

    private void CheckTheLampHasItsBulb()
    {
        Transform? bulb = GameObject.Find("Ballistics gunnery desk")?.transform.Find("Lamp/Light Bulb");
        Check("The desk's lamp has its bulb", bulb != null);
    }

    // The can sits on the desk top, and no pencil comes out of its bottom.
    private void CheckTheCanStandsOnTheDesk()
    {
        const float deskTop = -0.536f;
        Transform desk = GameObject.Find("Ballistics gunnery desk").transform;
        Transform turret = desk.parent.parent;
        foreach (string name in new[] { "can", "pencil_red", "pencil_yellow", "pencil_white", "compass" })
        {
            Transform copy = desk.Find(name);
            float low;
            if (name == "can")
            {
                // The game's box for this one is ten metres wide, so go by the mesh's base, which is its origin.
                low = turret.InverseTransformPoint(copy.position).y - deskTop;
            }
            else
            {
                low = turret.InverseTransformPoint(copy.GetComponent<MeshRenderer>().bounds.min).y - deskTop;
            }

            Check(
                $"{name} starts {low:0.000} above the desk",
                low > -0.008f && low < 0.01f);
        }
    }

    // Something the player's size, coming from where they stand, is stopped by the desk's unseen box.
    private void CheckTheDeskIsSolid()
    {
        GameObject desk = GameObject.Find("Ballistics gunnery desk");
        Transform turret = desk.transform.parent.parent;
        Transform solid = desk.transform.Find("Solid");
        BoxCollider box = solid.GetComponent<BoxCollider>();
        Check($"The desk has a box on layer {solid.gameObject.layer}", box != null);

        // The texture check's block is solid and stands in the way.
        UnityEngine.Object.DestroyImmediate(_probe);

        // The player's own kind of body, on their layer, walked straight at the desk.
        GameObject walker = new("Walker") { layer = 2 };
        walker.transform.position = turret.TransformPoint(new Vector3(-2.8f, -0.7f, -15.92f));
        CharacterController body = walker.AddComponent<CharacterController>();
        body.radius = 0.2f;
        body.height = 1.3f;
        body.stepOffset = 0.7f;
        Physics.SyncTransforms();
        for (int step = 0; step < 20; step++)
        {
            body.Move(turret.TransformDirection(Vector3.left) * 0.05f);
        }

        float reached = turret.InverseTransformPoint(walker.transform.position).x;
        UnityEngine.Object.Destroy(walker);
        Check($"The player is stopped at the desk, at {reached:0.00}", reached > -3.3f && reached < -3.1f);

        DynamicCursorManager cursor = UnityEngine.Object.FindFirstObjectByType<DynamicCursorManager>();
        int clicked = cursor.interactableLayers.value | cursor.cursorBlockerLayers.value;
        Check("Clicks pass through the desk's box", (clicked & (1 << solid.gameObject.layer)) == 0);
    }

    // A click on each lever's pointer sets that lever and no other.
    private void ClickThePointers()
    {
        int right = 0;
        for (int lever = 0; lever < CrankMachine.LeverCount; lever++)
        {
            _calculator.Machine.SetLever(lever, 0);
        }

        for (int lever = 0; lever < CrankMachine.LeverCount; lever++)
        {
            Point3 pointer = CalculatorLayout.LeverDigit(lever, 4);
            ClickAt(pointer with { X = pointer.X - 0.0135 });
            right += _calculator.Machine.Lever(lever) == 4 ? 1 : 0;
        }

        Check($"A click on a pointer works its own lever: {right} of 6", right == CrankMachine.LeverCount);
    }

    // A click turns the crank and adds, and with Shift it takes away. The counter's lit number follows the carriage.
    private void ShiftClickTheCrank()
    {
        Click(CalculatorControl.ClearResult);
        long setting = _calculator.Machine.Setting;
        int carriage = _calculator.Machine.Carriage;
        long worth = (long)Math.Pow(10, carriage);
        Vector2 crank = _calculator.ScreenPointOf(CalculatorLayout.ControlPoint(CalculatorControl.Crank, carriage));
        _calculator.Press(crank);
        _calculator.Release(crank);
        Check($"A click adds: {_calculator.Machine.Result}", _calculator.Machine.Result == setting * worth);
        _calculator.Press(crank, isShifted: true);
        _calculator.Release(crank);
        Check($"A Shift-click takes away: {_calculator.Machine.Result}", _calculator.Machine.Result == 0);
    }

    private void CircleTheCrank()
    {
        Click(CalculatorControl.ClearResult);
        CrankMachine machine = _calculator.Machine;
        long expected = 2 * machine.Setting * (long)Math.Pow(10, machine.Carriage);
        Vector2 hub = _calculator.ScreenPointOf(new Point3(
            CalculatorLayout.ControlPoint(CalculatorControl.Crank, 0).X, CalculatorLayout.DrumHeight, 0));
        Vector2 start = _calculator.ScreenPointOf(CalculatorLayout.ControlPoint(CalculatorControl.Crank, 0));
        Vector2 arm = start - hub;
        _calculator.Press(start);
        // Twice round clockwise.
        for (int step = 1; step <= 16; step++)
        {
            _calculator.Move(hub + (Vector2)(Quaternion.Euler(0, 0, -45 * step) * arm));
        }

        _calculator.Release(start);
        Check($"Circling the crank twice adds twice: {machine.Result}", machine.Result == expected);
    }

    private void PrintWeather()
    {
        Teleprinter printer = OrdersPrinter.FindPrinter();
        _log.Msg($"SELFTEST info: the printer is under '{printer.transform.parent.name}'.");
        Check("The wind goes to High Command's printer", printer.transform.parent.name == "Teleprinter HQ");
        // Orders like a mission's, which should come out with the wind in them.
        GameState.MissionForTest = "Mission Chill";
        Il2CppSystem.Collections.Generic.List<string> orders = new();
        orders.Add("<i><b><smallcaps>High Command</smallcaps> to <smallcaps>Iron Nest:</smallcaps></b></i>\nFire at will.\n.\n<i><b><smallcaps>Glory to Castile!</smallcaps></b></i>");
        printer.SubmitLines("Self-test", orders.Cast<Il2CppSystem.Collections.Generic.IEnumerable<string>>());
        printer.TryStart();
    }

    private void CheckWeather()
    {
        Teleprinter printer = OrdersPrinter.FindPrinter();
        _log.Msg($"SELFTEST info: running {printer._isRunning}, waiting {printer._pendingJobs.Count}, paper: {printer._currentFullRich}");
        string paper = printer._currentFullRich ?? "";
        int wind = paper.IndexOf("WIND 8 M/S FROM 175 DEGREES (SOUTH)", StringComparison.Ordinal);
        Check("The wind is in the orders", wind > 0 && wind < paper.IndexOf("Glory", StringComparison.Ordinal));
        Check("The wind is there once", wind == paper.LastIndexOf("WIND 8", StringComparison.Ordinal));
        Check("The printer has stopped", !printer._isRunning && printer._pendingJobs.Count == 0);
    }

    private static void Screenshot(string name)
    {
        ScreenCapture.CaptureScreenshot(
            Path.Combine(MelonLoader.Utils.MelonEnvironment.UserDataDirectory, "Ballistics", $"selftest-{name}.png"));
    }

    private void Run()
    {
        bool wasOn = GameState.IsOn;
        try
        {
            CheckPatches();
        }
        // The test should report anything that goes wrong and still close the game.
        catch (Exception exception)
        {
            _failures++;
            _log.Error($"SELFTEST threw: {exception}");
        }

        GameState.IsOn = wasOn;
        GameState.CalmForTest = false;
    }

    private void CheckPatches()
    {
        ShellDefinition definition = FindShell("HE");
        GameObject root = new("BallisticsSelfTest");
        // Inactive, so that the game's own Awake and Update methods leave these half-built objects alone.
        root.SetActive(false);

        TurretController turret = root.AddComponent<TurretController>();
        turret.maxBarrelElevation = 60;
        turret.invertCompassBearing = true;
        turret.compassBearingOffset = 0;

        ShellBlueprint blueprint = root.AddComponent<ShellBlueprint>();
        blueprint.shellDefinition = definition;
        blueprint.currentPowderCharge = Charge;

        ArtilleryReloadController reload = root.AddComponent<ArtilleryReloadController>();
        reload.chamberedShell = root;

        GunController gun = root.AddComponent<GunController>();
        gun.artilleryReloadController = reload;
        gun.parentTurret = turret;
        gun.minRange = 0;
        gun.maxRange = Charge * 5;
        gun._MinElevationAngle_k__BackingField = 0;
        gun._CurrentElevation_k__BackingField = Elevation;
        Check("The hidden gun has a shell", gun.ChamberedShellBlueprint != null);

        if (!GameState.TryReadShell(definition, Charge, out Shell shell, out ChargeSpec spec))
        {
            Check("The shell's data can be read", false);
            return;
        }

        Equal("Charge 3 reaches 15 km", spec.MaximumRangeKilometres, 15);
        Equal("Charge 3 game speed", spec.GameSpeedKilometresPerSecond, PowderCharge.Spec(Charge).GameSpeedKilometresPerSecond);
        GameState.UseGuns([gun]);

        GameState.IsOn = false;
        Equal("Off, the range is the straight line", gun.MapElevationToRange(Elevation), 7.5);
        gun.NotifyPredictedImpactTime();
        Equal("Off, the flight time is the game's", gun.PredictedImpactTime, 7.5 / spec.GameSpeedKilometresPerSecond);

        GameState.IsOn = true;
        GameState.CalmForTest = true;
        Impact arc = GameState.Solver.Fly(shell, spec, Elevation, 0, Conditions.Calm);
        Equal("Arc range comes from the solver", gun.MapElevationToRange(Elevation), arc.RangeKilometres);
        // NotifyPredictedImpactTime calls the two patched methods from native code.
        gun.NotifyPredictedImpactTime();
        Equal("Arc flight time reaches the gun", gun.PredictedImpactTime, arc.TimeSeconds);

        Solution solution = GameState.Solver.Solve(shell, spec, Range, 0, Conditions.Calm)!;
        gun.SetDesiredRange(Range);
        Equal("SetDesiredRange uses the arc", gun.DesiredElevationAngle, solution.ElevationDegrees);

        CheckComputer(root, blueprint, solution);
        GameState.CalmForTest = false;
        CheckWind(root, gun, shell, spec);

        _melon.ModEnabled = false;
        Equal("Turned off, the range is the straight line again", gun.MapElevationToRange(Elevation), 7.5);
        _melon.ModEnabled = true;

        GameState.UseGuns([]);
        UnityEngine.Object.Destroy(root);
    }

    private void CheckComputer(GameObject root, ShellBlueprint blueprint, Solution solution)
    {
        ArtilleryComputer computer = root.AddComponent<ArtilleryComputer>();
        computer.shellBlueprint = blueprint;
        computer.rangeDial = Dial("Range", Range);
        computer.powderChargeDial = Dial("Charge", Charge);
        computer.elevationOdometer = new GameObject("Odometer").AddComponent<OdometerDisplay>();
        computer.minElevation = 0;
        computer.maxElevation = 60;

        computer.OnCalculateButtonPressed();
        Equal("The computer gives the arc elevation", computer.lastValidElevation, solution.ElevationDegrees);
        Equal("The computer's limits are put back", computer.maxElevation - computer.minElevation, 60);

        GameState.IsOn = false;
        computer.OnCalculateButtonPressed();
        GameState.IsOn = true;
        Equal("Off, the computer is the straight line", computer.lastValidElevation, 12.0 * Range / Charge);
    }

    private void CheckWind(GameObject root, GunController gun, Shell shell, ChargeSpec spec)
    {
        Conditions weather = GameState.Conditions;
        Impact windy = GameState.Solver.Fly(shell, spec, Elevation, 0, weather);
        Equal("The range allows for the weather", gun.MapElevationToRange(Elevation), windy.RangeKilometres);
    }

    private static DialInteractable Dial(string name, float value)
    {
        GameObject owner = new(name);
        owner.SetActive(false);
        DialInteractable dial = owner.AddComponent<DialInteractable>();
        dial.accumulatedValue = value;
        return dial;
    }

    private static ShellDefinition FindShell(string id)
    {
        foreach (UnityEngine.Object item in Resources.FindObjectsOfTypeAll(Il2CppInterop.Runtime.Il2CppType.Of<ShellDefinition>()))
        {
            ShellDefinition definition = item.Cast<ShellDefinition>();
            if (definition.ShellId == id)
            {
                return definition;
            }
        }

        throw new InvalidOperationException($"The game has not loaded the {id} shell.");
    }

    private void Equal(string what, double actual, double expected)
    {
        Check($"{what}: {actual:0.000}, expected {expected:0.000}", Math.Abs(actual - expected) < 0.01);
    }

    private void Check(string what, bool passed)
    {
        if (!passed)
        {
            _failures++;
        }

        // Losing the window's focus pauses the game, which stops every animation and fails the later checks.
        string pause = Time.timeScale == 0 ? $" (the game is paused, focused: {Application.isFocused})" : "";
        _log.Msg($"SELFTEST {(passed ? "pass" : "FAIL")}: {what}{pause}");
    }
}
