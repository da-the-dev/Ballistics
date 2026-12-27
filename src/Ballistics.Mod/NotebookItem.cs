using Ballistics.Core;
using Il2Cpp;
using MelonLoader;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Ballistics.Mod;

/// <summary>
/// The firing table as a book on the gunnery desk. One click picks it up and a second opens it. Pages are
/// dragged over sideways, dragging up or down copies lines to the clipboard, tabs jump to a shell, and a click beside
/// the book puts it back.
/// </summary>
internal sealed class NotebookItem : DeskItem
{
    private const float SecondsToOpen = 0.55f;
    private const float DegreesPerSecond = 420;

    private readonly HandCard _card;
    private readonly Notebook _book = new(ShellCatalog.All.Select(shell => shell.Id));
    private NotebookModel? _model;
    private bool _wantsOpen;
    private bool _hasBeenOpened;
    private float _open;
    private bool _wasHeld;
    private Turn? _turn;
    private Press? _press;
    // True while a line is framed only because the cursor is on it.
    private bool _isHoverFramed;

    /// <param name="card">A row clicked in the book is written on this card.</param>
    public NotebookItem(MelonLogger.Instance log, HandCard card)
        : base(log) => _card = card;

    public bool IsOpen => _open >= 1;

    private float OpenShare => Mathf.SmoothStep(0, 1, _open);

    public int Spread => _book.Spread;

    public bool IsTurning => _turn != null;

    protected override string Name => "Firing tables";

    // To the right of the computer's upper panel.
    protected override Vector3 RestingPlace => new(-3.70f, -0.045f, -16.13f);

    protected override float RestingSize => 1.2f;

    protected override Vector3 HeldPosition => new(0, 0, 0.335f);

    protected override (Vector3 Middle, Vector3 Size)? ClickBox => (Vector3.zero, new Vector3(0.30f, 0.35f, 0.05f));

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
    public void Update(bool isAvailable)
    {
        if (!Prepare(isAvailable))
        {
            return;
        }

        HandleMouse();
        HandleArrowKeys();
        AnimateOpening();
        AnimateTurn();
    }

    /// <summary>The settings or the weather changed, so the printed pages may be out of date.</summary>
    public void Refresh()
    {
        if (IsBuilt && _turn == null)
        {
            ShowSpread();
        }
    }

    // A book that has been read before opens by itself, where it was left. The first time, the player gets the cover.
    public override void PickUp()
    {
        ShowSpread();
        base.PickUp();
        _wantsOpen = _hasBeenOpened;
    }

    public void Open()
    {
        _wantsOpen = true;
        _hasBeenOpened = true;
    }

