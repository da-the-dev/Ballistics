using Ballistics.Core;
using Il2Cpp;
using Il2CppTMPro;
using MelonLoader;
using UnityEngine;

namespace Ballistics.Mod;

/// <summary>
/// Holds the game's own clipboard on the book's right page while the calculator is up, so that its notes and printed
/// cards work as they always do. It is put back where it was after.
/// </summary>
internal sealed class ClipboardDock
{
    // Long enough for any stay at the desk. The hold is cancelled on the way out.
    private const float HoldSeconds = 100000;

    private readonly MelonLogger.Instance _log;
    private ClipboardStateController? _controller;
    private Transform? _mount;
    private MeshFilter? _page;
    private Renderer? _board;
    private Vector3 _position;
    private Quaternion _rotation;
    private Vector3 _scale;
    private uint? _hold;
    private bool _hasWarned;

    public ClipboardDock(MelonLogger.Instance log) => _log = log;

    public bool IsDocked => _hold != null;

    /// <summary>Call after the game's animations, every frame the calculator is up.</summary>
    /// <param name="sheet">The worksheet, which the right page lies beside.</param>
    public void Hold(Transform sheet)
    {
        if (_hold == null && !Take())
        {
            return;
        }

        TMP_Text? notes = Notes();
        if (notes == null || _mount == null || _page == null)
        {
            Release();
            return;
        }

        Restore();
        // Turned so that the writing reads as the sheet's does.
        _mount.rotation = sheet.rotation * Quaternion.Inverse(notes.transform.rotation) * _mount.rotation;

        (Vector2 middle, Vector2 size) = Measure(sheet);
        if (size.x <= 0 || size.y <= 0)
        {
            return;
        }

        float wantedWidth = (float)(2 * CardLayout.HalfWidth);
        float wantedHeight = (float)(CardLayout.Top - CardLayout.Bottom);
        _mount.localScale = _scale * Math.Min(wantedWidth / size.x, wantedHeight / size.y);

        (middle, _) = Measure(sheet);
        Vector3 wanted = new((float)CardLayout.RightPageX, 0, 0);
        Vector3 now = new(middle.x, middle.y, sheet.InverseTransformPoint(_page.transform.position).z);
        _mount.position += sheet.TransformPoint(wanted) - sheet.TransformPoint(now);
    }

    public void Release()
    {
        if (_hold == null)
        {
            return;
        }

        if (_controller != null)
        {
            _controller.CancelOverride(_hold.Value);
        }

        Restore();
        if (_board != null)
        {
            _board.enabled = true;
        }

        _hold = null;
    }

    /// <summary>True where the cursor is on the docked page, where a click does nothing of ours.</summary>
    public static bool IsOnRightPage(double x, double y)
    {
        return Math.Abs(x - CardLayout.RightPageX) <= CardLayout.HalfWidth && y <= CardLayout.Top && y >= CardLayout.Bottom;
    }

    private static TMP_Text? Notes()
    {
        NotepadSection section = NotepadSection.ResolveByTag("MainNotes");
        return section == null || section.TargetText == null ? null : section.TargetText;
    }

    private bool Take()
    {
        TMP_Text? notes = Notes();
        if (notes == null)
        {
            return false;
        }

        _controller = notes.GetComponentInParent<ClipboardStateController>();
        // The controller's object is animated, so ours moves the one above it.
        _mount = _controller == null ? null : _controller.transform.parent;
        _page = null;
        _board = null;
        if (_controller != null)
        {
            foreach (MeshFilter mesh in _controller.GetComponentsInChildren<MeshFilter>(true))
            {
                if (mesh.name == "page")
                {
                    _page = mesh;
                }
                else if (mesh.name == "board_1")
                {
                    _board = mesh.GetComponent<Renderer>();
                }
            }
        }

        if (_mount == null || _page == null)
        {
            if (!_hasWarned)
            {
                _hasWarned = true;
                _log.Warning("The game's clipboard was not found, so it stays where it is.");
            }

            return false;
        }

        _position = _mount.localPosition;
        _rotation = _mount.localRotation;
        _scale = _mount.localScale;
        _hold = _controller!.PushOverrideState(true, false, false, HoldSeconds);
        // The book is the board now.
        if (_board != null)
        {
            _board.enabled = false;
        }

        return true;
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

    // The paper's middle and size across the sheet's own x and y.
    private (Vector2 Middle, Vector2 Size) Measure(Transform sheet)
    {
        Bounds bounds = _page!.sharedMesh.bounds;
        Vector2 lowest = new(float.MaxValue, float.MaxValue);
        Vector2 highest = new(float.MinValue, float.MinValue);
        for (int corner = 0; corner < 8; corner++)
        {
            Vector3 sign = new((corner & 1) == 0 ? -1 : 1, (corner & 2) == 0 ? -1 : 1, (corner & 4) == 0 ? -1 : 1);
            Vector3 local = bounds.center + Vector3.Scale(bounds.extents, sign);
            Vector3 onSheet = sheet.InverseTransformPoint(_page.transform.TransformPoint(local));
            lowest = Vector2.Min(lowest, onSheet);
            highest = Vector2.Max(highest, onSheet);
        }

        return ((lowest + highest) / 2, highest - lowest);
    }
}
