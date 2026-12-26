using Balistics.Core;
using Il2Cpp;
using Il2CppInterop.Runtime;
using MelonLoader;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.InputSystem;

namespace Balistics.Mod;

/// <summary>
/// The firing table as a book by the artillery computer. One click picks it up and a second opens it. Pages are
/// dragged over sideways, dragging up or down copies lines to the clipboard, tabs jump to a shell, and a click beside
/// the book puts it back.
/// </summary>
internal sealed class NotebookItem
{
    // The game's own manual by the computer. A copy of it brings the pickup, the sound and the input lock along.
    private const string ManualName = "Operating Manual_Balistic Calculator Variant";
    private const string TextName = "Manual section 1 (TMP)";
    private const string ConsoleLock = "CameraZoneTrigger:";
    private const float SecondsToOpen = 0.55f;
    private const float DegreesPerSecond = 420;
    private const float RestingSize = 1.2f;
    private const float HoldingDistance = 0.335f;
    // To the right of the computer's upper panel, in the turret's space.
    private static readonly Vector3 RestingPlace = new(-3.70f, -0.045f, -16.13f);

    private readonly MelonLogger.Instance _log;
    private readonly Notebook _book = new(ShellCatalog.All.Select(shell => shell.Id));
    private NotebookModel? _model;
    private GameObject? _item;
    private GameObject? _holder;
    private PickUpZoomTarget? _pickUp;
    private Interactable? _interactable;
    private DynamicCursorManager? _cursor;
    private float _nextBuild;
    private bool _hasWarned;
    private bool _wantsOpen;
    private float _open;
    private bool _wasPressed;
    private bool _wasHeld;
    private Turn? _turn;
    private Press? _press;

    public NotebookItem(MelonLogger.Instance log) => _log = log;

    public bool IsHeld => _pickUp != null && _pickUp.IsHeld;

    public bool IsOpen => _open >= 1;

    private float OpenShare => Mathf.SmoothStep(0, 1, _open);

    public int Spread => _book.Spread;

    public bool IsTurning => _turn != null;

    /// <summary>A page on its way over. While dragged, it follows the cursor.</summary>
    private sealed class Turn
    {
        public int From { get; init; }

        public int To { get; init; }

        public bool IsDragged { get; set; }

        public float Angle { get; set; }

        public float Goal { get; set; }

        public bool IsForward => To > From;
    }

    /// <summary>A press on a page that hasn't turned it. It ends in a tap or a selection of lines.</summary>
    private sealed class Press
    {
        public bool IsLeft { get; init; }

        public Vector2 Start { get; init; }

        public bool IsSelecting { get; set; }

        public int FirstLine { get; set; }

        public int LastLine { get; set; }
    }

    /// <summary>Call every frame.</summary>
    /// <param name="isAvailable">True while a mission runs.</param>
    public void Update(bool isAvailable, bool keyPressed)
    {
        // A scene change can destroy the objects, and then they equal null again.
        if (_item == null)
        {
            if (!isAvailable || Time.unscaledTime < _nextBuild)
            {
                return;
            }

            _nextBuild = Time.unscaledTime + 2;
            Build();
            return;
        }

        if (_item.activeSelf != isAvailable && !IsHeld && !_pickUp!.IsMoving)
        {
            _item.SetActive(isAvailable);
            _holder!.SetActive(isAvailable);
        }

        if (!_item.activeSelf)
        {
            return;
        }

        if (keyPressed)
        {
            PressKey();
        }

        HandleMouse();
        HandleArrowKeys();
        AnimateOpening();
        AnimateTurn();
    }

    /// <summary>The settings or the weather changed, so the printed pages may be out of date.</summary>
    public void Refresh()
    {
        if (_item != null && _turn == null)
        {
            ShowSpread();
        }
    }

    public void PressKey()
    {
        if (IsHeld)
        {
            PutBack();
        }
        else if (!_pickUp!.IsMoving && !IsPlayerBusy())
        {
            PickUp();
            _wantsOpen = true;
        }
    }

    public void PickUp()
    {
        ShowSpread();
        _pickUp!.PickUp();
        // The manual's click did this. It also keeps Esc from opening the menu while the book is up.
        Transform shield = _item!.transform.Find("Close Collider");
        if (shield != null)
        {
            shield.gameObject.SetActive(true);
        }
    }

    public void Open() => _wantsOpen = true;

    public void PutBack()
    {
        _wantsOpen = false;
        _pickUp!.Release();
    }

