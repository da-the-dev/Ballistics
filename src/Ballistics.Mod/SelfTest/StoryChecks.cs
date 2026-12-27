#if SELFTEST
using Ballistics.Core;
using HarmonyLib;
using Il2Cpp;
using Il2CppInterop.Runtime;
using MelonLoader;
using UnityEngine;

namespace Ballistics.Mod.SelfTest;

/// <summary>
/// Walks the story through its missions on the menu's copy of the turret. Saving is switched off while it runs,
/// because a copy of the game writes to the same saves as the real one.
/// </summary>
internal sealed class StoryChecks
{
    private readonly StoryDirector _director;
    private readonly Station _station;
    private readonly MelonLogger.Instance _log;
    private readonly Action<string, bool> _check;
    private readonly Action<string> _screenshot;
    private Camera? _view;
    private float _elevationShown;
    private Vector3 _home;
    private Quaternion _homeTurn;
    private Vector3 _hung;
    private Renderer? _gameSheet;

    public StoryChecks(
        StoryDirector director, Station station, MelonLogger.Instance log, Action<string, bool> check,
        Action<string> screenshot)
    {
        _director = director;
        _station = station;
        _log = log;
        _check = check;
        _screenshot = screenshot;
    }

    private static ArtilleryComputer Computer => UnityEngine.Object.FindFirstObjectByType<ArtilleryComputer>();

    public void Enqueue(Queue<(float Seconds, Action Step)> steps)
    {
        steps.Enqueue((0.5f, Begin));
        steps.Enqueue((3, CheckFirstMission));
        steps.Enqueue((0.1f, LookAtTheComputer));
        steps.Enqueue((1, () => _screenshot("story-covered")));
        steps.Enqueue((0.1f, () => Look(new Vector3(-1.25f, 0.45f, -15.75f), new Vector3(-3.7f, -0.4f, -16.5f))));
        steps.Enqueue((1, () => _screenshot("story-walkup")));
        steps.Enqueue((0.1f, () => Look(new Vector3(-2.3f, 0.2f, -16.85f), new Vector3(-3.35f, -0.35f, -16.85f))));
        steps.Enqueue((1, () => _screenshot("story-blanket")));
        steps.Enqueue((0.1f, () => Look(new Vector3(-2.6f, 0.35f, -15.75f), new Vector3(-3.55f, -0.3f, -16.6f))));
        steps.Enqueue((1, () => _screenshot("story-right-side")));
        steps.Enqueue((0.1f, PickUpTheClipboard));
        steps.Enqueue((2, () => _screenshot("story-clipboard")));
        steps.Enqueue((0.5f, () => DeskItem.FindManual()!.Release()));
        steps.Enqueue((2, CheckTheClipboardWentBack));
        steps.Enqueue((0.1f, () => GameState.StoryNumberForTest = 2));
        steps.Enqueue((3, () =>
        {
            _check("Mission 2 has wind", !GameState.Conditions.IsCalm);
            _check("Mission 2 leaves the Earth's turning out", !GameState.Conditions.EarthRotation);
            CheckClipboardPutAway();
        }
        ));
        steps.Enqueue((0.1f, () => Look(new Vector3(-1.25f, 0.45f, -15.75f), new Vector3(-3.7f, -0.4f, -16.5f))));
        steps.Enqueue((1, () => _screenshot("story-second")));
        // Back and forth, so that the clipboard comes out of hiding onto the blanket and goes into hiding from it.
        steps.Enqueue((0.1f, () => GameState.StoryNumberForTest = 1));
        steps.Enqueue((3, () => CheckClipboardHung("Back in mission 1")));
        steps.Enqueue((0.1f, () => GameState.StoryNumberForTest = 3));
        steps.Enqueue((3, CheckClipboardPutAway));
        steps.Enqueue((0.1f, () => GameState.StoryNumberForTest = 4));
        steps.Enqueue((3, CheckDelivery));
        steps.Enqueue((0.5f, () => GameState.StoryNumberForTest = 8));
        // The teleprinter is slow: it may still be typing the last report, and then has to type this one.
        steps.Enqueue((45, CheckWreckage));
        steps.Enqueue((0.1f, () => _screenshot("story-broken")));
        steps.Enqueue((1, LookAtTheDeck));
        steps.Enqueue((1, () => _screenshot("story-card")));
        steps.Enqueue((0.5f, BuyTheRepair));
        steps.Enqueue((4, CheckRepaired));
        steps.Enqueue((0.5f, () =>
        {
            GameState.StoryRepaired!.Value = false;
            GameState.StoryNumberForTest = 2;
        }
        ));
        // Switched off while the clipboard is away, which is the harder way back.
        steps.Enqueue((3, () => GameState.StoryEnabled = false));
        steps.Enqueue((3, () => { }));
        steps.Enqueue((40, CheckSwitchedOff));
    }

