using Ballistics.Core;
using Il2Cpp;
using Il2CppFMODUnity;
using Il2CppInterop.Runtime;
using Il2CppTMPro;
using MelonLoader;
using UnityEngine;
using UnityEngine.Events;

namespace Ballistics.Mod;

/// <summary>
/// The gunnery report in the Uncontested Front sandbox: a pedestal between the two printers with the computer's card
/// hatch and lever on it, from the model agreed in Blender. Lay a fire mission card on it and pull the lever, and the
/// field report printer types where the last shot's miss came from.
/// </summary>
internal sealed class ReportUnit
{
    private const string ConsoleName = "Artillery Computer Console";
    private const string WallLayer = "InvisibleWall";
    private const float PullSeconds = 0.6f;
    private const float PullDegrees = 55;
    private const float Half = 0.70710677f;

    // Where it stands, in the turret's space, facing the player. Its own x runs to the player's right.
    private static readonly Vector3 Place = new(0.02f, -1.86f, -22.5f);

    // Its face slopes at 45 degrees, as the computer's does: the middle of the lower edge, up the face and out of it.
    private static readonly Vector3 FaceFoot = new(0, 0.93f, -0.14f);
    private static readonly Vector3 Up = new(0, Half, Half);
    private static readonly Vector3 Out = new(0, Half, -Half);

    // The computer's face in the turret's space, and the middle of the back of each part borrowed from it, measured in
    // the game's files.
    private static readonly Vector3 ComputerUp = new(-Half, Half, 0);
    private static readonly Vector3 ComputerInto = new(-Half, -Half, 0);
    private static readonly Vector3 HatchOnComputer = new(-3.4835f, -0.4033f, -17.0361f);
    private static readonly Vector3 LeverOnComputer = new(-3.4145f, -0.2418f, -16.633f);

    private static readonly Color Lettering = new(0.08f, 0.07f, 0.06f);
    private static readonly Color Bulb = new(1.00f, 0.82f, 0.55f);

    private readonly MelonLogger.Instance _log;
    private GameObject? _unit;
    private Transform? _lever;
    private ItemSlot? _slot;
    private Interactable? _handle;
    private StudioEventEmitter? _clunk;
    private DynamicCursorManager? _cursor;
    private float _nextBuild;
    private float _nextLook;
    private float _pulledAt = float.NegativeInfinity;
    private bool _wasPressed;
    private bool _hasWarned;
    private string _typing = "";

    public ReportUnit(MelonLogger.Instance log) => _log = log;

    public bool IsShown => _unit != null && _unit.activeSelf;

    public ItemSlot? Slot => _slot;

    /// <summary>Call every frame.</summary>
    /// <param name="isAvailable">True in the sandbox mission, with the mod's ballistics on.</param>
    public void Update(bool isAvailable)
    {
        // A scene change can destroy it, and then it equals null again.
        if (_unit == null)
        {
            if (isAvailable && Time.unscaledTime >= _nextBuild)
            {
                _nextBuild = Time.unscaledTime + 2;
                Build();
            }

            return;
        }

        if (_unit.activeSelf != isAvailable)
        {
            _unit.SetActive(isAvailable);
        }

        if (!isAvailable)
        {
            return;
        }

        SwingLever();
        if (Time.unscaledTime >= _nextLook)
        {
            _nextLook = Time.unscaledTime + 1;
            OfferSlot();
        }

        if (_cursor == null)
        {
            _cursor = UnityEngine.Object.FindFirstObjectByType<DynamicCursorManager>();
        }

        bool isPressed = _cursor != null && _cursor._clickPressed;
        if (isPressed && !_wasPressed && _cursor!.CurrentHover != null && _cursor.CurrentHover == _handle)
        {
            Pull();
        }

        _wasPressed = isPressed;
    }