    /// <summary>Turns to a spread as if its tab had been clicked.</summary>
    public void TurnTo(int spread)
    {
        if (_turn != null || spread == _book.Spread || spread < 0 || spread >= _book.SpreadCount)
        {
            return;
        }

        StartTurn(spread, isDragged: false);
    }

    private static bool IsPlayerBusy()
    {
        InteractionLockBroker broker = InteractionLockBroker.FindOrNull();
        if (broker == null)
        {
            return false;
        }

        // Standing at a console holds a lock too, and that is just where the book is wanted. Menus, cutscenes and
        // other held items are what should stop the key.
        string labels = broker.GetActiveLockLabels() ?? "";
        int consoles = labels.Split(ConsoleLock).Length - 1;
        return broker.ActiveRequestCount > consoles;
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
                _log.Warning("The game's calculator manual was not found, so there is no notebook. The tables are still in firing-tables.txt.");
            }

            return;
        }

        if (manual.IsHeld || manual.IsMoving)
        {
            return;
        }

        GameObject item = UnityEngine.Object.Instantiate(manual.gameObject, manual.transform.parent, false);
        // The cursor's tooltip uses this name.
        item.name = "Firing tables";
        item.transform.localPosition = RestingPlace;
        item.transform.localRotation = manual.transform.localRotation;
        item.transform.localScale = Vector3.one * RestingSize;

        GameObject text = UnityEngine.Object.Instantiate(manual.transform.Find(TextName).gameObject);
        text.SetActive(false);
        RemoveManualParts(item.transform);

        // The manual lies in its own x and z, facing y. This is the way its text is turned.
        GameObject page = new("Page space");
        page.transform.SetParent(item.transform, false);
        page.transform.localRotation = Quaternion.LookRotation(Vector3.down, Vector3.back);

        _model = new NotebookModel(page.transform, surface, text, _book.Tabs);
        UnityEngine.Object.Destroy(text);

        _holder = NotebookModel.BuildHolder(manual.transform.parent, surface);
        _holder.transform.localPosition = RestingPlace;
        _holder.transform.localRotation = item.transform.localRotation * page.transform.localRotation;

        _pickUp = item.GetComponent<PickUpZoomTarget>();
        _pickUp.positionOffset = new Vector3(0, 0, HoldingDistance);
        _pickUp.focusScaleMultiplier = Vector3.one;
        _interactable = item.GetComponent<Interactable>();
        BoxCollider collider = item.GetComponent<BoxCollider>();
        collider.center = Vector3.zero;
        collider.size = new Vector3(0.30f, 0.05f, 0.35f);

        // The manual's click toggles it. This book tells a first click from a second one itself.
        item.GetComponent<LookAtTarget>().onClickDown = new UnityEvent();
        Transform shield = item.transform.Find("Close Collider");
        if (shield != null)
        {
            shield.GetComponent<LookAtTarget>().onClickDown = new UnityEvent();
            shield.localScale = new Vector3(0.55f, 0.02f, 0.36f);
            shield.gameObject.SetActive(false);
        }

        item.SetActive(true);
        _item = item;
        _open = 0;
        _wantsOpen = false;
        _wasHeld = false;
        _turn = null;
        _press = null;
        ShowSpread();
        _log.Msg("The notebook is in its holder, to the right of the artillery computer.");
    }

    private static PickUpZoomTarget? FindManual()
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
            if (material.shader == null || material.shader.name != "Universal Render Pipeline/Lit" || material.renderQueue > 2000)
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

    private static void RemoveManualParts(Transform item)
    {
        for (int index = item.childCount - 1; index >= 0; index--)
        {
            GameObject child = item.GetChild(index).gameObject;
            if (child.name is not ("Close Collider" or "SFX_clipboard_zoom"))
            {
                UnityEngine.Object.DestroyImmediate(child);
            }
        }
    }

    private void HandleMouse()
    {
        if (_cursor == null)
        {
            _cursor = UnityEngine.Object.FindFirstObjectByType<DynamicCursorManager>();
            if (_cursor == null)
            {
                return;
            }
        }

        bool isPressed = _cursor._clickPressed;
        bool isClick = isPressed && !_wasPressed;
        _wasPressed = isPressed;

        if (!IsHeld)
        {
            if (isClick && !_pickUp!.IsMoving && _cursor.CurrentHover != null && _cursor.CurrentHover == _interactable)
            {
                PickUp();
            }

            return;
        }

        if (_pickUp!.IsMoving || !TryFindCursor(out Vector2 point))
        {
            return;
        }

        if (_turn != null)
        {
            DragTurn(point, isPressed);
        }
        else if (_press != null)
        {
            FollowPress(_press, point, isPressed);
        }
        else if (isClick && !IsOpen)
        {
            ClickClosedBook(point);
        }
        else if (isClick)
        {
            ClickOpenBook(point);
        }
    }

    private void ClickClosedBook(Vector2 point)
    {
        if (_wantsOpen)
        {
            return;
        }

        if (NotebookLayout.HitsClosedBook(point.x, point.y))
        {
            Open();
        }
        else
        {
            PutBack();
        }
    }

    private void ClickOpenBook(Vector2 point)
    {
        int onLeft = Notebook.TabOfSpread(_book.Spread);
        NotebookHit hit = NotebookLayout.HitOpenBook(point.x, point.y, _book.Tabs.Count, onLeft);
        switch (hit.Spot)
        {
            case NotebookSpot.Tab:
                TurnTo(Notebook.SpreadOfTab(hit.TabIndex));
                break;
            case NotebookSpot.LeftPage:
            case NotebookSpot.RightPage:
                _press = new Press { IsLeft = hit.Spot == NotebookSpot.LeftPage, Start = point };
                break;
            case NotebookSpot.Outside:
                PutBack();
                break;
        }
    }

    private void FollowPress(Press press, Vector2 point, bool isPressed)
    {
        NotebookPage page = press.IsLeft ? _book.LeftPage(_book.Spread) : _book.RightPage(_book.Spread);
        string text = TextOf(page);
        NotebookGesture gesture = NotebookLayout.GestureOf(point.x - press.Start.x, point.y - press.Start.y);
        if (isPressed && !press.IsSelecting && gesture == NotebookGesture.TurnPage)
        {
            _press = null;
            int next = _book.Spread + (press.IsLeft ? -1 : 1);
            if (next >= 0 && next < _book.SpreadCount)
            {
                StartTurn(next, isDragged: true);
            }

            return;
        }

        int start = NotebookLayout.LineAt(text, press.Start.y);
        int end = NotebookLayout.LineAt(text, point.y);
        press.IsSelecting |= gesture == NotebookGesture.SelectLines;
        press.FirstLine = Math.Min(start, press.IsSelecting ? end : start);
        press.LastLine = Math.Max(start, press.IsSelecting ? end : start);
        if (isPressed)
        {
            _model!.ShowSelection(press.IsLeft, text, press.FirstLine, press.LastLine);
            return;
        }

        _press = null;
        _model!.HideSelection();
        CopyToClipboard(NotebookText.Copy(page, text, press.FirstLine, press.LastLine));
    }

