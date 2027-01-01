#if SELFTEST
using Ballistics.Core;
using Il2Cpp;
using UnityEngine;

namespace Ballistics.Mod.SelfTest;

/// <summary>Carries a printed card about with the game's own drag, on the book in the hand and on the map.</summary>
internal sealed class CardChecks
{
    private readonly HandBook _book;
    private readonly HandCard _card;
    private readonly Action<string, bool> _check;
    private readonly Action<string> _screenshot;
    private readonly Action<bool> _hold;
    private DraggableItem? _item;
    private Camera? _eye;

    /// <param name="hold">Holds the book up close, or lets it go.</param>
    public CardChecks(HandBook book, HandCard card, Action<string, bool> check, Action<string> screenshot, Action<bool> hold)
    {
        _book = book;
        _card = card;
        _check = check;
        _screenshot = screenshot;
        _hold = hold;
    }

    public void Enqueue(Queue<(float Seconds, Action Step)> steps)
    {
        steps.Enqueue((1, () => _hold(true)));
        steps.Enqueue((3, Print));
        steps.Enqueue((5, () =>
        {
            _eye = Camera.main;
            CheckTheBookStaysPut("in the hand");
        }
        ));
        Carry(steps, "to the left page", () => OnBook(0, 0), () => IsOnBook(0, 0));
        Carry(steps, "to the right page", () => OnBook(0.33f, 0.08f), () => IsOnBook(0.33f, 0.08f));
        steps.Enqueue((0.5f, () => _check("A click on a card is the card's", _book.IsCardAt(_eye!.WorldToScreenPoint(_item!.transform.position)))));
        steps.Enqueue((0.1f, () => _check("A click beside it isn't", !_book.IsCardAt(OnBook(-0.04f, 0.2f)))));

        steps.Enqueue((0.5f, () => _hold(false)));
        steps.Enqueue((0.5f, _book.SetDownForTest));
        steps.Enqueue((0.5f, LookAtTable));
        steps.Enqueue((1.5f, () => CheckTheBookStaysPut("on the map")));
        Carry(steps, "across the lying book", () => OnBook(0, 0), () => IsOnBook(0, 0));
        Carry(steps, "off the book to the map", () => OnBook(0.9f, 0), () => _item!.transform.parent.name == "Draggable Surface");
        Carry(steps, "from the map to the left page", () => OnBook(0, -0.08f), () => IsOnBook(0, -0.08f));
        steps.Enqueue((0.5f, () =>
        {
            _book.PickBackUp();
            UnityEngine.Object.Destroy(_eye!.gameObject);
        }
        ));
    }

    private void Print()
    {
        _card.TakeRow("HE", 3, FiringTablePages.Page("HE", 3), 5);
        _card.WriteElevation(20);
        FireMissionCard? paper = CardPrinter.Print(_card);
        _item = paper == null ? null : paper.GetComponentInParent<DraggableItem>(true);
        _check("A card is printed to carry about", _item != null);
    }

    private Vector2 OnBook(float x, float y) => _eye!.WorldToScreenPoint(_book.WorldPoint(x, y));

    private bool IsOnBook(float x, float y)
    {
        Vector3 at = _book.PagePoint(_item!.transform.position);
        return _item.transform.parent.name == "ClipboardSurface" && Vector2.Distance(at, new Vector2(x, y)) < 0.02f;
    }

    // The game drags against the book as it finds it between frames, so that must be where it was drawn.
    private void CheckTheBookStaysPut(string where)
    {
        _check($"The game finds the book where it is drawn, {where}", _book.DrawnGap() < 0.002f);
    }

    // The menu's own camera never looks at the table, so the drags go through one that does.
    private void LookAtTable()
    {
        Transform surface = GameObject.Find("Tactical Map/Draggable Surface").transform;
        _eye = new GameObject("Card camera").AddComponent<Camera>();
        _eye.CopyFrom(Camera.main);
        _eye.depth = 101;
        _eye.fieldOfView = 60;
        _eye.transform.position = _book.WorldPoint(0.15f, 0) - (surface.forward * 1.2f);
        _eye.transform.rotation = Quaternion.LookRotation(surface.forward, Vector3.forward);
    }

    private void Carry(Queue<(float Seconds, Action Step)> steps, string where, Func<Vector2> to, Func<bool> isThere)
    {
        steps.Enqueue((0.3f, () =>
        {
            _book.TestIsCarrying = true;
            _item!.BeginDragFromManager(_eye, _eye!.WorldToScreenPoint(_item.transform.position));
        }
        ));
        // A frame's wait, for the surface to be widened.
        steps.Enqueue((0.3f, () =>
        {
            Pull(to());
            _screenshot($"card {where}".Replace(' ', '-'));
        }
        ));
        steps.Enqueue((0.1f, () =>
        {
            Pull(to());
            _item!.EndDragFromManager();
            _book.TestIsCarrying = false;
        }
        ));
        steps.Enqueue((1, () => _check($"A card carried {where} stays there", isThere())));
    }

    // The game's own update pulls the card toward the real pointer, so the whole way is gone within one frame.
    private void Pull(Vector2 to)
    {
        // Without the pause the game takes between two handoffs: its own update may have just used it.
        _item!._handoffCooldownRemaining = 0;
        _item.TrySurfaceHandoff(to);
        for (int time = 0; time < 80; time++)
        {
            _item.UpdateDragPosition(to);
        }
    }
}
#endif
