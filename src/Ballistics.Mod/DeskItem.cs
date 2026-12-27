using Il2Cpp;
using Il2CppInterop.Runtime;
using MelonLoader;
using UnityEngine;
using UnityEngine.Events;

namespace Ballistics.Mod;

/// <summary>The cursor's picture while it is over something of ours.</summary>
internal enum Pointer
{
    Normal,
    Hand,
    Pencil,
    DragUpDown,
    Drag,
}

/// <summary>
/// Something of ours that lies in the bunker and can be picked up. It is a copy of the game's manual by the computer,
/// which brings the pickup, the sound, the freed mouse and Esc to put it down, with our own shapes inside.
/// </summary>
internal abstract class DeskItem
{
    private const string ManualName = "Operating Manual_Balistic Calculator Variant";
    private const string TextName = "Manual section 1 (TMP)";

    private GameObject? _item;
    private GameObject? _holder;
    private PickUpZoomTarget? _pickUp;
    private Interactable? _interactable;
    private DynamicCursorManager? _cursor;
    private float _nextBuild;
    private bool _hasWarned;
    private bool _wasPressed;
    private readonly List<InteractableRuntimeCursorOverride> _cursorOverrides = new();
    private Texture2D? _hand;
    private Texture2D? _pencil;
    private Texture2D? _upDown;
    private Texture2D? _move;
    private Pointer _pointer;

    protected DeskItem(MelonLogger.Instance log) => Log = log;

    public bool IsHeld => _pickUp != null && _pickUp.IsHeld;

    public bool IsBuilt => _item != null;

    protected MelonLogger.Instance Log { get; }

    protected bool IsMoving => _pickUp != null && _pickUp.IsMoving;

    /// <summary>The name in the cursor's tooltip.</summary>
    protected abstract string Name { get; }

    /// <summary>Where it rests, in the turret's space.</summary>
    protected abstract Vector3 RestingPlace { get; }

    protected abstract float RestingSize { get; }

    /// <summary>Where it is held, from the camera: right, up and forward.</summary>
    protected abstract Vector3 HeldPosition { get; }

    /// <summary>How large it is held. The manual it is copied from shrinks to 0.78.</summary>
    protected virtual float HeldSize => 1;

    /// <summary>
    /// The box a click finds while it rests, in the page space: width, height and depth. Null keeps the manual's.
    /// </summary>
    protected virtual (Vector3 Middle, Vector3 Size)? ClickBox => null;

    /// <summary>The invisible panel behind a held item, in the manual's own x, y and z.</summary>
    protected virtual Vector3 ShieldSize => new(0.55f, 0.02f, 0.36f);

    /// <summary>True to keep the manual's clipboard and paper, to put our own picture on.</summary>
    protected virtual bool KeepsPaper => false;

    /// <summary>The cursor on screen, or null if there is none.</summary>
    protected Vector2? Cursor { get; private set; }

    /// <summary>True on the frame the mouse button goes down.</summary>
    protected bool IsClick { get; private set; }

    protected bool IsPressed { get; private set; }

    /// <summary>The camera the player sees through.</summary>
    protected Camera? Eye
    {
        get
        {
            Camera camera = _cursor == null ? Camera.main : _cursor.raycastCamera;
            return camera == null ? Camera.main : camera;
        }
    }

    /// <summary>
    /// Builds the item if it is gone, shows or hides it, and reads the mouse. Call every frame; returns true when
    /// there is an item to work with.
    /// </summary>
    /// <param name="isAvailable">True while a mission runs.</param>
    protected bool Prepare(bool isAvailable)
    {
        // A scene change can destroy the objects, and then they equal null again.
        if (_item == null)
        {
            if (isAvailable && Time.unscaledTime >= _nextBuild)
            {
                _nextBuild = Time.unscaledTime + 2;
                Build();
            }

            return false;
        }

        if (_item.activeSelf != isAvailable && !IsHeld && !IsMoving)
        {
            _item.SetActive(isAvailable);
            _holder!.SetActive(isAvailable);
        }

        if (!_item.activeSelf)
        {
            return false;
        }

        ReadMouse();
        if (!IsHeld && IsClick && !IsMoving && _cursor!.CurrentHover != null && _cursor.CurrentHover == _interactable)
        {
            PickUp();
            // This click is spent.
            IsClick = false;
        }

        return true;
    }

    public virtual void PickUp()
    {
        _pickUp!.PickUp();
        // The manual's click did this. It also keeps Esc from opening the menu while the item is up.
        Transform shield = _item!.transform.Find("Close Collider");
        if (shield != null)
        {
            shield.gameObject.SetActive(true);
        }
    }

    public virtual void PutBack()
    {
        ShowPointer(Pointer.Normal);
        _pickUp!.Release();
    }