    private void Begin()
    {
        HarmonyLib.Harmony guard = new("Ballistics.SelfTest.NoSaving");
        HarmonyMethod skip = new(AccessTools.Method(typeof(StoryChecks), nameof(Skip)));
        guard.Patch(AccessTools.Method(typeof(ProgressionManager), nameof(ProgressionManager.SaveAll)), prefix: skip);
        guard.Patch(AccessTools.Method(typeof(ProgressionManager), nameof(ProgressionManager.SaveProgression)), prefix: skip);
        guard.Patch(AccessTools.Method(typeof(ProgressionManager), nameof(ProgressionManager.SaveOperation)), prefix: skip);
        GameState.StoryRepaired!.Value = false;
        NoteTheGamesPlaces();
        GameState.StoryEnabled = true;
        GameState.MissionForTest = "Story mission";
        GameState.StoryNumberForTest = 1;
    }

    private static bool Skip() => false;

    // Where the clipboard is before the story moves it, and the sheet that the first missions lay over the computer,
    // which the menu has but leaves switched off.
    private void NoteTheGamesPlaces()
    {
        Transform manual = DeskItem.FindManual()!.transform;
        _home = manual.position;
        _homeTurn = manual.rotation;
        foreach (UnityEngine.Object found in Resources.FindObjectsOfTypeAll(Il2CppType.Of<MeshRenderer>()))
        {
            MeshRenderer renderer = found.Cast<MeshRenderer>();
            if (renderer.gameObject.name == "windage tarp" && renderer.gameObject.scene.IsValid())
            {
                _gameSheet = renderer;
                renderer.gameObject.SetActive(true);
            }
        }
    }

    private void PickUpTheClipboard()
    {
        _view!.enabled = false;
        DeskItem.FindManual()!.PickUp();
    }

    private void CheckTheClipboardWentBack()
    {
        Vector3 now = DeskItem.FindManual()!.transform.position;
        _check($"Put down, the clipboard goes back to the blanket: {(now - _hung).magnitude} m off", (now - _hung).magnitude < 0.01f);
        _view!.enabled = true;
    }

    private bool IsClipboardInItsPlace()
    {
        Transform manual = DeskItem.FindManual()!.transform;
        return (manual.position - _home).magnitude < 0.001f && Quaternion.Angle(manual.rotation, _homeTurn) < 0.1f;
    }

    private bool HasPadlock()
    {
        Interactable? cloth = _director.Blanket == null ? null : _director.Blanket.GetComponentInChildren<Interactable>();
        return cloth != null && cloth.cursorOverride != null && cloth.cursorOverride.name == "Lock";
    }

    private void CheckFirstMission()
    {
        ArtilleryComputer computer = Computer;
        _check("Mission 1 throws a blanket over the computer", GameState.CurrentStory?.Computer == ComputerState.Covered && _director.Blanket != null);
        _check("Mission 1 is calm", GameState.Conditions.IsCalm);
        _check("The blanket stops clicks on Calculate", _director.Blanket != null && IsBlocked(computer, _director.Blanket.transform));
        _check("The covered computer has no E prompt", !HasPrompt(ComputerZone(computer)));
        _check("Our own station still has one", _station.Trigger != null && HasPrompt(_station.Trigger));
        _check($"The clipboard has the sheet on working by hand: {Sheet()}", Sheet() == "by-hand.jpg");
        _check("Its own words are gone", !HasItsWords());
        _hung = DeskItem.FindManual()!.transform.position;
        CheckClipboardHung("Mission 1");
        _check($"The sign has its four staples: {Staples()}", Staples() == 4);
        _check("The blanket shows a padlock under the cursor", HasPadlock());
        _check("The game's own sheet is there to hide", _gameSheet != null);
        _check("The game's own sheet is hidden", _gameSheet != null && !_gameSheet.enabled);

        _elevationShown = computer.elevationOdometer.targetNumber;
        computer.rangeDial.accumulatedValue = Range;
        computer.OnCalculateButtonPressed();
        _check("Calculate does nothing under the blanket", computer.elevationOdometer.targetNumber == _elevationShown);
    }

