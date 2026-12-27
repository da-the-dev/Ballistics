#if SELFTEST
using Ballistics.Core;
using Il2Cpp;
using MelonLoader;
using UnityEngine;

namespace Ballistics.Mod.SelfTest;

/// <summary>
/// The gunnery report, with a real gun fired at a made-up target on the menu's copy of the turret. Runs after
/// <see cref="StoryChecks"/>, which leaves saving switched off.
/// </summary>
internal sealed class ReportChecks
{
    private const string TargetId = "ballistics-test-target";

    private readonly ReportUnit _unit;
    private readonly HandCard _card;
    private readonly NotebookItem _notebook;
    private readonly MelonLogger.Instance _log;
    private readonly Action<string, bool> _check;
    private readonly Action<string> _screenshot;
    private Camera? _view;
    private FireMissionCard? _paper;
    private int _typedIn;

    public ReportChecks(
        ReportUnit unit, HandCard card, NotebookItem notebook, MelonLogger.Instance log, Action<string, bool> check,
        Action<string> screenshot)
    {
        _unit = unit;
        _card = card;
        _notebook = notebook;
        _log = log;
        _check = check;
        _screenshot = screenshot;
    }

    public void Enqueue(Queue<(float Seconds, Action Step)> steps)
    {
        steps.Enqueue((0.5f, Begin));
        steps.Enqueue((4, CheckTheUnit));
        steps.Enqueue((0.1f, () => Look(new Vector3(0.02f, -0.2f, -21.55f), new Vector3(0.02f, -0.85f, -22.5f))));
        steps.Enqueue((1, () => _screenshot("report-unit")));
        steps.Enqueue((0.1f, () => Look(new Vector3(0.5f, 0.1f, -20.3f), new Vector3(0, -0.8f, -22.8f))));
        steps.Enqueue((1, () => _screenshot("report-wall")));
        steps.Enqueue((0.1f, () => Look(new Vector3(0.75f, -0.45f, -22.15f), new Vector3(0, -0.9f, -22.5f))));
        steps.Enqueue((1, () => _screenshot("report-side")));
        steps.Enqueue((0.5f, Fire));
        steps.Enqueue((0.5f, PrintACard));
        steps.Enqueue((2.5f, LayTheCard));
        steps.Enqueue((1, () => Look(new Vector3(0.02f, -0.2f, -21.55f), new Vector3(0.02f, -0.85f, -22.5f))));
        steps.Enqueue((1, () => _screenshot("report-card")));
        steps.Enqueue((0.1f, () => Look(new Vector3(0.45f, -0.55f, -22.0f), new Vector3(0.05f, -0.87f, -22.48f))));
        steps.Enqueue((1, () => _screenshot("report-card-close")));
        steps.Enqueue((0.5f, _unit.Pull));
        steps.Enqueue((0.3f, () => _screenshot("report-pull")));
        // The printer takes a minute or two, so it is looked at every five seconds.
        for (int seconds = 5; seconds <= 150; seconds += 5)
        {
            int after = seconds;
            steps.Enqueue((5, () => NoteWhenTyped(after)));
        }

        steps.Enqueue((0.1f, CheckTheReport));
        steps.Enqueue((0.1f, LookAtThePrinter));
        steps.Enqueue((1, () => _screenshot("report-printed")));
        steps.Enqueue((0.5f, End));
    }

    private static Teleprinter Printer => Teleprinter.GetTeleprinter(Teleprinter.Teleprinters.Secondary);

    private void Begin()
    {
        GameState.SandboxForTest = true;
        GameState.Mode = BallisticsMode.Full;
        ShotLog.Clear();
    }

    private void CheckTheUnit()
    {
        _check("The report unit is up in the sandbox", _unit.IsShown);
        _check("It has its card slot", _unit.Slot != null);
        string words = _unit.Compose()[^1];
        _check($"Without a card it asks for one: {words}", words == "No card to check a shot against. Print one first.");
        Teleprinter printer = Printer;
        _log.Msg($"SELFTEST info: the report goes to the printer under '{printer.transform.parent.name}' at {printer.transform.position}.");
        _check("The report goes to the field report printer", printer.transform.parent.name == "Teleprinter Radio");
    }

