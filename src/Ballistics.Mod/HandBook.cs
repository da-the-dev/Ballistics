using Ballistics.Core;
using Il2Cpp;
using Il2CppFMODUnity;
using Il2CppTMPro;
using MelonLoader;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Ballistics.Mod;

/// <summary>
/// The book that takes the clipboard's place. The game's clipboard stays and is its right page, so notes and printed
/// cards work as before, and the fire mission is on a left page of ours. Caps Lock holds it up, Tab brings it close,
/// Dragged by its cover onto the map station, it stays there until it is dragged off again.
/// </summary>
internal sealed class HandBook
{
    // Long enough for any stay at the desk. The hold is cancelled on the way out.
    private const float HoldSeconds = 100000;
    // How much of the screen's height a page takes, and at the desk where its middle is, from the bottom.
    private const float CloseHeight = 0.76f;
    // The game brings its clipboard up square to the eye, this far away, from a turn of about this many degrees.
    private const float FocusedDistance = 0.07f;
    private const float UnfocusedDegrees = 25;
    private const float DeskNearHeight = 0.84f;
    private const float DeskNearMiddle = 0.55f;
    private const float DeskFarHeight = 0.48f;
    private const float DeskFarMiddle = 0.75f;
    private const float ViewsPerSecond = 4;
    private const float Cover = 56;
    private const float PaperWithoutClip = 0.9f;
    // How far out from the pages the book can be taken hold of, and how deep the strip at the head of the right page.
    private const double GrabMargin = 150 * CardLayout.Pixel;
    private const double HeadStrip = 140 * CardLayout.Pixel;
    // The cursor moving this many pixels, on a 1964 pixel high screen, turns a click into a drag.
    private const float ClickPixels = 14;
    // The width of the open book on the map station, in metres, and how far off the player can set it down from.
    private const float TableWidth = 0.55f;
    private const float Reach = 4;
    // Let go this low on the screen and the book is back in the hand, however much of the map is behind it.
    private const float HandHeight = 0.2f;
    private const string Table = "Tactical Map/Draggable Surface";
    private const string Dial = "event:/Odometer_dials/odometerDials_play";

    private static readonly Color Leather = new(0.22f, 0.07f, 0.05f);
    private static readonly Color Red = new(0.75f, 0.10f, 0.06f);
    private static readonly (Key Key, char Letter)[] TypingKeys =
    {
        (Key.Digit0, '0'), (Key.Digit1, '1'), (Key.Digit2, '2'), (Key.Digit3, '3'), (Key.Digit4, '4'),
        (Key.Digit5, '5'), (Key.Digit6, '6'), (Key.Digit7, '7'), (Key.Digit8, '8'), (Key.Digit9, '9'),
        (Key.Numpad0, '0'), (Key.Numpad1, '1'), (Key.Numpad2, '2'), (Key.Numpad3, '3'), (Key.Numpad4, '4'),
        (Key.Numpad5, '5'), (Key.Numpad6, '6'), (Key.Numpad7, '7'), (Key.Numpad8, '8'), (Key.Numpad9, '9'),
        (Key.Period, '.'), (Key.NumpadPeriod, '.'), (Key.Comma, '.'),
    };

    private static readonly string[] NoteTags = { "MainNotes", "MarkerNotes" };

    private readonly MelonLogger.Instance _log;
    private readonly HandCard _card;
    private readonly SheetEntry _entry = new();