    public override void PutBack()
    {
        _wantsOpen = false;
        base.PutBack();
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

    protected override GameObject BuildContents(Transform pageSpace, Transform stand, Shapes shapes)
    {
        _model = new NotebookModel(pageSpace, shapes, _book.Tabs);
        GameObject holder = NotebookModel.BuildHolder(stand, shapes);
        return holder;
    }

    protected override void OnBuilt()
    {
        _open = 0;
        _wantsOpen = false;
        _wasHeld = false;
        _turn = null;
        _press = null;
        ShowSpread();
        Log.Msg("The notebook is in its holder, to the right of the artillery computer.");
    }

    /// <summary>
    /// A pencil over a line that can be copied, as over the teleprinters, a hand over what turns or opens, and arrows
    /// while a page or a selection is being dragged.
    /// </summary>
    public Pointer PointerAt(Vector2 point)
    {
        if (_turn != null)
        {
            return _turn.IsDragged ? Pointer.Drag : Pointer.Normal;
        }

        if (_press != null)
        {
            return _press.IsSelecting ? Pointer.DragUpDown : Pointer.Pencil;
        }

        if (!IsOpen)
        {
            return NotebookLayout.HitsClosedBook(point.x, point.y) ? Pointer.Hand : Pointer.Normal;
        }

        if (TryFindLine(point, out _, out _, out _))
        {
            return Pointer.Pencil;
        }

        return HitAt(point).Spot == NotebookSpot.Outside ? Pointer.Normal : Pointer.Hand;
    }

    /// <summary>Frames the line the cursor is on, if a click would copy it.</summary>
    public void Hover(Vector2 point)
    {
        if (IsOpen && _turn == null && _press == null &&
            TryFindLine(point, out bool isLeft, out string text, out int line))
        {
            _model!.ShowSelection(isLeft, text, line, line);
            _isHoverFramed = true;
        }
        else if (_isHoverFramed)
        {
            // A press draws its own frame, so only the one the cursor made is taken away.
            _isHoverFramed = false;
            if (_press == null)
            {
                _model!.HideSelection();
            }
        }
    }

    private NotebookHit HitAt(Vector2 point)
    {
        int onLeft = Notebook.TabOfSpread(_book.Spread);
        return NotebookLayout.HitOpenBook(point.x, point.y, _book.Tabs.Count, onLeft);
    }

    private bool TryFindLine(Vector2 point, out bool isLeft, out string text, out int line)
    {
        NotebookSpot spot = HitAt(point).Spot;
        isLeft = spot == NotebookSpot.LeftPage;
        text = "";
        line = -1;
        if (spot is not (NotebookSpot.LeftPage or NotebookSpot.RightPage))
        {
            return false;
        }

        NotebookPage page = isLeft ? _book.LeftPage(_book.Spread) : _book.RightPage(_book.Spread);
        text = TextOf(page);
        line = NotebookLayout.LineUnder(text, point.y);
        return NotebookText.CanCopy(page, text, line);
    }

    private void HandleMouse()
    {
        if (!IsHeld || IsMoving || Cursor == null || !TryFindOn(_model!.Root.parent, Cursor.Value, out Vector2 point))
        {
            ShowPointer(Pointer.Normal);
            return;
        }

        ShowPointer(PointerAt(point));
        Hover(point);

        // The page lies in the parent of the model, which doesn't shift when the book opens.
        if (_turn != null)
        {
            DragTurn(point, IsPressed);
        }
        else if (_press != null)
        {
            FollowPress(_press, point, IsPressed);
        }
        else if (IsClick && !IsOpen)
        {
            ClickClosedBook(point);
        }
        else if (IsClick)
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
        NotebookHit hit = HitAt(point);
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
            int? next = _book.Neighbour(press.IsLeft ? -1 : 1, HasWindNotes);
            if (next != null)
            {
                StartTurn(next.Value, isDragged: true);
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
        WriteOnCard(page, press.FirstLine);
    }

    /// <summary>A clicked row of a table goes on the card too.</summary>
    public void WriteOnCard(NotebookPage page, int line)
    {
        if (page.ShellId == null || GameState.Mode == BallisticsMode.Standard)
        {
            return;
        }

        IReadOnlyList<FiringTableRow> rows = FiringTablePages.Page(page.ShellId, page.Number);
        _card.TakeRow(page.ShellId, page.Number, rows, NotebookText.RowOfLine(line));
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
            Log.Warning("The clipboard's notes were not found, so nothing was copied.");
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
            TurnTo(_book.Neighbour(1, HasWindNotes) ?? _book.Spread);
        }
        else if (keyboard.leftArrowKey.wasPressedThisFrame)
        {
            TurnTo(_book.Neighbour(-1, HasWindNotes) ?? _book.Spread);
        }
    }

    private static bool HasWindNotes => NotebookText.HasWindNotes(GameState.Mode, GameState.Conditions);

    private void StartTurn(int to, bool isDragged)
    {
        // A press that turned into this showed a frame around a line of the page now leaving.
        _model!.HideSelection();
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
        // The book may have been left open at the wind pages before a calm day.
        if (_book.Spread == 1 && !HasWindNotes)
        {
            _book.GoTo(0);
        }

        int tab = Notebook.TabOfSpread(_book.Spread);
        _model!.HideLeaf();
        _model.SetPages(TextOf(_book.LeftPage(_book.Spread)), TextOf(_book.RightPage(_book.Spread)));
        _model.SetTabs(tab, tab, 0, 0, 0, OpenShare);
    }

    private void AnimateOpening()
    {
        // Esc puts the book down through the game's own code, so watch for that too. On its way up the book isn't
        // held yet, though a book that was read before has already been asked to open.
        bool isHeld = IsHeld;
        if (_wasHeld && !isHeld)
        {
            _wantsOpen = false;
            _press = null;
            _model!.HideSelection();
        }

        _wasHeld = isHeld;

        float goal = _wantsOpen ? 1 : 0;
        bool isOnItsWayUp = _wantsOpen && IsMoving;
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
