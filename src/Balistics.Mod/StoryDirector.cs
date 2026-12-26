using Balistics.Core;
using Il2Cpp;
using Il2CppTMPro;
using UnityEngine;

namespace Balistics.Mod;

/// <summary>
/// Puts what the story says onto the game's computer: under canvas, wrecked, or as the game has it. The game keeps the
/// computer from one mission to the next, so whatever is put up here is taken down again.
/// </summary>
internal sealed class StoryDirector
{
    private const string BrokenStatePath = "Balistic Calculator Breaker/Broken state";

    // The game's layer for things that stop the cursor.
    private const string CursorBlockerLayer = "CursorRaycastBlocker";

    private static readonly Color Ink = new(0.09f, 0.07f, 0.05f);

    // The computer's clipboard in the first mission, when its own instructions are no use yet.
    private static readonly string[] HandSteps =
    {
        "1. Find your shell and charge in the firing tables, on the gunnery desk to the right.",
        "2. Work the sum on the crank calculator.",
        "3. Print the card and lay the gun by it.",
    };

    private readonly List<(TMP_Text Text, string Words)> _manualWords = new();
    private GameObject? _canvas;
    private GameObject? _wreckage;
    private bool _isStationOff;

    public GameObject? Canvas => _canvas;

    public GameObject? Wreckage => _wreckage;

    /// <summary>Call about once a second.</summary>
    public void Update(StoryMission? story)
    {
        ArtilleryComputer computer =
            UnityEngine.Object.FindFirstObjectByType<ArtilleryComputer>(FindObjectsInactive.Include);
        if (computer == null)
        {
            return;
        }

        ComputerState state = story?.Computer ?? ComputerState.Working;
        ShowCanvas(computer.transform, state == ComputerState.Covered);
        ShowWreckage(computer.transform, state == ComputerState.Broken);
        SwitchStation(computer.transform, state != ComputerState.Covered);
        ShowHandSteps(story is { TeachesTheHandMethod: true });
        RepairCard.Update(story is { OffersRepair: true });
    }

    private void ShowCanvas(Transform computer, bool isShown)
    {
        if (!isShown)
        {
            if (_canvas != null)
            {
                UnityEngine.Object.Destroy(_canvas);
            }

            _canvas = null;
            return;
        }

        if (_canvas == null)
        {
            _canvas = BuildCanvas(computer);
        }
    }

    private static GameObject? BuildCanvas(Transform computer)
    {
        Shapes? shapes = DeskItem.MakeShapes(out GameObject? template);
        if (shapes == null)
        {
            return null;
        }

        GameObject canvas = Shapes.Child("Balistics canvas", computer).gameObject;
        canvas.transform.rotation = Quaternion.identity;
        BunkerModels.Add("canvas", "Canvas", canvas.transform, shapes);
        int layer = LayerMask.NameToLayer(CursorBlockerLayer);
        foreach (MeshFilter cloth in canvas.GetComponentsInChildren<MeshFilter>())
        {
            cloth.gameObject.layer = layer;
            cloth.gameObject.AddComponent<MeshCollider>().sharedMesh = cloth.sharedMesh;
        }

        foreach (PropMarker marker in BunkerModels.Markers("canvas"))
        {
            AddNotice(canvas.transform, marker, shapes);
        }

        UnityEngine.Object.Destroy(template);
        return canvas;
    }

    // High Command's note, pinned to the canvas. The marker's main axis points out of the paper, at the reader.
    private static void AddNotice(Transform canvas, PropMarker marker, Shapes shapes)
    {
        Transform notice = Shapes.Child("Notice", canvas);
        notice.localPosition = BunkerModels.ToUnity(marker.Position);
        notice.localRotation = Quaternion.LookRotation(-BunkerModels.ToUnity(marker.Main), Vector3.up);
        shapes.Box("Paper", notice, shapes.Paper(new Color(0.82f, 0.76f, 0.62f)),
            new Vector3(-0.17f, -0.11f, 0), new Vector3(0.17f, 0.11f, 0.004f));
        Write(notice, shapes, "HIGH COMMAND", 0.062f, 0.03f);
        Write(notice, shapes, "ARTILLERY COMPUTER", 0.018f, 0.024f);
        Write(notice, shapes, "AWAITING DELIVERY", -0.014f, 0.024f);
        Write(notice, shapes, "Lay all guns by hand", -0.056f, 0.019f);
        Write(notice, shapes, "until the fitters release it.", -0.082f, 0.019f);
    }

    private static void Write(Transform notice, Shapes shapes, string words, float height, float size)
    {
        TextMeshPro label = shapes.Label(words, notice, Ink, words, size);
        label.transform.localPosition = new Vector3(0, height, -0.001f);
    }

    // The game's own smoke, sparks and click blockers, copied. Its broken computer is left alone, so that the game
    // never counts ours as broken, and never saves it so.
    private void ShowWreckage(Transform computer, bool isShown)
    {
        if (!isShown)
        {
            if (_wreckage != null)
            {
                UnityEngine.Object.Destroy(_wreckage);
            }

            _wreckage = null;
            return;
        }

        Transform broken = computer.Find(BrokenStatePath);
        if (_wreckage != null || broken == null)
        {
            return;
        }

        // The original is switched off, so the copy's scripts haven't started when they are taken off it.
        GameObject copy = UnityEngine.Object.Instantiate(broken.gameObject, computer, true);
        copy.name = "Balistics wreckage";
        foreach (MissionAdvanceReaction reaction in copy.GetComponents<MissionAdvanceReaction>())
        {
            UnityEngine.Object.DestroyImmediate(reaction);
        }

        foreach (Interactable interactable in copy.GetComponents<Interactable>())
        {
            UnityEngine.Object.DestroyImmediate(interactable);
        }

        copy.SetActive(true);
        _wreckage = copy;
    }

    // Under canvas there is nothing to stand at, so the floor in front that brings up the E prompt is switched off. It
    // is switched back on only if it was this that switched it off.
    private void SwitchStation(Transform computer, bool isOn)
    {
        CameraZoneTrigger zone = computer.GetComponentInChildren<CameraZoneTrigger>(true);
        BoxCollider? floor = zone == null ? null : zone.GetComponent<BoxCollider>();
        if (floor == null || (isOn && !_isStationOff))
        {
            return;
        }

        floor.enabled = isOn;
        _isStationOff = !isOn;
    }

    private void ShowHandSteps(bool isShown)
    {
        if (isShown == (_manualWords.Count > 0))
        {
            return;
        }

        if (!isShown)
        {
            foreach ((TMP_Text text, string words) in _manualWords)
            {
                if (text != null)
                {
                    text.text = words;
                    Localise(text, true);
                }
            }

            _manualWords.Clear();
            return;
        }

        PickUpZoomTarget? manual = DeskItem.FindManual();
        if (manual == null)
        {
            return;
        }

        for (int step = 0; step < HandSteps.Length; step++)
        {
            Transform section = manual.transform.Find($"Manual section {step + 1} (TMP)");
            TMP_Text? text = section == null ? null : section.GetComponent<TMP_Text>();
            if (text == null)
            {
                continue;
            }

            _manualWords.Add((text, text.text));
            // The game would put its own words back.
            Localise(text, false);
            text.text = HandSteps[step];
        }
    }

    private static void Localise(TMP_Text text, bool isOn)
    {
        StaticLocalisedText localised = text.GetComponent<StaticLocalisedText>();
        if (localised != null)
        {
            localised.enabled = isOn;
        }
    }
}