    private const float Range = 10;

    private void CheckClipboardHung(string when)
    {
        _check($"{when}: the clipboard is there", DeskItem.FindManual()!.gameObject.activeSelf);
        _check($"{when}: it hangs away from its place", !IsClipboardInItsPlace());
        _check($"{when}: the cloth is the one pressed flat for it: {ClothShown()}", ClothShown() == "BlanketHand cloth");
    }

    private void CheckClipboardPutAway()
    {
        _check("From mission 2 the computer's clipboard is put away", !DeskItem.FindManual()!.gameObject.activeSelf);
        _check($"The cloth is the loose one: {ClothShown()}", ClothShown() == "Blanket cloth");
    }

    // The names of the blanket's cloths that are switched on.
    private string ClothShown()
    {
        GameObject? blanket = _director.Blanket;
        if (blanket == null)
        {
            return "";
        }

        List<string> shown = new();
        for (int index = 0; index < blanket.transform.childCount; index++)
        {
            GameObject child = blanket.transform.GetChild(index).gameObject;
            if (child.activeSelf && child.name.EndsWith(" cloth", StringComparison.Ordinal))
            {
                shown.Add(child.name);
            }
        }

        return string.Join(" and ", shown);
    }

    private int Staples()
    {
        Transform? notice = _director.Blanket == null ? null : _director.Blanket.transform.Find("Notice");
        if (notice == null)
        {
            return 0;
        }

        int count = 0;
        for (int index = 0; index < notice.childCount; index++)
        {
            count += notice.GetChild(index).name == "Staple" ? 1 : 0;
        }

        return count;
    }

    private void CheckDelivery()
    {
        _check("Mission 4 delivers the computer", GameState.CurrentStory?.Computer == ComputerState.Working && _director.Blanket == null);
        _check("It has its E prompt again", HasPrompt(ComputerZone(Computer)));
        _check($"The clipboard has its own sheet again: {Sheet()}", Sheet() != "by-hand.jpg" && HasItsWords());
        _check("Mission 4 has wind", !GameState.Conditions.IsCalm);
        _check("Mission 4 has the Earth's turning", GameState.Conditions.EarthRotation);
        _check("The clipboard is out again", DeskItem.FindManual()!.gameObject.activeSelf);
        _check("The clipboard is back on the computer", IsClipboardInItsPlace());
        _check("The game's own sheet is drawn again", _gameSheet != null && _gameSheet.enabled);
    }

    private void CheckWreckage()
    {
        GameObject? wreckage = _director.Wreckage;
        _check("Mission 8 wrecks the computer", wreckage != null && wreckage.activeInHierarchy);
        MissionSaveManager saves = UnityEngine.Object.FindFirstObjectByType<MissionSaveManager>();
        BallisticCalculatorSaveData state = saves.CaptureBallisticCalculatorState();
        _check("The game doesn't count it as broken", !state.Broken);
        _check("Wind blows though the computer is out", !GameState.Conditions.IsCalm);
        _check("Clicks on Calculate are blocked", wreckage != null && IsBlocked(Computer, wreckage.transform));

        List<PunchcardRuntime> ours = Deck().Where(RepairCard.IsOurs).ToList();
        _check($"The repair card is in the deck: {ours.Count}", ours.Count == 1);
        if (ours.Count == 1)
        {
            PunchcardRuntime card = ours[0];
            _check($"It costs 70: '{card.nameText?.text}' '{card.costText?.text}'", card.CurrentDefinition.Cost == Story.RepairCost);
        }

        bool isInCheckpoint = false;
        foreach (PunchcardSaveData saved in saves.CapturePunchcards())
        {
            isInCheckpoint |= saved.Id == RepairCard.Id;
        }

        _check("A checkpoint would not record the card", !isInCheckpoint);

        Il2CppSystem.Collections.Generic.List<PunchcardRuntime> deck = new();
        foreach (PunchcardRuntime card in Deck())
        {
            deck.Add(card);
        }

        var cards = deck.Cast<Il2CppSystem.Collections.Generic.IEnumerable<PunchcardRuntime>>();
        CampaignCardsPatch.Prefix(ref cards);
        Il2CppSystem.Collections.Generic.List<PunchcardRuntime> kept = new(cards);
        _check($"The campaign would record {kept.Count} of {deck.Count} cards", kept.Count == deck.Count - 1);
    }

