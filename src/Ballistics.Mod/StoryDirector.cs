using Ballistics.Core;
using Il2Cpp;
using Il2CppInterop.Runtime;
using Il2CppTMPro;
using UnityEngine;

namespace Ballistics.Mod;

/// <summary>
/// Puts what the story says onto the game's computer: under a blanket, wrecked, or as the game has it. The game keeps the
/// computer from one mission to the next, so whatever is put up here is taken down again.
/// </summary>
internal sealed class StoryDirector
{
    /// <summary>The computer's clipboard while it hangs on the blanket, and where it came from.</summary>
    private sealed record Hung(PickUpZoomTarget Manual, Vector3 Position, Quaternion Rotation);

    private const string BrokenStatePath = "Balistic Calculator Breaker/Broken state";

    // As the game's own dust sheet over the requisition console: its layer, and the padlock it shows under the cursor.
    private const int CoverLayer = 8;
    private const string PadlockCursor = "Lock";
    // The first missions' scene lays a sheet of its own over the top of the computer, which would poke through ours.
    private const string GameSheet = "windage tarp";

    // The blanket's two cloths. The second is pressed flat where the clipboard hangs.
    private const string Cloth = "Blanket";
    private const string ClothForClipboard = "BlanketHand";

    private static readonly Color Ink = new(0.09f, 0.07f, 0.05f);
    private static readonly Color StapleSteel = new(0.16f, 0.16f, 0.15f);
    private static readonly Color Red = new(0.55f, 0.17f, 0.13f);
    // Red lettering on the paper is lost in the bunker's red light.
    private static readonly Color DarkRed = new(0.24f, 0.05f, 0.04f);
    private static readonly Color Pale = new(0.86f, 0.80f, 0.68f);

    private readonly List<GameObject> _hiddenFromManual = new();
    private List<(Renderer Part, Material Before)>? _manualPaper;
    private Texture2D? _byHand;
    private readonly List<Renderer> _hiddenSheets = new();
    private GameObject? _blanket;
    private Hung? _hung;
    private GameObject? _putAway;
    private GameObject? _wreckage;
    private bool _isStationOff;