    /// <summary>Pulls the lever: the field report printer types the report.</summary>
    public void Pull()
    {
        _pulledAt = Time.unscaledTime;
        if (_clunk != null)
        {
            _clunk.Play();
        }

        Teleprinter printer = Teleprinter.GetTeleprinter(Teleprinter.Teleprinters.Secondary);
        if (printer == null)
        {
            _log.Warning("Not found in the game: the field report printer.");
            return;
        }

        List<string> page = new(Compose());
        string words = string.Join("\n", page);
        // The printer is slow. Pulling again meanwhile would only have it type the same report twice.
        if (printer._isRunning && words == _typing)
        {
            return;
        }

        _typing = words;
        // The end of a message stops level with the carriage, so a spare line keeps the heading clear of it.
        page.Insert(0, "");
        printer.SubmitLines("Ballistics", OrdersPrinter.ToGameList(page));
        printer.TryStart();
        _log.Msg("The gunnery office types:\n" + words);
    }

    /// <summary>What the printer is to type for the card on the unit, or for the last one printed.</summary>
    public IReadOnlyList<string> Compose()
    {
        DraggableItem? laid = _slot == null ? null : _slot.CurrentItem;
        CardFigures? card = ShotLog.LastCard;
        if (laid != null)
        {
            FireMissionCard paper = laid.GetComponentInChildren<FireMissionCard>(true);
            if (paper == null)
            {
                paper = laid.GetComponentInParent<FireMissionCard>(true);
            }

            card = paper == null ? null : ShotLog.Read(paper);
            if (card == null)
            {
                return Note("That card can't be read. Print a new one.");
            }
        }

        if (card == null)
        {
            return Note("No card to check a shot against. Print one first.");
        }

        if (GameState.ShellInFlight)
        {
            return Note("The shell is still in the air.");
        }

        FiredShot? shot = ShotLog.LastShot;
        if (shot == null)
        {
            return Note("No shot to report on.");
        }

        // The target meant is the one nearest to what the card says was read off the map.
        Polar aimed = card.Measured ?? new Polar(
            card.RangeKilometres ?? shot.Landed.RangeKilometres, card.BearingDegrees ?? shot.BearingDegrees);
        if (ShotLog.Targets.Count == 0)
        {
            return Note("There was no target on the map for that shot.");
        }

        (string name, Polar target) = ShotLog.Targets.MinBy(entry => entry.Place.KilometresTo(aimed));
        ShotReport report = ShotReport.Write(GameState.Solver, card, shot, target, name);
        List<string> page = new(report.Type());
        Mark(page, report.Worst);
        if (laid == null)
        {
            page.Insert(1, "No card on the unit. Read from the last one printed.");
        }

        return page;
    }

    // A card only drops into slots it has been told about, and new cards are printed all the time.
    private void OfferSlot()
    {
        if (_slot == null)
        {
            return;
        }

        foreach (UnityEngine.Object found in Resources.FindObjectsOfTypeAll(Il2CppType.Of<FireMissionCard>()))
        {
            FireMissionCard paper = found.Cast<FireMissionCard>();
            if (!paper.gameObject.scene.IsValid())
            {
                continue;
            }

            DraggableItem item = paper.GetComponentInParent<DraggableItem>(true);
            if (item == null)
            {
                item = paper.GetComponentInChildren<DraggableItem>(true);
            }

            if (item != null && (item.slotRefs == null || !item.slotRefs.Contains(_slot)))
            {
                item.AddSlotRef(_slot);
            }
        }
    }

    private static List<string> Note(string words) => new() { "GUNNERY OFFICE to IRON NEST:", "", words };

    // The worst line, and the words that name it, underlined. Red ink all but vanishes in the bunker's red light.
    private static void Mark(List<string> page, ReportLine? worst)
    {
        if (worst == null)
        {
            return;
        }

        for (int index = 0; index < page.Count; index++)
        {
            if (page[index].StartsWith(worst.Name, StringComparison.Ordinal) ||
                page[index].StartsWith("LOOK FIRST", StringComparison.Ordinal))
            {
                page[index] = $"<u>{page[index]}</u>";
            }
        }
    }

    private void SwingLever()
    {
        if (_lever == null)
        {
            return;
        }

        float part = Mathf.Clamp01((Time.unscaledTime - _pulledAt) / PullSeconds);
        _lever.localRotation = Quaternion.AngleAxis(-PullDegrees * Mathf.Sin(part * Mathf.PI), Out);
    }

