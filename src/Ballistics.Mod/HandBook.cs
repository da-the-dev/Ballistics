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
/// and otherwise it lies on the map.
/// </summary>
internal sealed class HandBook
{
    // Long enough for any stay at the desk. The hold is cancelled on the way out.
    private const float HoldSeconds = 100000;
    // How much of the screen's height a page takes.
    private const float CloseHeight = 0.9f;
    private const float DeskHeight = 0.66f;
    // The width of the open book where it lies on the map, in metres.
    private const float OnMapWidth = 0.5f;
    private const float Cover = 24;
    private const float BlendsPerSecond = 7;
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
    private float _blend;
    private DynamicCursorManager? _cursor;
    private bool _wasPressed;
    // Where the book lies on the map, in the map's own space, and which way its top points. Null until first seen.
    private Vector3? _spot;
    private Vector3 _spotUp;
    private RectTransform? _map;
    private Vector3? _draggedFrom;
    private float _nextBuild;

    public HandBook(MelonLogger.Instance log, HandCard card)
    {
        _log = log;
        _card = card;
    }

    /// <summary>What is being typed on the fire mission.</summary>
    public SheetEntry Entry => _entry;

    public bool IsBuilt => _book != null;

    /// <summary>Call every frame.</summary>
    /// <param name="isAvailable">True while a mission runs.</param>
    public void Update(bool isAvailable)
    {
        if (!isAvailable)
        {
            Remove();
            return;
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
        HandleMouse(cursor, isClick, isPressed);
        HandleTyping();
        SheetField hovered = cursor == null ? SheetField.None : SheetAt(cursor.Value).Field;
        _sheet!.Show(_card, GameState.Conditions, _entry, hovered);
        Underline(cursor);
    }

    /// <summary>Puts the book where it belongs. Call after the game's animations.</summary>
    /// <param name="isAtDesk">True while the calculator is up.</param>
    public void Place(bool isAtDesk)
    {
        if (_book == null || _controller == null || _mount == null)
        {
            return;
        }

        HoldForDesk(isAtDesk);
        Restore();
        var state = _controller.GetEffectiveState();
        Camera camera = Camera.main;
        if (state.hidden || camera == null)
        {
            _blend = 0;
            return;
        }

        if (isAtDesk || state.focused)
        {
            // Where the right page's middle goes. Close up the spine is mid-screen; at the desk it leaves the right
            // half to the machine.
            float height = isAtDesk ? DeskHeight : CloseHeight;
            float halfPage = height * _pageWidth / _pageHeight / camera.aspect / 2;
            Vector2 middle = isAtDesk ? new Vector2(0.31f + halfPage, 0.5f) : new Vector2(0.5f + halfPage, 0.5f);
            float away = camera.transform.InverseTransformPoint(_notepad!.position).z;
            float tall = 2 * away * Mathf.Tan(camera.fieldOfView * Mathf.Deg2Rad / 2) * height;
            Move(camera.ViewportToWorldPoint(new Vector3(middle.x, middle.y, away)), camera.transform.rotation, tall / _pageHeight);
        }
        else if (!state.raised)
        {
            LieOnMap(camera);
        }
        else
        {
            _blend = 0;
        }
    }

    /// <summary>True where the cursor is on either page, so that nothing behind the book takes the click.</summary>
    public bool IsUnder(Vector2 screen)
    {
        if (_book == null || !TryFind(_sheet!.Root, screen, out Vector2 point))
        {
            return false;
        }

        double right = CardLayout.HalfWidth * 3;
        return point.x >= -CardLayout.HalfWidth && point.x <= right && Math.Abs(point.y) <= CardLayout.Top;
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
        return Camera.main.WorldToScreenPoint(_sheet!.Root.TransformPoint(new Vector3((float)x, (float)y, 0)));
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
        _entry.Cancel();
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
    }

#if SELFTEST
    /// <summary>Lays the book in the middle of the map, for a picture. The menu's camera never looks there.</summary>
    public void LayOnMapForTest()
    {
        _map = GameObject.Find("Tactical Map/Canvas/MapRoot").GetComponent<RectTransform>();
        _spot = (Vector3)_map.rect.center;
        _spotUp = Vector3.up;
    }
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
        _notepad = notepad;
        _board = board;
        _shapes = shapes;
        _position = _mount.localPosition;
        _rotation = _mount.localRotation;
        _scale = _mount.localScale;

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

        _sheet = new CardModel(root, shapes);
        float pageWidth = (float)(CardLayout.HalfWidth * 2);
        _sheet.Root.localPosition = new Vector3(-pageWidth, 0, 0);
        float edge = Cover * (float)CardLayout.Pixel;
        float top = (float)CardLayout.Top + edge;
        float half = (float)CardLayout.HalfWidth;
        shapes.Box("Cover", root, Leather, new Vector3(-half - pageWidth - edge, -top, 0.004f), new Vector3(half + edge, top, 0.006f));
        shapes.Box(
            "Right page backing",
            root,
            shapes.Paper(new Color(0.80f, 0.75f, 0.63f)),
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

        UnityEngine.Object.Destroy(template);
        if (_board != null)
        {
            _board.enabled = false;
        }

        _log.Msg("The clipboard is now a book, with the fire mission on its left page.");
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
        if (_mount != null)
        {
            _mount.localPosition = _position;
            _mount.localRotation = _rotation;
            _mount.localScale = _scale;
        }
    }

    // Brings the right page to this place, turned this way and this many times its size, over a few frames.
    private void Move(Vector3 place, Quaternion rotation, float times)
    {
        _blend = Mathf.MoveTowards(_blend, 1, BlendsPerSecond * Time.unscaledDeltaTime);
        float size = Mathf.Lerp(1, times, _blend);
        Quaternion turn = Quaternion.Slerp(Quaternion.identity, rotation * Quaternion.Inverse(_notepad!.rotation), _blend);
        Vector3 wanted = Vector3.Lerp(_notepad.position, place, _blend);
        _mount!.localScale = _scale * size;
        _mount.rotation = turn * _mount.rotation;
        _mount.position += wanted - _notepad.position;
    }

    private void LieOnMap(Camera camera)
    {
        if (_map == null)
        {
            GameObject found = GameObject.Find("Tactical Map/Canvas/MapRoot");
            _map = found == null ? null : found.GetComponent<RectTransform>();
            if (_map == null)
            {
                return;
            }
        }

        // The first time the player looks at the map, the book is put at the lower left of what they see.
        if (_spot == null)
        {
            Ray ray = camera.ViewportPointToRay(new Vector3(0.24f, 0.26f, 0));
            if (!TryMeetMap(ray, out Vector3 local) || !_map.rect.Contains(local))
            {
                _blend = 0;
                return;
            }

            _spot = local;
            _spotUp = _map.InverseTransformDirection(Vector3.ProjectOnPlane(camera.transform.up, _map.forward).normalized);
        }

        Quaternion flat = Quaternion.LookRotation(_map.forward, _map.TransformDirection(_spotUp));
        // Just clear of the map, on the reader's side of it.
        Vector3 place = _map.TransformPoint(_spot.Value) - (_map.forward * 0.015f);
        // The spot is the spine, and the right page's middle is half a page from it.
        float times = OnMapWidth / (2 * _pageWidth);
        place += flat * Vector3.right * (_pageWidth * times / 2);
        _blend = 1;
        Move(place, flat, times);
    }

    private bool TryMeetMap(Ray ray, out Vector3 local)
    {
        local = Vector3.zero;
        Plane plane = new(_map!.forward, _map.position);
        if (!plane.Raycast(ray, out float distance))
        {
            return false;
        }

        local = _map.InverseTransformPoint(ray.GetPoint(distance));
        return true;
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
            _draggedFrom = null;
            return;
        }

        Camera camera = Camera.main;
        if (_draggedFrom != null)
        {
            if (isPressed && camera != null && TryMeetMap(camera.ScreenPointToRay(cursor.Value), out Vector3 now))
            {
                _spot += now - _draggedFrom.Value;
                _draggedFrom = now;
            }
            else
            {
                _draggedFrom = null;
            }

            return;
        }

        if (!isClick)
        {
            return;
        }

        // Its cover's edge is the handle to move it about the map.
        if (IsOnCoverEdge(cursor.Value) && _spot != null && camera != null &&
            TryMeetMap(camera.ScreenPointToRay(cursor.Value), out Vector3 from))
        {
            _draggedFrom = from;
            return;
        }

        Press(cursor.Value);
    }