    public GameObject? Blanket => _blanket;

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
        bool isCovered = state == ComputerState.Covered;
        bool teachesByHand = story is { TeachesTheHandMethod: true };
        ShowBlanket(computer.transform, isCovered, teachesByHand);
        ShowGameSheet(!isCovered);
        // The computer's clipboard is only of use under the blanket while it carries the sheet on working by hand.
        PlaceClipboard(isCovered && teachesByHand, isCovered && !teachesByHand);
        ShowWreckage(computer.transform, state == ComputerState.Broken);
        SwitchStation(computer.transform, !isCovered);
        ShowHandSheet(teachesByHand);
        RepairCard.Update(story is { OffersRepair: true });
    }

    private void ShowBlanket(Transform computer, bool isShown, bool isForClipboard)
    {
        if (!isShown)
        {
            if (_blanket != null)
            {
                UnityEngine.Object.Destroy(_blanket);
            }

            _blanket = null;
            return;
        }

        if (_blanket == null)
        {
            _blanket = BuildBlanket(computer);
        }

        if (_blanket != null)
        {
            ShowCloth(_blanket.transform, Cloth, !isForClipboard);
            ShowCloth(_blanket.transform, ClothForClipboard, isForClipboard);
        }
    }

    private static void ShowCloth(Transform blanket, string part, bool isShown)
    {
        Transform cloth = blanket.Find($"{part} cloth");
        if (cloth != null)
        {
            cloth.gameObject.SetActive(isShown);
        }
    }

    private static GameObject? BuildBlanket(Transform computer)
    {
        Shapes? shapes = DeskItem.MakeShapes(out GameObject? template);
        if (shapes == null)
        {
            return null;
        }

        GameObject blanket = Shapes.Child("Ballistics blanket", computer).gameObject;
        blanket.transform.rotation = Quaternion.identity;
        BunkerModels.Add("blanket", Cloth, blanket.transform, shapes);
        BunkerModels.Add("blanket", ClothForClipboard, blanket.transform, shapes);
        Texture2D? padlock = FindPicture(PadlockCursor);
        foreach (MeshFilter cloth in blanket.GetComponentsInChildren<MeshFilter>())
        {
            cloth.gameObject.layer = CoverLayer;
            cloth.gameObject.AddComponent<MeshCollider>().sharedMesh = cloth.sharedMesh;
            if (padlock != null)
            {
                Interactable locked = cloth.gameObject.AddComponent<Interactable>();
                locked.cursorOverride = padlock;
                locked.promptText = "";
            }
        }

        foreach (PropMarker marker in BunkerModels.Markers("blanket").Where(marker => marker.Prop == "notice"))
        {
            AddNotice(blanket.transform, marker, shapes);
        }

        UnityEngine.Object.Destroy(template);
        return blanket;
    }

    private static Texture2D? FindPicture(string name)
    {
        foreach (UnityEngine.Object found in Resources.FindObjectsOfTypeAll(Il2CppType.Of<Texture2D>()))
        {
            if (found.name == name)
            {
                return found.Cast<Texture2D>();
            }
        }

        return null;
    }

    // Only its drawing is switched off, so that the game's own mission steps find it as they left it.
    private void ShowGameSheet(bool isShown)
    {
        if (isShown)
        {
            foreach (Renderer sheet in _hiddenSheets)
            {
                if (sheet != null)
                {
                    sheet.enabled = true;
                }
            }

            _hiddenSheets.Clear();
            return;
        }

        // Looked for each time, because the mission's scene can arrive after ours.
        GameObject found = GameObject.Find(GameSheet);
        Renderer? renderer = found == null ? null : found.GetComponent<Renderer>();
        if (renderer != null && renderer.enabled)
        {
            renderer.enabled = false;
            _hiddenSheets.Add(renderer);
        }
    }

    private void PlaceClipboard(bool isOnBlanket, bool isPutAway)
    {
        // Back before it is moved, and away only once it is home again.
        if (!isPutAway && _putAway != null)
        {
            _putAway.SetActive(true);
            _putAway = null;
        }

        HangClipboard(isOnBlanket);
        if (!isPutAway || _putAway != null || _hung != null)
        {
            return;
        }

        PickUpZoomTarget? manual = DeskItem.FindManual();
        if (manual == null || manual.IsHeld || manual.IsMoving || !manual.gameObject.activeSelf)
        {
            return;
        }

        _putAway = manual.gameObject;
        _putAway.SetActive(false);
    }

    // The computer's clipboard would be under the blanket, so it hangs on the front of it meanwhile.
    private void HangClipboard(bool isOnBlanket)
    {
        // A reloaded scene brings a new clipboard, already in its own place.
        if (_hung != null && _hung.Manual == null)
        {
            _hung = null;
            DeskItem.ManualHomeRotation = null;
        }

        if (isOnBlanket == (_hung != null))
        {
            return;
        }

        PickUpZoomTarget? manual = _hung?.Manual ?? DeskItem.FindManual();
        if (manual == null || manual.IsHeld || manual.IsMoving)
        {
            return;
        }

        if (!isOnBlanket)
        {
            manual.transform.localPosition = _hung!.Position;
            manual.transform.localRotation = _hung.Rotation;
            _hung = null;
            DeskItem.ManualHomeRotation = null;
        }
        else
        {
            Transform? paper = manual.transform.Find("Paper mesh");
            PropMarker? place = BunkerModels.Markers("blanket").FirstOrDefault(marker => marker.Prop == "clipboard");
            if (_blanket == null || paper == null || place == null)
            {
                return;
            }

            _hung = new Hung(manual, manual.transform.localPosition, manual.transform.localRotation);
            DeskItem.ManualHomeRotation = _hung.Rotation;

            // On the computer it hangs upright, facing the player. Here it leans back with the cloth.
            Transform blanket = _blanket.transform;
            Vector3 upright = blanket.TransformDirection(Vector3.right);
            Vector3 leaning = blanket.TransformDirection(BunkerModels.ToUnity(place.Main));
            Quaternion lean = Quaternion.FromToRotation(upright, leaning);
            Vector3 middle = paper.GetComponent<Renderer>().bounds.center;
            manual.transform.position = blanket.TransformPoint(BunkerModels.ToUnity(place.Position))
                + (lean * (manual.transform.position - middle));
            manual.transform.rotation = lean * manual.transform.rotation;
        }

        // The game puts a picked-up clipboard back where it last noted it was.
        manual.CaptureOriginalState();
    }

    // High Command's note, pinned to the blanket. The marker's main axis points out of the paper, at the reader, and
    // its side axis up the paper.
    private static void AddNotice(Transform blanket, PropMarker marker, Shapes shapes)
    {
        Transform notice = Shapes.Child("Notice", blanket);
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

        // A staple across each corner, each a little askew as if driven in by hand.
        foreach ((float across, float up, float tilt) in new[] { (-1f, 1f, 40f), (1f, 1f, -36f), (-1f, -1f, -43f), (1f, -1f, 38f) })
        {
            Transform staple = Shapes.Child("Staple", notice);
            staple.localPosition = new Vector3(across * 0.186f, up * 0.113f, -0.003f);
            staple.localRotation = Quaternion.Euler(0, 0, tilt);
            shapes.Box("Wire", staple, shapes.Paint(StapleSteel, 0.85f, 0.65f),
                new Vector3(-0.021f, -0.004f, -0.0025f), new Vector3(0.021f, 0.004f, 0.0025f));
        }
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
        copy.name = "Ballistics wreckage";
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

    // Under the blanket there is nothing to stand at, so the floor in front that brings up the E prompt is switched off. It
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
        Material sheet = new(paper.GetComponent<Renderer>().sharedMaterial) { name = "Ballistics hand sheet" };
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