    private static Vector3 Face(float right, float up, float outOf) =>
        FaceFoot + new Vector3(right, 0, 0) + (Up * up) + (Out * outOf);

    private void Build()
    {
        PickUpZoomTarget? manual = DeskItem.FindManual();
        if (manual == null || manual.IsHeld || manual.IsMoving)
        {
            return;
        }

        Shapes? shapes = DeskItem.MakeShapes(out GameObject? template);
        if (shapes == null)
        {
            return;
        }

        Transform space = manual.transform.parent;
        Transform unit = Shapes.Child("Ballistics gunnery report", space);
        unit.gameObject.SetActive(false);
        unit.position = space.TransformPoint(Place);
        // Turned round, so that its face is to a player looking down the turret.
        unit.rotation = space.rotation * Quaternion.Euler(0, 180, 0);

        BunkerModels.Add("report", "Unit", unit, shapes);
        Letter(unit, shapes, "GUNNERY REPORT", Face(0, 0.325f, 0.0075f), 0.024f);
        Letter(unit, shapes, "CARD", Face(-0.06f, 0.045f, 0.0075f), 0.018f);
        Letter(unit, shapes, "PULL", Face(0.155f, 0.045f, 0.0075f), 0.018f);
        UnityEngine.Object.Destroy(template);
        AddLight(unit);
        MakeSolid(unit);

        bool isWhole = Borrow(space, unit, "Card Printer Hatch", HatchOnComputer, Face(-0.06f, 0.14f, 0)) != null;
        Borrow(space, unit, "harch_2_handle", HatchOnComputer, Face(-0.06f, 0.14f, 0));
        _lever = Borrow(space, unit, ".Calculate Lever", LeverOnComputer, Face(0.155f, 0.165f, 0.014f));
        _slot = AddCardSlot(unit);
        _handle = AddHandle(manual, unit);
        _clunk = CopySound(unit);
        unit.gameObject.SetActive(true);
        _unit = unit.gameObject;

        if ((!isWhole || _lever == null || _slot == null || _handle == null) && !_hasWarned)
        {
            _hasWarned = true;
            _log.Warning("Part of the gunnery report unit is missing. See above for what was not found.");
        }

        _log.Msg("The gunnery report unit stands between the two printers.");
    }

    private static void Letter(Transform unit, Shapes shapes, string words, Vector3 place, float size)
    {
        TextMeshPro label = shapes.Label(words, unit, Lettering, words, size);
        label.transform.localPosition = place;
        label.transform.localRotation = Quaternion.LookRotation(-Out, Up);
    }

    private static void AddLight(Transform unit)
    {
        Transform lamp = Shapes.Child("Light", unit);
        lamp.localPosition = Face(0, 0.25f, 0.4f);
        Light light = lamp.gameObject.AddComponent<Light>();
        light.type = LightType.Point;
        light.color = Bulb;
        light.range = 0.9f;
        light.intensity = 0.12f;
    }

    // An unseen box that stops the player. The cursor looks straight through it.
    private static void MakeSolid(Transform unit)
    {
        int layer = LayerMask.NameToLayer(WallLayer);
        if (layer < 0)
        {
            GameProps.Note($"the {WallLayer} layer");
            return;
        }

        Transform solid = Shapes.Child("Solid", unit);
        solid.gameObject.layer = layer;
        BoxCollider box = solid.gameObject.AddComponent<BoxCollider>();
        box.center = new Vector3(0, 0.9f, 0.04f);
        box.size = new Vector3(0.52f, 1.8f, 0.34f);
    }

