using Il2Cpp;
using UnityEngine;

namespace Ballistics.Mod;

/// <summary>
/// The game's printed cards on the hand book. Its clipboard takes cards on one page, so while one is being carried the
/// surface is widened over the left page too.
/// </summary>
internal sealed class CardDrag
{
    private readonly Transform _notepad;
    private readonly BoxCollider? _surface;
    private readonly Vector3 _center;
    private readonly Vector3 _size;
    private readonly float _leftwards;

    /// <param name="leftPage">From the right page to the left one, in the world.</param>
    public CardDrag(Transform notepad, Vector3 leftPage)
    {
        _notepad = notepad;
        Transform surface = notepad.Find("ClipboardSurface");
        _surface = surface == null ? null : surface.GetComponent<BoxCollider>();
        if (_surface == null)
        {
            GameProps.Note("the clipboard's drag surface");
            return;
        }

        _center = _surface.center;
        _size = _surface.size;
        _leftwards = _surface.transform.InverseTransformVector(leftPage).x;
    }

    /// <summary>Call every frame.</summary>
    /// <param name="isPressed">A card can only be carried while the mouse button is down.</param>
    public void Update(bool isPressed)
    {
        // Only while one is carried: new cards are placed by shares of this box, and would start on the left page.
        if (isPressed && IsCarrying())
        {
            Widen();
        }
        else
        {
            Remove();
        }
    }

    public void Remove()
    {
        if (_surface != null)
        {
            _surface.center = _center;
            _surface.size = _size;
        }
    }

    /// <summary>True where the cursor is on a card that lies on the clipboard.</summary>
    public bool IsCardAt(Vector2 screen)
    {
        Camera camera = Camera.main;
        if (camera == null)
        {
            return false;
        }

        Ray ray = camera.ScreenPointToRay(screen);
        foreach (DraggableItem item in _notepad.GetComponentsInChildren<DraggableItem>(false))
        {
            if (item.Col != null && item.Col.Raycast(ray, out _, 100))
            {
                return true;
            }
        }

        return false;
    }

    private void Widen()
    {
        if (_surface != null)
        {
            _surface.center = _center + new Vector3(_leftwards / 2, 0, 0);
            _surface.size = _size + new Vector3(Mathf.Abs(_leftwards), 0, 0);
        }
    }

    private static bool IsCarrying()
    {
        foreach (DraggableItem item in UnityEngine.Object.FindObjectsByType<DraggableItem>(FindObjectsSortMode.None))
        {
            if (item.IsBeingDragged)
            {
                return true;
            }
        }

        return false;
    }
}