    private ClipboardStateController? _controller;
    // The controller's object is animated, so ours moves the one above it.
    private Transform? _mount;
    private Transform? _notepad;
    private Renderer? _board;
    private Vector3 _position;
    private Quaternion _rotation;
    private Vector3 _scale;
    private GameObject? _book;
    private CardModel? _sheet;
    private Shapes? _shapes;
    private GameObject? _underline;
    // A page's size in the world while the clipboard is as the game has it.
    private float _pageWidth;
    private float _pageHeight;
    private uint? _hold;
    // 1 while the book is where the desk holds it, 0 while it goes with the game's clipboard.
    private float _desk;
    // 1 with the book forward at the desk, 0 with the machine forward.
    private float _near;
    private DynamicCursorManager? _cursor;
    private bool _wasPressed;
    private BoxCollider? _table;
    // Where the book's spine lies on the map station and which way its top points, in the station's own space. Null
    // while the book is in the hand.
    private Vector3? _spot;
    private Vector3 _spotUp;
    private bool _isDragging;
    // Where the book was taken hold of, until it is let go or the cursor moves off with it.
    private Vector2? _heldAt;
    // What the clipboard hangs from in the game. While the book lies on the map it is taken off it, so that looking
    // about doesn't carry the book along.
    private Transform? _home;
    // The clipboard's own page, and the paper it had before it became half a book.
    private Renderer? _page;
    private Material? _pagePaper;
    private Vector3 _lyingScale;
    // From where the cursor took hold of it to its spine.
    private Vector3 _grip;
    private StudioEventEmitter? _grab;
    private StudioEventEmitter? _drop;
    // Where the fire mission's page was last drawn: its middle and one unit across and up, seen from the eye, or in
    // the world when it lies on the map. Clicks go by this, whatever the game has done to the clipboard since.
    private (Vector3 Middle, Vector3 Across, Vector3 Up)? _drawn;
    private bool _isDrawnInWorld;
    private float _nextBuild;
    // The game's own, which puts the clipboard's holder back every frame. It is off while the book is up, or cards are
    // dragged against one place and the book is drawn in another.
    private ClipboardAspectRatioOffsetFader? _fader;
    private CardDrag? _cards;

    public HandBook(MelonLogger.Instance log, HandCard card)
    {
        _log = log;
        _card = card;
    }

    /// <summary>What is being typed on the fire mission.</summary>
    public SheetEntry Entry => _entry;

    public bool IsBuilt => _book != null;

    /// <summary>True while it lies on the map station.</summary>
    public bool IsSetDown => _spot != null;

    /// <summary>Call every frame.</summary>
    /// <param name="isAvailable">True while a mission runs.</param>
    public void Update(bool isAvailable)
    {
        if (!isAvailable)
        {
            Remove();
            return;
        }

        // The eye it was taken from has gone, so it cannot go back.
        if (_book != null && _home == null)
        {
            UnityEngine.Object.Destroy(_mount!.gameObject);
            _book = null;
            _spot = null;
            _drawn = null;
            _hold = null;
        }

        if (_book == null)
        {
            if (Time.unscaledTime >= _nextBuild)
            {
                _nextBuild = Time.unscaledTime + 2;
                Build();
            }

            return;
        }

        Vector2? cursor = ReadCursor(out bool isClick, out bool isPressed);
#if SELFTEST
        isPressed |= TestIsCarrying;
#endif
        _cards!.Update(isPressed);
        HandleMouse(cursor, isClick, isPressed);
        HandleTyping();
        SheetField hovered = cursor == null ? SheetField.None : SheetAt(cursor.Value).Field;
        _sheet!.Show(_card, GameState.Conditions, _entry, hovered);
        Underline(cursor);
    }

    /// <summary>Puts the book where it belongs. Call after the game's animations.</summary>
    /// <param name="isAtDesk">True while the calculator is up.</param>
    /// <param name="view">What is brought forward there.</param>
    public void Place(bool isAtDesk, DeskView view)
    {
        if (isAtDesk)
        {
            _near = Mathf.MoveTowards(_near, view == DeskView.Book ? 1 : 0, ViewsPerSecond * Time.unscaledDeltaTime);
        }
        if (_book == null || _controller == null || _mount == null)
        {
            return;
        }

        // A book left on the map is not at the desk.
        isAtDesk &= _spot == null;
        HoldForDesk(isAtDesk);
        Camera camera = Camera.main;
        if (_spot != null && camera != null)
        {
            _desk = 0;
            Lie();
            Remember(null);
            return;
        }

        Restore();
        if (_controller.GetEffectiveState().hidden || camera == null)
        {
            _desk = 0;
            _drawn = null;
            return;
        }

        // How far the game's own animation has brought the clipboard up to the eye. Going by that, the book moves
        // exactly as the clipboard did.
        float close = Mathf.Clamp01(1 - (Quaternion.Angle(_notepad!.rotation, camera.transform.rotation) / UnfocusedDegrees));
        float halfWidth = _pageWidth / _pageHeight / camera.aspect / 2;
        float away = camera.transform.InverseTransformPoint(_notepad.position).z;
        // The spine goes mid-screen, so the right page's middle is half a page to the right of where the game has it.
        Vector3 shift = camera.ViewportToWorldPoint(new Vector3(0.5f + (CloseHeight * halfWidth), 0.5f, away)) -
            camera.ViewportToWorldPoint(new Vector3(0.5f, 0.5f, away));
        Vector3 place = _notepad.position + (shift * close);
        Quaternion rotation = _notepad.rotation;
        float size = Mathf.Lerp(1, SizeFor(camera, CloseHeight, FocusedDistance), close);

        _desk = Mathf.MoveTowards(_desk, isAtDesk ? 1 : 0, ViewsPerSecond * Time.unscaledDeltaTime);
        if (_desk > 0)
        {
            float height = Mathf.Lerp(DeskFarHeight, DeskNearHeight, _near);
            float middle = Mathf.Lerp(DeskFarMiddle, DeskNearMiddle, _near);
            Vector3 held = camera.ViewportToWorldPoint(new Vector3(0.5f + (height * halfWidth), middle, away));
            place = Vector3.Lerp(place, held, _desk);
            rotation = Quaternion.Slerp(rotation, camera.transform.rotation, _desk);
            size = Mathf.Lerp(size, SizeFor(camera, height, away), _desk);
        }

        Move(place, rotation, _scale * size);
        Remember(camera.transform);
    }