    /// <summary>Changes the cursor while it is over something on the held item.</summary>
    public void ShowPointer(Pointer pointer)
    {
        // Esc puts an item down without telling us, so a put-down item always has the ordinary cursor.
        if (!IsHeld && pointer != Pointer.Normal)
        {
            pointer = Pointer.Normal;
        }

        if (pointer == _pointer)
        {
            return;
        }

        _pointer = pointer;
        Texture2D? picture = pointer switch
        {
            Pointer.Hand => _hand,
            Pointer.Pencil => _pencil,
            Pointer.DragUpDown => _upDown,
            Pointer.Drag => _move,
            _ => null,
        };
        foreach (InteractableRuntimeCursorOverride cursorOverride in _cursorOverrides)
        {
            if (cursorOverride == null)
            {
                continue;
            }

            if (picture == null)
            {
                cursorOverride.ClearAll();
            }
            else
            {
                // While the button is down the game asks for the grab picture, so both are set.
                cursorOverride.SetHoverOverride(picture);
                cursorOverride.SetGrabOverride(picture);
            }
        }

        // The game only redraws the cursor when it moves to another object.
        UnifiedCursorUI ui = UnityEngine.Object.FindFirstObjectByType<UnifiedCursorUI>();
        if (ui != null)
        {
            ui.ForceRefreshVisual();
        }
    }

    /// <summary>Lays out what goes on the item and returns the part that stays behind when it is picked up.</summary>
    /// <param name="pageSpace">The item's own space: x right, y up and z away from the reader.</param>
    /// <param name="stand">Where to build what stays behind, already placed and turned.</param>
    protected abstract GameObject BuildContents(Transform pageSpace, Transform stand, Shapes shapes);

    /// <summary>Where the cursor meets the flat surface facing the reader at this transform, in its own space.</summary>
    protected bool TryFindOn(Transform surface, Vector2 screen, out Vector2 point)
    {
        point = Vector2.zero;
        Camera? camera = Eye;
        if (camera == null)
        {
            return false;
        }

        Ray ray = camera.ScreenPointToRay(screen);
        Plane plane = new(surface.forward, surface.position);
        if (!plane.Raycast(ray, out float distance))
        {
            return false;
        }

        Vector3 local = surface.InverseTransformPoint(ray.GetPoint(distance));
        point = new Vector2(local.x, local.y);
        return true;
    }

    private void ReadMouse()
    {
        if (_cursor == null)
        {
            _cursor = UnityEngine.Object.FindFirstObjectByType<DynamicCursorManager>();
        }

        if (_cursor == null)
        {
            Cursor = null;
            IsClick = false;
            IsPressed = false;
            return;
        }

        Cursor = TeleprinterLineRangeSelector3D.GetCursorScreenPositionFromManager(_cursor);
        IsPressed = _cursor._clickPressed;
        IsClick = IsPressed && !_wasPressed;
        _wasPressed = IsPressed;
    }

    /// <summary>
    /// Shapes painted and lettered like the game's, or null if the manual isn't there. Destroy the template after use.
    /// </summary>
    public static Shapes? MakeShapes(out GameObject? template)
    {
        template = null;
        PickUpZoomTarget? manual = FindManual();
        Material? surface = FindSurface();
        Transform? text = manual == null ? null : manual.transform.Find(TextName);
        if (surface == null || text == null)
        {
            return null;
        }

        template = UnityEngine.Object.Instantiate(text.gameObject);
        template.SetActive(false);
        return new Shapes(surface, template);
    }

