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
    private static readonly Color Red = new(0.55f, 0.17f, 0.13f);
    // Red lettering on the paper is lost in the bunker's red light.
    private static readonly Color DarkRed = new(0.24f, 0.05f, 0.04f);
    private static readonly Color Pale = new(0.86f, 0.80f, 0.68f);

    private readonly List<GameObject> _hiddenFromManual = new();
    private List<(Renderer Part, Material Before)>? _manualPaper;
    private Texture2D? _byHand;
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
        ShowHandSheet(story is { TeachesTheHandMethod: true });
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

    // High Command's note, pinned to the canvas. The marker's main axis points out of the paper, at the reader, and
    // its side axis up the paper.
    private static void AddNotice(Transform canvas, PropMarker marker, Shapes shapes)
    {
        Transform notice = Shapes.Child("Notice", canvas);
        notice.localPosition = BunkerModels.ToUnity(marker.Position);
        notice.localRotation =
            Quaternion.LookRotation(-BunkerModels.ToUnity(marker.Main), BunkerModels.ToUnity(marker.Side));
        shapes.Box("Paper", notice, shapes.Paper(new Color(0.82f, 0.76f, 0.62f)),
            new Vector3(-0.21f, -0.135f, 0), new Vector3(0.21f, 0.135f, 0.002f));
        shapes.Box("Band", notice, Red, new Vector3(-0.21f, 0.075f, -0.001f), new Vector3(0.21f, 0.135f, 0));
        Write(notice, shapes, "AWAITING DELIVERY", Pale, 0.105f, 0.030f);
        Write(notice, shapes, "ARTILLERY COMPUTER", Ink, 0.045f, 0.023f);
        Write(notice, shapes, "Calculating drum on order.", Ink, 0.008f, 0.017f);
        Write(notice, shapes, "Lay all guns by hand until", Ink, -0.030f, 0.017f);
        Write(notice, shapes, "the fitters release it.", Ink, -0.060f, 0.017f);
        Write(notice, shapes, "High Command, Engineers", DarkRed, -0.105f, 0.015f);
    }

    private static void Write(Transform notice, Shapes shapes, string words, Color color, float height, float size)
    {
        TextMeshPro label = shapes.Label(words, notice, color, words, size);
        label.transform.localPosition = new Vector3(0, height, -0.002f);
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

    // The computer's clipboard explains the computer, which is no use in the first mission. It gets our sheet on
    // working by hand instead, and gives up its own words and drawings while it has it.
    private void ShowHandSheet(bool isShown)
    {
        if (isShown == (_manualPaper != null))
        {
            return;
        }

        if (!isShown)
        {
            foreach ((Renderer part, Material before) in _manualPaper!)
            {
                if (part != null)
                {
                    part.sharedMaterial = before;
                }
            }

            foreach (GameObject child in _hiddenFromManual)
            {
                if (child != null)
                {
                    child.SetActive(true);
                }
            }

            _manualPaper = null;
            _hiddenFromManual.Clear();
            return;
        }

        PickUpZoomTarget? manual = DeskItem.FindManual();
        Transform? paper = manual == null ? null : manual.transform.Find("Paper mesh");
        if (paper == null)
        {
            return;
        }

        _byHand = _byHand != null ? _byHand : GuideItem.LoadSheet("by-hand.jpg");
        Material sheet = new(paper.GetComponent<Renderer>().sharedMaterial) { name = "Balistics hand sheet" };
        GuideItem.Print(sheet, _byHand);
        _manualPaper = GuideItem.Repaper(paper, sheet);
        for (int index = 0; index < manual!.transform.childCount; index++)
        {
            GameObject child = manual.transform.GetChild(index).gameObject;
            if (child.activeSelf && !DeskItem.IsClipboardPart(child.name))
            {
                child.SetActive(false);
                _hiddenFromManual.Add(child);
            }
        }
    }
}