    private bool IsOnCoverEdge(Vector2 screen)
    {
        if (IsUnder(screen) || !TryFind(_sheet!.Root, screen, out Vector2 point))
        {
            return false;
        }

        // A wide margin to catch, round the cover.
        double margin = Cover * 2 * CardLayout.Pixel;
        return point.x >= -CardLayout.HalfWidth - margin && point.x <= (CardLayout.HalfWidth * 3) + margin &&
            Math.Abs(point.y) <= CardLayout.Top + margin;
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
        return TryFind(_sheet!.Root, screen, out Vector2 point)
            ? CardLayout.Hit(point.x, point.y)
            : new CardHit(CardSpot.Outside);
    }

    // Where the cursor meets the flat surface at this transform, in its own space.
    private static bool TryFind(Transform surface, Vector2 screen, out Vector2 point)
    {
        point = Vector2.zero;
        Camera camera = Camera.main;
        if (camera == null)
        {
            return false;
        }

        // From the eye itself: the game's ray starts at the near plane, and the held book is closer than that.
        Ray ray = new(camera.transform.position, camera.ScreenPointToRay(screen).direction);
        Plane plane = new(surface.forward, surface.position);
        if (!plane.Raycast(ray, out float distance))
        {
            return false;
        }

        Vector3 local = surface.InverseTransformPoint(ray.GetPoint(distance));
        point = new Vector2(local.x, local.y);
        return true;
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
    private static string? NoteAt(Vector2 screen, out TMP_Text? onText, out TMP_LineInfo onLine)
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
            if (!TryFind(text.transform, screen, out Vector2 point) || !text.rectTransform.rect.Contains(point))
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