    // The game's own gun, with a shell put in its breech, fired by its own code at a target put on its own map.
    private void Fire()
    {
        GunController gun = UnityEngine.Object.FindFirstObjectByType<GunController>();
        TurretController turret = gun.parentTurret;
        AddTarget(turret);

        GameObject shell = new("Ballistics test shell");
        shell.SetActive(false);
        ShellBlueprint blueprint = shell.AddComponent<ShellBlueprint>();
        foreach (UnityEngine.Object found in Resources.FindObjectsOfTypeAll(Il2CppInterop.Runtime.Il2CppType.Of<ShellDefinition>()))
        {
            ShellDefinition definition = found.Cast<ShellDefinition>();
            if (definition.ShellId == "HE")
            {
                blueprint.shellDefinition = definition;
            }
        }

        blueprint.currentPowderCharge = 2;
        // Without a shell to draw, the gun refuses to fire.
        foreach (UnityEngine.Object found in Resources.FindObjectsOfTypeAll(Il2CppInterop.Runtime.Il2CppType.Of<ShellBlueprint>()))
        {
            ShellBlueprint own = found.Cast<ShellBlueprint>();
            if (own != blueprint && own.shellVisualPrefab != null)
            {
                blueprint.shellVisualPrefab = own.shellVisualPrefab;
            }
        }

        _check("The game has a shell to draw", blueprint.shellVisualPrefab != null);
        gun.artilleryReloadController.chamberedShell = shell;
        gun._CurrentElevation_k__BackingField = 20;
        _log.Msg($"SELFTEST info: the gun's map board is '{turret.turretBase.parent.name}', the turret at {turret.turretBase.localPosition}, angle {turret.CurrentAngle:0.0}.");
        gun.FireShell();

        // The shells are taken away before they land, so that nothing comes of them.
        foreach (ShellVisual flying in UnityEngine.Object.FindObjectsByType<ShellVisual>(FindObjectsSortMode.None))
        {
            UnityEngine.Object.Destroy(flying.gameObject);
        }

        ImpactTracker.EntityLocations.Remove(TargetId);
        FiredShot? shot = ShotLog.LastShot;
        _check("The shot is noted", shot != null);
        _check("The target is noted", ShotLog.Targets.Count == 1);
        if (shot != null && ShotLog.Targets.Count == 1)
        {
            _log.Msg($"SELFTEST info: shot to {shot.Landed}, target {ShotLog.Targets[0]}, laid {shot.BearingDegrees:0.0}.");
        }
    }

    private static void AddTarget(TurretController turret)
    {
        ImpactTracker.EntityLocations ??= new Il2CppSystem.Collections.Generic.Dictionary<string, EntityLocation>();
        GameObject owner = new("Ballistics test target");
        owner.SetActive(false);
        owner.transform.SetParent(turret.turretBase.parent, false);
        owner.transform.localPosition = turret.turretBase.localPosition + new Vector3(4.2f, 6.1f, 0);
        EntityLocation location = owner.AddComponent<EntityLocation>();
        location.Entity = new MapEntity { Role = EntityRoles.Enemy, Health = 1 };
        ImpactTracker.EntityLocations[TargetId] = location;
    }

    // A hand card for the target, with the wind left out of it, printed by the game's printer.
    private void PrintACard()
    {
        Polar target = ShotLog.Targets[0];
        _card.Clear();
        _notebook.WriteOnCard(new NotebookPage("HE", 2), 4 + (int)target.RangeKilometres);
        _card.Measure(new MapMeasurement(target.BearingDegrees, target.RangeKilometres));
        GameState.TryReadShell(Definition(), 2, out Shell shell, out ChargeSpec spec);
        IReadOnlyList<FiringTableRow> rows = FiringTable.Build(GameState.Solver, shell, spec);
        _card.WriteElevation(BookWorking.Elevation(rows, target.RangeKilometres) ?? 30);
        _paper = CardPrinter.Print(_card);
        _check("The card is printed", _paper != null && ShotLog.Read(_paper) != null);
    }