    private void Remember(Transform? eye)
    {
        Transform page = _sheet!.Root;
        Vector3 middle = page.TransformPoint(Vector3.zero);
        Vector3 across = page.TransformPoint(Vector3.right);
        Vector3 up = page.TransformPoint(Vector3.up);
        if (eye != null)
        {
            middle = eye.InverseTransformPoint(middle);
            across = eye.InverseTransformPoint(across);
            up = eye.InverseTransformPoint(up);
        }

        _isDrawnInWorld = eye == null;
        _drawn = (middle, across - middle, up - middle);
    }

    // The drawn page in the world, as of now.
    private bool TryDrawn(out Vector3 middle, out Vector3 across, out Vector3 up)
    {
        middle = across = up = Vector3.zero;
        Camera camera = Camera.main;
        if (_drawn == null || camera == null)
        {
            return false;
        }

        (middle, across, up) = _drawn.Value;
        if (!_isDrawnInWorld)
        {
            middle = camera.transform.TransformPoint(middle);
            across = camera.transform.TransformDirection(across);
            up = camera.transform.TransformDirection(up);
        }

        return true;
    }

    // Where the cursor meets the drawn page, in the page's own units.
    private bool TryFindOnPage(Vector2 screen, out Vector2 point)
    {
        point = Vector2.zero;
        if (!TryDrawn(out Vector3 middle, out Vector3 across, out Vector3 up))
        {
            return false;
        }

        Camera camera = Camera.main;
        Ray ray = new(camera.transform.position, camera.ScreenPointToRay(screen).direction);
        Plane plane = new(Vector3.Cross(across, up).normalized, middle);
        if (!plane.Raycast(ray, out float distance))
        {
            return false;
        }

        Vector3 from = ray.GetPoint(distance) - middle;
        point = new Vector2(Vector3.Dot(from, across) / across.sqrMagnitude, Vector3.Dot(from, up) / up.sqrMagnitude);
        return true;
    }

    // How many times its own size the book must be for a page to take this much of the screen's height.
    private float SizeFor(Camera camera, float height, float away)
    {
        return 2 * away * Mathf.Tan(camera.fieldOfView * Mathf.Deg2Rad / 2) * height / _pageHeight;
    }

    /// <summary>True where the cursor is on the book, so that nothing behind it takes the click.</summary>
    public bool IsUnder(Vector2 screen) => IsWithin(screen, Cover * 3 * CardLayout.Pixel);

    // Within this far of the two pages.
    private bool IsWithin(Vector2 screen, double margin)
    {
        if (_book == null || !TryFindOnPage(screen, out Vector2 point))
        {
            return false;
        }

        return point.x >= -CardLayout.HalfWidth - margin && point.x <= (CardLayout.HalfWidth * 3) + margin &&
            Math.Abs(point.y) <= CardLayout.Top + margin;
    }