    private void Build()
    {
        PickUpZoomTarget? manual = FindManual();
        Material? surface = FindSurface();
        if (manual == null || surface == null || manual.transform.Find(TextName) == null)
        {
            if (!_hasWarned)
            {
                _hasWarned = true;
                Log.Warning($"The game's calculator manual was not found, so there is no {Name.ToLowerInvariant()}.");
            }

            return;
        }

        if (manual.IsHeld || manual.IsMoving)
        {
            return;
        }

        GameObject item = UnityEngine.Object.Instantiate(manual.gameObject, manual.transform.parent, false);
        item.name = Name;
        // Story mode may have put the manual away, and a copy of it starts out the same.
        item.SetActive(true);
        item.transform.localPosition = RestingPlace;
        item.transform.localRotation = ManualHomeRotation ?? manual.transform.localRotation;
        item.transform.localScale = Vector3.one * RestingSize;

        GameObject text = UnityEngine.Object.Instantiate(manual.transform.Find(TextName).gameObject);
        text.SetActive(false);
        RemoveManualParts(item.transform, KeepsPaper);

        // The manual lies in its own x and z, facing y. This is the way its text is turned.
        Transform page = Shapes.Child("Page space", item.transform);
        page.localRotation = Quaternion.LookRotation(Vector3.down, Vector3.back);

        Transform stand = Shapes.Child($"Ballistics {Name} stand", manual.transform.parent);
        stand.localPosition = RestingPlace;
        stand.localRotation = item.transform.localRotation * page.localRotation;
        _holder = BuildContents(page, stand, new Shapes(surface, text));
        UnityEngine.Object.Destroy(text);

        _pickUp = item.GetComponent<PickUpZoomTarget>();
        _pickUp.positionOffset = HeldPosition;
        _pickUp.focusScaleMultiplier = Vector3.one * HeldSize;
        _interactable = item.GetComponent<Interactable>();
        if (ClickBox is (Vector3 middle, Vector3 size))
        {
            BoxCollider collider = item.GetComponent<BoxCollider>();
            // The page space's height runs along the item's -z, and its depth along -y.
            collider.center = new Vector3(middle.x, -middle.z, -middle.y);
            collider.size = new Vector3(size.x, size.z, size.y);
        }

        _cursorOverrides.Clear();
        _pointer = Pointer.Normal;
        _cursorOverrides.Add(item.AddComponent<InteractableRuntimeCursorOverride>());
        FindCursorPictures();

        // The manual's click toggles it. These items decide for themselves what a click does.
        item.GetComponent<LookAtTarget>().onClickDown = new UnityEvent();
        Transform shield = item.transform.Find("Close Collider");
        if (shield != null)
        {
            shield.GetComponent<LookAtTarget>().onClickDown = new UnityEvent();
            shield.localScale = ShieldSize;
            _cursorOverrides.Add(shield.gameObject.AddComponent<InteractableRuntimeCursorOverride>());
            shield.gameObject.SetActive(false);
        }

        item.SetActive(true);
        _item = item;
        OnBuilt();
    }

    protected virtual void OnBuilt()
    {
    }

    /// <summary>Whether a child of the manual is part of the clipboard, not something written or drawn on it.</summary>
    public static bool IsClipboardPart(string name)
    {
        return name is "ClipBoard" or "Paper mesh" or "Close Collider" or "SFX_clipboard_zoom";
    }

    /// <summary>The game's calculator manual, which the items are copies of.</summary>
    /// <summary>How the manual is turned in its own place, while story mode has it hanging elsewhere.</summary>
    public static Quaternion? ManualHomeRotation { get; set; }

    public static PickUpZoomTarget? FindManual()
    {
        foreach (UnityEngine.Object found in Resources.FindObjectsOfTypeAll(Il2CppType.Of<PickUpZoomTarget>()))
        {
            PickUpZoomTarget manual = found.Cast<PickUpZoomTarget>();
            if (manual.gameObject.name == ManualName && manual.gameObject.scene.IsValid())
            {
                return manual;
            }
        }

        return null;
    }

    // Any plain lit material will do. Its textures and colour are replaced, but its shader must be one the game kept.
    private static Material? FindSurface()
    {
        Material? fallback = null;
        foreach (UnityEngine.Object found in Resources.FindObjectsOfTypeAll(Il2CppType.Of<Material>()))
        {
            Material material = found.Cast<Material>();
            if (material.shader == null || material.shader.name != "Universal Render Pipeline/Lit" ||
                material.renderQueue > 2000 || material.name == "Ballistics paint")
            {
                continue;
            }

            if (material.shaderKeywords.Length == 0)
            {
                return material;
            }

            // A metal map would turn the paper to metal once its texture is gone.
            if (fallback == null && !material.IsKeywordEnabled("_METALLICSPECGLOSSMAP"))
            {
                fallback = material;
            }
        }

        return fallback;
    }

    // The pictures the game's own controls use.
    private void FindCursorPictures()
    {
        foreach (UnityEngine.Object found in Resources.FindObjectsOfTypeAll(Il2CppType.Of<Texture2D>()))
        {
            switch (found.name)
            {
                case "openhand":
                    _hand = found.Cast<Texture2D>();
                    break;
                // The game's own pencil over teleprinter text, which copies to the clipboard.
                case "pencil_Dark":
                    _pencil = found.Cast<Texture2D>();
                    break;
                case "ns-resize":
                    _upDown = found.Cast<Texture2D>();
                    break;
                case "dnd-move":
                    _move = found.Cast<Texture2D>();
                    break;
            }
        }
    }

    private static void RemoveManualParts(Transform item, bool keepsPaper)
    {
        for (int index = item.childCount - 1; index >= 0; index--)
        {
            GameObject child = item.GetChild(index).gameObject;
            bool isPaper = keepsPaper && child.name is "ClipBoard" or "Paper mesh";
            if (!isPaper && child.name is not ("Close Collider" or "SFX_clipboard_zoom"))
            {
                UnityEngine.Object.DestroyImmediate(child);
            }
        }
    }
}