    private void BuyTheRepair()
    {
        MissionStatsTracker.Instance.SetRequisitionPoints(100, false);
        RequisitionSlot slot = RequisitionConsoleManager.Instance.RequisitionSlot;
        PunchcardRuntime card = Deck().First(RepairCard.IsOurs);
        slot.PlaceCard(card);
        _log.Msg($"SELFTEST info: in the slot '{slot.CurrentCard?.CurrentDefinition?.ID}', holding {slot.HasCard}.");
        slot.AttemptRequisition();
    }

    private void CheckRepaired()
    {
        int left = MissionStatsTracker.Instance.RequisitionPoints;
        _check($"The repair costs 70 of 100 points: {left} left", left == 30);
        _check("The computer works again", GameState.CurrentStory?.Computer == ComputerState.Working && _director.Wreckage == null);
        _check("The card is gone", !Deck().Any(RepairCard.IsOurs));
    }

    private void CheckSwitchedOff()
    {
        // The teleprinter takes half a minute over a message and keeps every one on the paper, so it is read last.
        string paper = OrdersPrinter.FindPrinter()._currentFullRich ?? "";
        _check("High Command reported the damage", paper.Contains("A REPAIR CARD IS IN REQUISITIONS", StringComparison.Ordinal));
        _check("Without the story nothing covers the computer", GameState.CurrentStory == null && _director.Blanket == null && _director.Wreckage == null);
        _check("Without the story it has its E prompt", HasPrompt(ComputerZone(Computer)));
        _check("Without the story the clipboard is as it was", Sheet() != "by-hand.jpg" && HasItsWords());
        _check("Without the story the clipboard is there", DeskItem.FindManual()!.gameObject.activeSelf);
        _check("Without the story the clipboard is on the computer", IsClipboardInItsPlace());
        GameState.StoryNumberForTest = 0;
        if (_gameSheet != null)
        {
            _gameSheet.gameObject.SetActive(false);
        }

        if (_view != null)
        {
            UnityEngine.Object.Destroy(_view.gameObject);
        }
    }

    private void LookAtTheComputer() => Look(new Vector3(-1.95f, 0.15f, -16.75f), new Vector3(-3.6f, -0.33f, -16.95f));

    private void LookAtTheDeck()
    {
        Vector3 deck = RequisitionConsoleManager.Instance.DeckArea.transform.position;
        _log.Msg($"SELFTEST info: the card deck is at {deck}.");
        Look(deck + new Vector3(0.7f, 0.5f, 0), deck);
    }

    private void Look(Vector3 from, Vector3 at)
    {
        if (_view == null)
        {
            _view = new GameObject("Story view").AddComponent<Camera>();
            _view.CopyFrom(Camera.main);
            _view.depth = 110;
            _view.fieldOfView = 60;
        }

        _view.transform.position = from;
        _view.transform.LookAt(at);
    }

    private static bool IsBlocked(ArtilleryComputer computer, Transform wreckage)
    {
        DynamicCursorManager cursor = UnityEngine.Object.FindFirstObjectByType<DynamicCursorManager>();
        Vector3 button = computer.calculateButton.transform.position;
        Vector3 from = button + new Vector3(1.2f, 0.4f, 0);
        int layers = cursor.interactableLayers.value | cursor.cursorBlockerLayers.value;
        return Physics.Raycast(from, button - from, out RaycastHit hit, 3, layers) && hit.transform.IsChildOf(wreckage);
    }

    private static CameraZoneTrigger ComputerZone(ArtilleryComputer computer) =>
        computer.GetComponentInChildren<CameraZoneTrigger>(true);

    private static bool HasPrompt(CameraZoneTrigger zone) => zone.GetComponent<BoxCollider>().enabled;

    private static List<PunchcardRuntime> Deck() => RequisitionConsoleManager.Instance.GetAllCards().ToList();

    private static string Sheet()
    {
        Renderer paper = DeskItem.FindManual()!.transform.Find("Paper mesh").GetComponent<Renderer>();
        Texture picture = paper.sharedMaterial.GetTexture("_BaseMap");
        return picture == null ? "" : picture.name;
    }

    private static bool HasItsWords() => DeskItem.FindManual()!.transform.Find("Manual section 1 (TMP)").gameObject.activeSelf;
}
#endif