    /// <summary>The mouse button went down here.</summary>
    public void Press(Vector2 screen)
    {
        // A click anywhere finishes what was being typed.
        _entry.Commit(_card);

        // The fire mission comes first: the game's notes reach past their page, over ours.
        CardHit hit = SheetAt(screen);
        if (hit.Spot == CardSpot.Field)
        {
            _entry.Start(hit.Field);
            return;
        }

        string? note = hit.Spot == CardSpot.Outside ? NoteAt(screen, out _, out _) : null;
        MapMeasurement? measurement = note == null ? null : MapMeasurement.Read(note);
        if (measurement != null)
        {
            _card.Measure(measurement);
            Tick();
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

    public void PrintCard()
    {
        if (!_card.CanPrint)
        {
            return;
        }

        if (CardPrinter.Print(_card) == null)
        {
            _log.Warning("The card printer was not found, so no card was printed.");
            return;
        }

        _log.Msg($"Printed your card: {_card.ShellText}, charge {_card.ChargeText}, {_card.ElevationText} degrees.");
    }

    /// <summary>Where a point of the fire mission is on screen. The self-test clicks there.</summary>
    public Vector2 ScreenPointOnSheet(double x, double y)
    {
        TryDrawn(out Vector3 middle, out Vector3 across, out Vector3 up);
        return Camera.main.WorldToScreenPoint(middle + (across * (float)x) + (up * (float)y));
    }

    /// <summary>Where a point of the notes is on screen. The self-test clicks there.</summary>
    public Vector2 ScreenPointOnNotes(TMP_Text notes, Vector3 point)
    {
        Vector3 onPage = _sheet!.Root.InverseTransformPoint(notes.transform.TransformPoint(point));
        return ScreenPointOnSheet(onPage.x, onPage.y);
    }

    /// <summary>The clipboard goes back to being a clipboard.</summary>
    public void Remove()
    {
        if (_book == null)
        {
            return;
        }

        HoldForDesk(false);
        Restore();
        _cards?.Remove();
        if (_fader != null)
        {
            _fader.enabled = true;
        }

        _entry.Cancel();
        if (_page != null)
        {
            _page.sharedMaterial = _pagePaper;
        }

        if (_board != null)
        {
            _board.enabled = true;
        }

        UnityEngine.Object.Destroy(_book);
        if (_underline != null)
        {
            UnityEngine.Object.Destroy(_underline);
        }

        _book = null;
        _spot = null;
        _isDragging = false;
        _heldAt = null;
        _table = null;
        _drawn = null;
    }

#if SELFTEST
    /// <summary>Sets it down in the middle of the map station, for a picture. The menu's camera never looks there.</summary>
    public void SetDownForTest()
    {
        if (FindTable())
        {
            _spot = _table!.center;
            _spotUp = _table.transform.InverseTransformDirection(Vector3.forward);
        }
    }

    public void PickBackUp() => _spot = null;

    /// <summary>Where something in the world is on the pages, in the fire mission page's units.</summary>
    public Vector3 WorldPoint(float x, float y) => _sheet!.Root.TransformPoint(new Vector3(x, y, 0));

    public bool TestIsCarrying { get; set; }

    public bool IsCardAt(Vector2 screen) => _cards!.IsCardAt(screen);

    public Vector3 PagePoint(Vector3 world) => _sheet!.Root.InverseTransformPoint(world);

    /// <summary>How far the page is from where it was last drawn, in metres.</summary>
    public float DrawnGap() => TryDrawn(out Vector3 middle, out _, out _)
        ? Vector3.Distance(middle, _sheet!.Root.position)
        : float.MaxValue;
#endif

    private void Build()
    {
        NotepadSection section = NotepadSection.ResolveByTag("MainNotes");
        if (section == null || section.TargetText == null)
        {
            return;
        }

        ClipboardStateController controller = section.TargetText.GetComponentInParent<ClipboardStateController>();
        if (controller == null || controller.transform.parent == null)
        {
            return;
        }

        Transform? notepad = controller.transform.Find("Notepad");
        MeshFilter? page = null;
        Renderer? board = null;
        foreach (MeshFilter mesh in controller.GetComponentsInChildren<MeshFilter>(true))
        {
            if (mesh.name == "page" && page == null)
            {
                page = mesh;
            }
            else if (mesh.name == "board_1")
            {
                board = mesh.GetComponent<Renderer>();
            }
        }

        if (notepad == null || page == null)
        {
            return;
        }

        Shapes? shapes = DeskItem.MakeShapes(out GameObject? template);
        if (shapes == null)
        {
            return;
        }

        _controller = controller;
        _mount = controller.transform.parent;
        _home = _mount.parent;
        _notepad = notepad;
        _board = board;
        _shapes = shapes;
        _position = _mount.localPosition;
        _rotation = _mount.localRotation;
        _scale = _mount.localScale;
        _fader = controller.GetComponent<ClipboardAspectRatioOffsetFader>();
        if (_fader == null)
        {
            GameProps.Note("the clipboard's fader");
        }
        else
        {
            _fader.enabled = false;
        }

        // The paper lies in its own x and z.
        Vector3 size = page.sharedMesh.bounds.size;
        _pageWidth = page.transform.TransformVector(new Vector3(size.x, 0, 0)).magnitude;
        _pageHeight = page.transform.TransformVector(new Vector3(0, 0, size.z)).magnitude;

        _book = Shapes.Child("Ballistics hand book", notepad).gameObject;
        Transform root = _book.transform;
        // Square to the writing, a hair behind the game's paper.
        root.position = page.transform.TransformPoint(page.sharedMesh.bounds.center);
        root.rotation = notepad.rotation;
        float unit = _pageHeight / (float)(CardLayout.Top - CardLayout.Bottom);
        root.localScale = Vector3.one * (unit / notepad.lossyScale.x);

        // Both pages are the clipboard's page, so that they are the same colour. The top of its picture is left out:
        // the shadow of the clip is painted there, and a book has none.
        _page = page.GetComponent<Renderer>();
        _pagePaper = _page.sharedMaterial;
        Material white = new(_pagePaper) { name = "Ballistics paint" };
        white.mainTextureScale = new Vector2(1, PaperWithoutClip);
        _page.sharedMaterial = white;
        _sheet = new CardModel(root, shapes, white);
        float pageWidth = (float)(CardLayout.HalfWidth * 2);
        _sheet.Root.localPosition = new Vector3(-pageWidth, 0, 0);
        CopyPage(page, white, root, root.TransformVector(_sheet.Root.localPosition));
        float edge = Cover * (float)CardLayout.Pixel;
        float top = (float)CardLayout.Top + edge;
        float half = (float)CardLayout.HalfWidth;
        shapes.Box("Cover", root, Leather, new Vector3(-half - pageWidth - edge, -top, 0.004f), new Vector3(half + edge, top, 0.006f));
        shapes.Box(
            "Right page backing",
            root,
            white,
            new Vector3(-half, (float)CardLayout.Bottom, 0.0022f),
            new Vector3(half, (float)CardLayout.Top, 0.004f));
        // Keeps the game's own tools from working the map through the left page.
        BoxCollider blocker = _book.AddComponent<BoxCollider>();
        blocker.center = new Vector3(-pageWidth, 0, 0.003f);
        blocker.size = new Vector3(pageWidth, (float)(CardLayout.Top - CardLayout.Bottom), 0.002f);
        Transform cursorBlocker = notepad.Find("Cursor Blocker");
        if (cursorBlocker != null)
        {
            _book.layer = cursorBlocker.gameObject.layer;
        }

        // Another behind the whole cover, so that no map piece is picked up through its edge.
        BoxCollider cover = _book.AddComponent<BoxCollider>();
        cover.center = new Vector3(-half, 0, 0.007f);
        cover.size = new Vector3((pageWidth + edge) * 2, top * 2, 0.002f);
        _cards = new CardDrag(notepad, root.TransformVector(_sheet.Root.localPosition));
        _grab = CalculatorItem.CopySound("SFX_grab", root);
        _drop = CalculatorItem.CopySound("SFX_release", root);

        UnityEngine.Object.Destroy(template);
        LightAs(_page, root);
        if (_board != null)
        {
            _board.enabled = false;
        }

        _log.Msg("The clipboard is now a book, with the fire mission on its left page.");
    }

    // A second leaf of the game's page, this far from the first, to write the fire mission on.
    private static void CopyPage(MeshFilter page, Material paper, Transform book, Vector3 offset)
    {
        GameObject leaf = Shapes.Child("Left page", page.transform.parent).gameObject;
        leaf.layer = page.gameObject.layer;
        leaf.transform.localPosition = page.transform.localPosition;
        leaf.transform.localRotation = page.transform.localRotation;
        leaf.transform.localScale = page.transform.localScale;
        leaf.transform.position += offset;
        leaf.AddComponent<MeshFilter>().sharedMesh = page.sharedMesh;
        leaf.AddComponent<MeshRenderer>().sharedMaterial = paper;
        leaf.transform.SetParent(book, true);
    }

    // The game chooses which lights reach which surface. A new mesh is reached by others than the clipboard's page,
    // and comes out another colour.
    private static void LightAs(Renderer page, Transform book)
    {
        foreach (MeshRenderer renderer in book.GetComponentsInChildren<MeshRenderer>(true))
        {
            // The lettering keeps its own, and so does the cover, whose colour is right as it is.
            if (renderer.GetComponent<TMP_Text>() != null || renderer.name == "Cover")
            {
                continue;
            }

            renderer.renderingLayerMask = page.renderingLayerMask;
            renderer.lightProbeUsage = page.lightProbeUsage;
            renderer.reflectionProbeUsage = page.reflectionProbeUsage;
            renderer.probeAnchor = page.probeAnchor;
            renderer.receiveShadows = page.receiveShadows;
        }
    }

    private void HoldForDesk(bool isAtDesk)
    {
        if (_controller == null)
        {
            return;
        }

        if (isAtDesk && _hold == null)
        {
            _hold = _controller.PushOverrideState(true, true, false, HoldSeconds);
        }
        else if (!isAtDesk && _hold != null)
        {
            _controller.CancelOverride(_hold.Value);
            _hold = null;
        }
    }

    private void Restore()
    {
        if (_mount != null && _home != null)
        {
            if (_mount.parent != _home)
            {
                _mount.SetParent(_home, false);
            }

            _mount.localPosition = _position;
            _mount.localRotation = _rotation;
            _mount.localScale = _scale;
        }
    }

    // Puts the right page here, turned this way, with the clipboard's mount this big.
    private void Move(Vector3 place, Quaternion rotation, Vector3 scale)
    {
        Quaternion turn = rotation * Quaternion.Inverse(_notepad!.rotation);
        _mount!.localScale = scale;
        _mount.rotation = turn * _mount.rotation;
        _mount.position += place - _notepad.position;
    }

    private Vector2? ReadCursor(out bool isClick, out bool isPressed)
    {
        isClick = false;
        isPressed = false;
        if (_cursor == null)
        {
            _cursor = UnityEngine.Object.FindFirstObjectByType<DynamicCursorManager>();
        }

        if (_cursor == null)
        {
            return null;
        }

        isPressed = _cursor._clickPressed;
        isClick = isPressed && !_wasPressed;
        _wasPressed = isPressed;
        return TeleprinterLineRangeSelector3D.GetCursorScreenPositionFromManager(_cursor);
    }

    private void HandleMouse(Vector2? cursor, bool isClick, bool isPressed)
    {
        if (cursor == null)
        {
            _isDragging = false;
            _heldAt = null;
            return;
        }

        if (_isDragging)
        {
            Drag(cursor.Value, isPressed);
            return;
        }

        if (_heldAt != null)
        {
            float moved = (cursor.Value - _heldAt.Value).magnitude;
            if (isPressed && moved >= ClickPixels * Screen.height / 1964f)
            {
                Grab(_heldAt.Value);
            }
            else if (!isPressed)
            {
                Click(_heldAt.Value);
                _heldAt = null;
            }

            return;
        }

        // A card takes the click, whatever is under it.
        if (!isClick || _cards!.IsCardAt(cursor.Value))
        {
            return;
        }

        if (CanGrab(cursor.Value))
        {
            _heldAt = cursor.Value;
            return;
        }

        Press(cursor.Value);
    }

    // Anywhere that isn't for writing on: the cover, the fire mission between its boxes and the head of the notes.
    private bool CanGrab(Vector2 screen)
    {
        if (!IsWithin(screen, GrabMargin) || !TryFindOnPage(screen, out Vector2 point))
        {
            return false;
        }

        if (!IsWithin(screen, 0))
        {
            return true;
        }

        bool isOnNotes = point.x > CardLayout.HalfWidth;
        return isOnNotes ? point.y > CardLayout.Top - HeadStrip : SheetAt(screen).Spot != CardSpot.Field;
    }

    // Pressed and let go in one place. On the cover of a book lying on the map, that picks it up.
    private void Click(Vector2 screen)
    {
        if (_spot != null && !IsWithin(screen, 0))
        {
            _entry.Commit(_card);
            _spot = null;
            Play(_drop);
            return;
        }

        Press(screen);
    }

    private void Grab(Vector2 screen)
    {
        _heldAt = null;
        _entry.Commit(_card);
        if (!FindTable())
        {
            return;
        }

        _grip = _spot != null && TryMeetTable(screen, out Vector3 point) ? _spot.Value - point : Vector3.zero;
        _isDragging = true;
        Play(_grab);
    }

    // Over the map it lies where the cursor is, and elsewhere it is in the hand.
    private void Drag(Vector2 screen, bool isPressed)
    {
        Camera camera = Camera.main;
        bool isOverHand = !isPressed && screen.y < Screen.height * HandHeight;
        if (camera == null || isOverHand || !TryMeetTable(screen, out Vector3 point))
        {
            _spot = null;
        }
        else
        {
            _spot = point + _grip;
            // Its top points away from whoever puts it there.
            Transform table = _table!.transform;
            _spotUp = table.InverseTransformDirection(Vector3.ProjectOnPlane(camera.transform.up, table.forward).normalized);
        }

        if (!isPressed)
        {
            _isDragging = false;
            Play(_drop);
        }
    }

    private bool FindTable()
    {
        if (_table == null)
        {
            GameObject found = GameObject.Find(Table);
            _table = found == null ? null : found.GetComponent<BoxCollider>();
            if (_table == null)
            {
                GameProps.Note("the map station's surface");
            }
        }

        return _table != null;
    }

    // Where the cursor meets the map station, in its own space. False off its edges or out of reach.
    private bool TryMeetTable(Vector2 screen, out Vector3 local)
    {
        local = Vector3.zero;
        Camera camera = Camera.main;
        if (camera == null || _table == null)
        {
            return false;
        }

        Transform table = _table.transform;
        Ray ray = new(camera.transform.position, camera.ScreenPointToRay(screen).direction);
        Plane plane = new(table.forward, table.position);
        if (!plane.Raycast(ray, out float distance) || distance > Reach)
        {
            return false;
        }

        local = table.InverseTransformPoint(ray.GetPoint(distance));
        Vector3 away = local - _table.center;
        return Math.Abs(away.x) <= _table.size.x / 2 && Math.Abs(away.y) <= _table.size.y / 2;
    }

    private void Lie()
    {
        if (!FindTable())
        {
            _spot = null;
            return;
        }

        Transform table = _table!.transform;
        Quaternion flat = Quaternion.LookRotation(table.forward, table.TransformDirection(_spotUp));
        float times = TableWidth / (2 * _pageWidth);
        // Just clear of the map, and the spine is the spot, with the right page's middle half a page from it.
        Vector3 place = table.TransformPoint(_spot!.Value) - (table.forward * 0.015f) +
            (flat * Vector3.right * (_pageWidth * times / 2));
        if (_mount!.parent == _home)
        {
            Restore();
            _mount.SetParent(null, true);
            _lyingScale = _mount.localScale;
        }

        Move(place, flat, _lyingScale * times);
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
                Tick();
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

    private void Tick() => RuntimeManager.PlayOneShot(Dial, _sheet!.Root.position);

    private CardHit SheetAt(Vector2 screen)
    {
        return TryFindOnPage(screen, out Vector2 point)
            ? CardLayout.Hit(point.x, point.y)
            : new CardHit(CardSpot.Outside);
    }

    // A line under a map line on the right page shows that it can be clicked.
    private void Underline(Vector2? cursor)
    {
        TMP_Text? text = null;
        TMP_LineInfo line = default;
        string? note = cursor == null ? null : NoteAt(cursor.Value, out text, out line);
        if (text == null || note == null || MapMeasurement.Read(note) == null)
        {
            if (_underline != null)
            {
                _underline.SetActive(false);
            }

            return;
        }

        if (_underline == null)
        {
            Vector3 half = Vector3.one * 0.5f;
            _underline = _shapes!.Box("Underline", text.transform, Red, -half, half);
        }

        // In the text's own units, whatever size the game draws it.
        float thickness = (line.ascender - line.descender) * 0.09f;
        float left = line.lineExtents.min.x;
        float right = line.lineExtents.max.x;
        _underline.transform.SetParent(text.transform, false);
        _underline.transform.localRotation = Quaternion.identity;
        _underline.transform.localPosition = new Vector3((left + right) / 2, line.descender, -thickness);
        _underline.transform.localScale = new Vector3(right - left, thickness, thickness);
        _underline.SetActive(true);
    }

    /// <summary>The line of the notes under this point, empty between lines, or null off them.</summary>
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
            if (!TryFindOnPage(screen, out Vector2 onPage))
            {
                continue;
            }

            Vector2 point = text.transform.InverseTransformPoint(_sheet!.Root.TransformPoint(onPage));
            if (!text.rectTransform.rect.Contains(point))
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
}