#if SELFTEST
    public void ShowSelectionForTest(int firstLine, int lastLine)
    {
        _model!.ShowSelection(true, TextOf(_book.LeftPage(_book.Spread)), firstLine, lastLine);
    }
#endif

    /// <summary>Adds text to the notes on the player's clipboard, where the teleprinters' lines go too.</summary>
    public bool CopyToClipboard(string text)
    {
        if (text.Length == 0)
        {
            return false;
        }

        NotepadSection notes = NotepadSection.ResolveByTag("MainNotes");
        if (notes == null)
        {
            _log.Warning("The clipboard's notes were not found, so nothing was copied.");
            return false;
        }

        notes.Write(text);
        return true;
    }

    private void HandleArrowKeys()
    {
        Keyboard keyboard = Keyboard.current;
        if (keyboard == null || !IsHeld || !IsOpen || _press != null)
        {
            return;
        }

        if (keyboard.rightArrowKey.wasPressedThisFrame)
        {
            TurnTo(_book.Spread + 1);
        }
        else if (keyboard.leftArrowKey.wasPressedThisFrame)
        {
            TurnTo(_book.Spread - 1);
        }
    }

    /// <summary>Where the cursor meets the page, in the measurements of <see cref="NotebookLayout"/>.</summary>
    private bool TryFindCursor(out Vector2 point)
    {
        point = Vector2.zero;
        Camera camera = _cursor!.raycastCamera;
        if (camera == null)
        {
            camera = Camera.main;
        }

        if (camera == null)
        {
            return false;
        }

        // The page lies in the parent of the model, which doesn't shift when the book opens.
        Transform page = _model!.Root.parent;
        Ray ray = camera.ScreenPointToRay(TeleprinterLineRangeSelector3D.GetCursorScreenPositionFromManager(_cursor));
        Plane plane = new(page.forward, page.position);
        if (!plane.Raycast(ray, out float distance))
        {
            return false;
        }

        Vector3 local = page.InverseTransformPoint(ray.GetPoint(distance));
        point = new Vector2(local.x, local.y);
        return true;
    }

    private void StartTurn(int to, bool isDragged)
    {
        int from = _book.Spread;
        bool isForward = to > from;
        _turn = new Turn
        {
            From = from,
            To = to,
            IsDragged = isDragged,
            Angle = isForward ? 0 : 180,
            Goal = isForward ? 180 : 0,
        };

        // The turning page hides what is under it, so the pages it uncovers can be laid out now.
        int lower = Math.Min(from, to);
        int upper = Math.Max(from, to);
        _model!.SetPages(TextOf(_book.LeftPage(lower)), TextOf(_book.RightPage(upper)));
        _model.ShowLeaf(TextOf(_book.RightPage(lower)), TextOf(_book.LeftPage(upper)));
        PoseTurn();
    }

    private void DragTurn(Vector2 point, bool isPressed)
    {
        Turn turn = _turn!;
        if (!turn.IsDragged)
        {
            return;
        }

        if (isPressed)
        {
            turn.Goal = (float)NotebookLayout.DraggedPageAngle(point.x);
            return;
        }

        // Let go past the middle and the page falls over, otherwise it falls back.
        turn.IsDragged = false;
        turn.Goal = turn.Angle > 90 ? 180 : 0;
    }

    private void AnimateTurn()
    {
        if (_turn == null)
        {
            return;
        }

        Turn turn = _turn;
        if (!IsHeld && turn.IsDragged)
        {
            turn.IsDragged = false;
            turn.Goal = turn.IsForward ? 0 : 180;
        }

        turn.Angle = Mathf.MoveTowards(turn.Angle, turn.Goal, DegreesPerSecond * Time.unscaledDeltaTime);
        PoseTurn();
        if (turn.IsDragged || turn.Angle != turn.Goal)
        {
            return;
        }

        bool hasTurned = turn.IsForward == (turn.Goal == 180);
        _book.GoTo(hasTurned ? turn.To : turn.From);
        _turn = null;
        ShowSpread();
    }

    private void PoseTurn()
    {
        Turn turn = _turn!;
        int from = Notebook.TabOfSpread(Math.Min(turn.From, turn.To));
        int to = Notebook.TabOfSpread(Math.Max(turn.From, turn.To));
        _model!.SetLeafAngle(turn.Angle);
        _model.SetTabs(from, Notebook.TabOfSpread(turn.To), from, to, turn.Angle, OpenShare);
    }

    private void ShowSpread()
    {
        int tab = Notebook.TabOfSpread(_book.Spread);
        _model!.HideLeaf();
        _model.SetPages(TextOf(_book.LeftPage(_book.Spread)), TextOf(_book.RightPage(_book.Spread)));
        _model.SetTabs(tab, tab, 0, 0, 0, OpenShare);
    }

    private void AnimateOpening()
    {
        // Esc puts the book down through the game's own code, so watch for that too. On its way up the book isn't
        // held yet, and F7 has already asked for it to open.
        bool isHeld = IsHeld;
        if (_wasHeld && !isHeld)
        {
            _wantsOpen = false;
            _press = null;
            _model!.HideSelection();
        }

        _wasHeld = isHeld;

        float goal = _wantsOpen ? 1 : 0;
        bool isOnItsWayUp = _wantsOpen && _pickUp!.IsMoving;
        if (_open == goal || isOnItsWayUp)
        {
            return;
        }

        _open = Mathf.MoveTowards(_open, goal, Time.unscaledDeltaTime / SecondsToOpen);
        _model!.SetOpening(OpenShare);
        if (_turn == null)
        {
            int tab = Notebook.TabOfSpread(_book.Spread);
            _model.SetTabs(tab, tab, 0, 0, 0, OpenShare);
        }
    }

    private static string TextOf(NotebookPage page)
    {
        if (page.ShellId == null)
        {
            return NotebookText.Notes(page.Number, GameState.Mode, GameState.Conditions);
        }

        if (GameState.Mode == BallisticsMode.Standard)
        {
            return NotebookText.StandardRule;
        }

        IReadOnlyList<FiringTableRow> rows = FiringTablePages.Page(page.ShellId, page.Number);
        return NotebookText.Table(page.ShellId, page.Number, rows, GameState.Mode == BallisticsMode.Full);
    }
}