    /// <summary>
    /// Copies what is seen of a part of the computer onto our face, turned from the computer's face to ours. Returns the
    /// point it turns about, or null if the computer has no such part.
    /// </summary>
    private static Transform? Borrow(Transform space, Transform unit, string name, Vector3 onComputer, Vector3 onUnit)
    {
        MeshFilter? source = FindPart(name);
        MeshRenderer? paint = source == null ? null : source.GetComponent<MeshRenderer>();
        if (source == null || paint == null)
        {
            GameProps.Note($"the computer's {name}");
            return null;
        }

        Quaternion turn = Quaternion.LookRotation(-Out, Up) *
            Quaternion.Inverse(Quaternion.LookRotation(ComputerInto, ComputerUp));
        Transform pivot = Shapes.Child(name, unit);
        pivot.localPosition = onUnit + (turn * (space.InverseTransformPoint(source.transform.position) - onComputer));
        Transform copy = Shapes.Child("Mesh", pivot);
        copy.localRotation = turn * (Quaternion.Inverse(space.rotation) * source.transform.rotation);
        copy.localScale = source.transform.lossyScale;
        copy.gameObject.AddComponent<MeshFilter>().sharedMesh = source.sharedMesh;
        copy.gameObject.AddComponent<MeshRenderer>().sharedMaterials = paint.sharedMaterials;
        return pivot;
    }

    private static MeshFilter? FindPart(string name)
    {
        foreach (UnityEngine.Object found in Resources.FindObjectsOfTypeAll(Il2CppType.Of<MeshFilter>()))
        {
            if (found.name != name)
            {
                continue;
            }

            MeshFilter part = found.Cast<MeshFilter>();
            if (part.gameObject.scene.IsValid() && IsUnderTheConsole(part.transform))
            {
                return part;
            }
        }

        return null;
    }

    private static bool IsUnderTheConsole(Transform part)
    {
        for (Transform above = part.parent; above != null; above = above.parent)
        {
            if (above.name == ConsoleName)
            {
                return true;
            }
        }

        return false;
    }

    // The multiplayer card desk has a slot for a card and a surface to drag one over. Ours are copies of the two, made
    // under a parent that is switched off, so that nothing of the desk's starts up.
    private static ItemSlot? AddCardSlot(Transform unit)
    {
        FireMissionCardTransferSlot? desk = FindCardDesk();
        Transform? surfaceSource = desk == null ? null : desk.transform.parent.Find("Drag Surface");
        if (desk == null || surfaceSource == null)
        {
            GameProps.Note("the multiplayer card desk");
            return null;
        }

        Transform holder = Shapes.Child("Holder", unit);
        holder.gameObject.SetActive(false);

        // A card lies in its own x and y with its face to -z.
        GameObject surface = UnityEngine.Object.Instantiate(surfaceSource.gameObject, holder, false);
        surface.name = "Card surface";
        surface.transform.localPosition = Face(0, 0.17f, 0.035f);
        surface.transform.localRotation = Quaternion.LookRotation(-Out, Up);
        surface.transform.localScale = Vector3.one;
        surface.GetComponent<BoxCollider>().size = new Vector3(0.52f, 0.37f, 0.001f);
        DragSurface drag = surface.GetComponent<DragSurface>();
        // Nothing of the desk's: no deck of its own, and no cards on it yet.
        drag.sourceDeckArea = null;
        drag.items = new Il2CppSystem.Collections.Generic.List<DraggableItem>();

        // Half into the hatch, leaning out towards the player.
        Vector3 lean = ((Out * 0.75f) + (Up * 0.66f)).normalized;
        Vector3 back = (Up * 0.75f) - (Out * 0.66f);
        GameObject slot = UnityEngine.Object.Instantiate(desk.gameObject, holder, false);
        slot.name = "Card slot";
        slot.transform.localPosition = Face(-0.06f, 0.167f, 0.02f) + (lean * 0.055f);
        slot.transform.localRotation = Quaternion.LookRotation(back, lean);
        slot.transform.localScale = Vector3.one;
        UnityEngine.Object.DestroyImmediate(slot.GetComponent<FireMissionCardTransferSlot>());
        for (int index = slot.transform.childCount - 1; index >= 0; index--)
        {
            GameObject child = slot.transform.GetChild(index).gameObject;
            if (child.name != "sfx_reqcon_card_slot")
            {
                UnityEngine.Object.DestroyImmediate(child);
            }
        }

        BoxCollider box = slot.GetComponent<BoxCollider>();
        box.center = Vector3.zero;
        box.size = new Vector3(0.24f, 0.13f, 0.08f);
        ItemSlot card = slot.GetComponent<ItemSlot>();
        card.boxCol = box;
        card.itemAnchor = Shapes.Child("Card rest", slot.transform);
        card.ejectSurfaceOverride = drag;
        card.onItemAdded = new UnityEvent<GameObject>();
        card.onItemRemoved = new UnityEvent<GameObject>();
        card.onSlotFilled = new UnityEvent();
        card.onSlotCleared = new UnityEvent();
        // The game moves a card to the slot but leaves its angle and size as they were. Ours stands in the hatch at
        // full size, however small it was on the clipboard.
        Transform rest = card.itemAnchor;
        card.onItemAdded.AddListener((UnityAction<GameObject>)(Action<GameObject>)(placed =>
        {
            placed.transform.SetPositionAndRotation(rest.position, rest.rotation);
            DraggableItem item = placed.GetComponent<DraggableItem>();
            if (item != null)
            {
                item.ApplySurfaceScaleForSurface(drag, false);
            }
        }));
        StudioEventEmitter sound = slot.GetComponentInChildren<StudioEventEmitter>(true);
        if (sound != null)
        {
            card.onSlotFilled.AddListener((UnityAction)(Action)sound.Play);
        }

        surface.transform.SetParent(unit, false);
        slot.transform.SetParent(unit, false);
        UnityEngine.Object.Destroy(holder.gameObject);
        return card;
    }