    private static ShellDefinition Definition()
    {
        FireMissionCardPrinter printer = UnityEngine.Object.FindFirstObjectByType<FireMissionCardPrinter>();
        foreach (ShellDefinition definition in printer.shellDefinitions)
        {
            if (definition.ShellId == "HE")
            {
                return definition;
            }
        }

        throw new InvalidOperationException("The printer has no HE shell.");
    }

    private void LayTheCard()
    {
        DraggableItem item = _paper!.GetComponentInParent<DraggableItem>(true);
        if (item == null)
        {
            item = _paper.GetComponentInChildren<DraggableItem>(true);
        }

        _check("The card can be dragged", item != null);
        if (item == null || _unit.Slot == null)
        {
            return;
        }

        _check("The card has been told of the slot", item.slotRefs != null && item.slotRefs.Contains(_unit.Slot));
        _log.Msg($"SELFTEST info: card handoff {item.enableSurfaceHandoff}, discovery tag '{item.dynamicSlotTag}'.");
        item.MoveToSlot(_unit.Slot);
        _check("The card goes into the slot", _unit.Slot.CurrentItem == item);
        float off = Vector3.Distance(item.transform.position, _unit.Slot.itemAnchor.position);
        float turned = Quaternion.Angle(item.transform.rotation, _unit.Slot.itemAnchor.rotation);
        _check($"The card stands in the hatch: {off:0.000} m and {turned:0} degrees off", off < 0.01f && turned < 1);
        float size = item.transform.lossyScale.x;
        _check($"The card is full size: {size:0.00}", Math.Abs(size - 1) < 0.01f);
        string words = _unit.Compose()[^1];
        _check($"While the shell flies it says so: {words}", words == "The shell is still in the air.");
        // This shell was taken away, so its time is up whenever we like.
        GameState.LandsAt = 0;
    }

    private void NoteWhenTyped(int seconds)
    {
        if (_typedIn == 0 && !Printer._isRunning && Printer._pendingJobs.Count == 0)
        {
            _typedIn = seconds;
            _log.Msg($"SELFTEST info: the report was typed within {seconds} s.");
        }
    }

    private void CheckTheReport()
    {
        IReadOnlyList<string> page = _unit.Compose();
        _log.Msg("SELFTEST info: the report:\n" + string.Join("\n", page));
        _check("The card on the unit is read", page.Count > 5 && !page[1].StartsWith("No card on", StringComparison.Ordinal));
        Teleprinter printer = Printer;
        string paper = printer._currentFullRich ?? "";
        _check("The report is on the field report printer", paper.Contains("GUNNERY OFFICE", StringComparison.Ordinal) && paper.Contains("LOOK FIRST AT", StringComparison.Ordinal));
        _check("The printer has stopped", !printer._isRunning && printer._pendingJobs.Count == 0);
        _log.Msg($"SELFTEST info: printer running {printer._isRunning}, waiting {printer._pendingJobs.Count}, paper: {paper}");
    }

    private void LookAtThePrinter()
    {
        Vector3 printer = Printer.transform.position;
        Look(new Vector3(printer.x - 0.2f, 0.35f, -21.5f), new Vector3(printer.x, 0, printer.z));
    }

    private void Look(Vector3 from, Vector3 at)
    {
        if (_view == null)
        {
            _view = new GameObject("Report view").AddComponent<Camera>();
            _view.CopyFrom(Camera.main);
            _view.depth = 120;
            _view.fieldOfView = 60;
        }

        _view.transform.position = from;
        _view.transform.LookAt(at);
    }

    private void End()
    {
        GameState.SandboxForTest = false;
        if (_view != null)
        {
            UnityEngine.Object.Destroy(_view.gameObject);
        }
    }
}
#endif