    private static FireMissionCardTransferSlot? FindCardDesk()
    {
        foreach (UnityEngine.Object found in Resources.FindObjectsOfTypeAll(Il2CppType.Of<FireMissionCardTransferSlot>()))
        {
            FireMissionCardTransferSlot desk = found.Cast<FireMissionCardTransferSlot>();
            if (desk.gameObject.scene.IsValid())
            {
                return desk;
            }
        }

        return null;
    }

    // What the cursor finds at the lever: a copy of the manual with nothing left of it but being clickable.
    private static Interactable? AddHandle(PickUpZoomTarget manual, Transform unit)
    {
        Transform holder = Shapes.Child("Holder", unit);
        holder.gameObject.SetActive(false);
        GameObject handle = UnityEngine.Object.Instantiate(manual.gameObject, holder, false);
        // The cursor's tooltip shows the object's name.
        handle.name = "Gunnery report lever";
        handle.SetActive(true);
        handle.transform.localPosition = Face(0.155f, 0.165f, 0.05f);
        handle.transform.localRotation = Quaternion.LookRotation(-Out, Up);
        handle.transform.localScale = Vector3.one;
        for (int index = handle.transform.childCount - 1; index >= 0; index--)
        {
            UnityEngine.Object.DestroyImmediate(handle.transform.GetChild(index).gameObject);
        }

        UnityEngine.Object.DestroyImmediate(handle.GetComponent<PickUpZoomTarget>());
        handle.GetComponent<LookAtTarget>().onClickDown = new UnityEvent();
        BoxCollider box = handle.GetComponent<BoxCollider>();
        box.center = Vector3.zero;
        box.size = new Vector3(0.2f, 0.12f, 0.07f);
        Interactable clickable = handle.GetComponent<Interactable>();
        handle.transform.SetParent(unit, false);
        UnityEngine.Object.Destroy(holder.gameObject);
        return clickable;
    }

    private static StudioEventEmitter? CopySound(Transform unit)
    {
        foreach (UnityEngine.Object found in Resources.FindObjectsOfTypeAll(Il2CppType.Of<StudioEventEmitter>()))
        {
            if (found.name != "SFX_Calculate_Elevation_Pull")
            {
                continue;
            }

            StudioEventEmitter source = found.Cast<StudioEventEmitter>();
            if (source.gameObject.scene.IsValid())
            {
                GameObject sound = UnityEngine.Object.Instantiate(source.gameObject, unit, false);
                sound.transform.localPosition = Face(0.155f, 0.165f, 0.05f);
                return sound.GetComponent<StudioEventEmitter>();
            }
        }

        GameProps.Note("the sound of the computer's lever");
        return null;
    }
}
