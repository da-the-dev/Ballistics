using Balistics.Core;
using Il2CppTMPro;
using UnityEngine;

namespace Balistics.Mod;

/// <summary>
/// The notebook's shapes, built in code from the model agreed in Blender. In its own space x points right, y up
/// and z away from the reader, with the spine at x = 0.
/// </summary>
internal sealed class NotebookModel
{
    private const float Width = (float)NotebookLayout.PageWidth;
    private const float Height = (float)NotebookLayout.PageHeight;
    private const float CoverMargin = (float)NotebookLayout.CoverMargin;
    private const float TabWidth = (float)NotebookLayout.TabWidth;
    private const float BlockThickness = 0.008f;
    private const float InkGap = 0.0004f;
    private const int LeafStrips = 24;

    private static readonly Color Cloth = new(0.36f, 0.12f, 0.10f);
    private static readonly Color Paper = new(0.80f, 0.75f, 0.64f);
    private static readonly Color PageEdge = new(0.70f, 0.64f, 0.52f);
    private static readonly Color Brass = new(0.55f, 0.42f, 0.20f);
    private static readonly Color Gilt = new(0.85f, 0.70f, 0.40f);
    private static readonly Color TabPaper = new(0.72f, 0.62f, 0.42f);
    private static readonly Color TabCurrent = new(0.95f, 0.50f, 0.36f);
    private static readonly Color Marker = new(1.00f, 0.82f, 0.15f);
    private static readonly Color Ink = new(0.08f, 0.07f, 0.06f);

    private readonly Shapes _shapes;
    private readonly Transform _root;
    private readonly Transform _cover;
    private readonly Transform _spine;
    private readonly Transform _leaf;
    private readonly Mesh _leafMesh;
    private readonly TextMeshPro _leftPage;
    private readonly TextMeshPro _rightPage;
    private readonly TextMeshPro _leafFront;
    private readonly TextMeshPro _leafBack;
    private readonly Transform _selection;
    private readonly List<Transform> _selectionEdges = new();
    private readonly List<Transform> _tabs = new();
    private readonly List<MeshRenderer> _tabFaces = new();
    private readonly Dictionary<TextMeshPro, Vector3[]> _flatInk = new();

    public NotebookModel(Transform parent, Shapes shapes, IReadOnlyList<string> tabNames)
    {
        _shapes = shapes;
        _root = Shapes.Child("Notebook", parent);

        float half = Height / 2;
        float edge = half + CoverMargin;
        Box("Back cover", _root, Cloth, new Vector3(-0.002f, -edge, 0), new Vector3(Width + CoverMargin, edge, 0.004f));
        Box("Pages", _root, PageEdge, new Vector3(0, -half, -BlockThickness), new Vector3(Width, half, 0));
        Box(
            "Right page",
            _root,
            Paper,
            new Vector3(0, -half, -BlockThickness - 0.0002f),
            new Vector3(Width - 0.0004f, half, -BlockThickness));
        _rightPage = Label("Right text", _root, Ink);
        _rightPage.transform.localPosition = new Vector3(0, 0, -BlockThickness - InkGap);

        _spine = Shapes.Child("Spine", _root);
        Box("Spine", _spine, Cloth, new Vector3(-0.003f, -edge, -0.016f), new Vector3(0, edge, 0.004f));

        _cover = Shapes.Child("Front cover", _root);
        Box("Front cover", _cover, Cloth, new Vector3(-Width - CoverMargin, -edge, 0), new Vector3(0, edge, 0.004f));
        Box("Left page", _cover, Paper, new Vector3(-Width, -half, -0.0006f), new Vector3(0, half, 0));
        _leftPage = Label("Left text", _cover, Ink);
        _leftPage.transform.localPosition = new Vector3(-Width, 0, -0.0006f - InkGap);
        CoverText("Title", "FIRING\nTABLES", 0.065f, 0.030f);
        CoverText("Subtitle", "IRON NEST\nARTILLERY", -0.085f, 0.012f);
        AddCorners(edge);

        _leaf = Shapes.Child("Turning page", _root);
        _leafMesh = new Mesh();
        _leaf.gameObject.AddComponent<MeshFilter>().sharedMesh = _leafMesh;
        _leaf.gameObject.AddComponent<MeshRenderer>().sharedMaterial = _shapes.Paint(Paper);
        BuildLeaf();
        _leafFront = Label("Front text", _leaf, Ink);
        _leafFront.transform.localPosition = new Vector3(0, 0, -InkGap);
        _leafBack = Label("Back text", _leaf, Ink);
        _leafBack.transform.localPosition = new Vector3(Width, 0, InkGap);
        _leafBack.transform.localRotation = Quaternion.Euler(0, 180, 0);

        for (int index = 0; index < tabNames.Count; index++)
        {
            AddTab(index, tabNames);
        }

        _selection = Shapes.Child("Selection", _root);
        for (int edgeIndex = 0; edgeIndex < 4; edgeIndex++)
        {
            GameObject line = _shapes.Box(
                "Edge", _selection, Marker, new Vector3(-0.5f, -0.5f, 0), new Vector3(0.5f, 0.5f, 0.0002f));
            _selectionEdges.Add(line.transform);
        }

        SetOpening(0);
        HideLeaf();
        HideSelection();
    }

    public Transform Root => _root;

    /// <param name="open">0 is closed and 1 lies flat open.</param>
    public void SetOpening(float open)
    {
        // The closed book hangs with its middle on the anchor, the open one with its spine there.
        _root.localPosition = new Vector3(Mathf.Lerp(-Width / 2, 0, open), 0, 0);
        _cover.localPosition = new Vector3(0, 0, Mathf.Lerp(-BlockThickness - 0.0045f, 0, open));
        _cover.localRotation = Quaternion.Euler(0, Mathf.Lerp(-180, 0, open), 0);
        _spine.localRotation = Quaternion.Euler(0, Mathf.Lerp(0, 90, open), 0);
    }

    /// <summary>Draws a frame around some lines of a page, like the teleprinters do.</summary>
    public void ShowSelection(bool isLeft, string text, int firstLine, int lastLine)
    {
        const float thickness = 0.0016f;
        float halfLine = (float)NotebookLayout.LinePitch(text) / 2;
        float top = (float)NotebookLayout.LineY(text, firstLine) + halfLine;
        float bottom = (float)NotebookLayout.LineY(text, lastLine) - halfLine;
        float near = (float)NotebookLayout.Margin / 2;
        float width = Width - (near * 2);
        float middle = (isLeft ? -Width : 0) + (Width / 2);

        _selection.gameObject.SetActive(true);
        // Just in front of the ink. The right-hand page lies higher.
        _selection.localPosition = new Vector3(middle, (top + bottom) / 2, isLeft ? -0.0018f : -BlockThickness - 0.0012f);
        PlaceEdge(0, new Vector2(0, (top - bottom) / 2), new Vector2(width, thickness));
        PlaceEdge(1, new Vector2(0, (bottom - top) / 2), new Vector2(width, thickness));
        PlaceEdge(2, new Vector2(-width / 2, 0), new Vector2(thickness, top - bottom));
        PlaceEdge(3, new Vector2(width / 2, 0), new Vector2(thickness, top - bottom));
    }

    public void HideSelection() => _selection.gameObject.SetActive(false);

    private void PlaceEdge(int index, Vector2 place, Vector2 size)
    {
        _selectionEdges[index].localPosition = new Vector3(place.x, place.y, 0);
        _selectionEdges[index].localScale = new Vector3(size.x, size.y, 1);
    }

    public void SetPages(string left, string right)
    {
        Write(_leftPage, left);
        Write(_rightPage, right);
    }

    /// <summary>Prepares the turning page: its front is seen on the right, its back on the left.</summary>
    public void ShowLeaf(string front, string back)
    {
        _leaf.gameObject.SetActive(true);
        Write(_leafFront, front);
        Write(_leafBack, back);
        _flatInk[_leafFront] = _leafFront.mesh.vertices;
        _flatInk[_leafBack] = _leafBack.mesh.vertices;
    }

    public void HideLeaf() => _leaf.gameObject.SetActive(false);

    /// <param name="angle">0 lies on the right and 180 on the left.</param>
    public void SetLeafAngle(float angle)
    {
        _leaf.localPosition = new Vector3(0, 0, LeafDepth(angle));
        _leaf.localRotation = Quaternion.Euler(0, angle, 0);
        float bend = 0.055f * Mathf.Sin(angle * Mathf.Deg2Rad);
        BendLeaf(bend);
        BendInk(_leafFront, bend, isBack: false);
        BendInk(_leafBack, bend, isBack: true);
    }

    /// <summary>Lays the tabs already leafed past on the left, and lets a turning page carry some.</summary>
    /// <param name="open">How far the book is open. Tabs on the left come from under the closed cover with it.</param>
    public void SetTabs(int onLeft, int current, int carriedFrom, int carriedTo, float leafAngle, float open)
    {
        for (int index = 0; index < _tabs.Count; index++)
        {
            bool isCarried = index >= carriedFrom && index < carriedTo;
            float angle = isCarried ? leafAngle : index < onLeft ? 180 * open : 0;
            _tabs[index].localRotation = Quaternion.Euler(0, angle, 0);
            _tabs[index].localPosition = new Vector3(0, 0, LeafDepth(angle) + 0.0008f);
            _tabFaces[index].sharedMaterial = index == current ? _tabCurrentPaint! : _tabPaint!;
        }
    }

    /// <summary>The brass pocket the book lives in. It stays behind when the book is picked up.</summary>
    public static GameObject BuildHolder(Transform parent, Shapes shapes)
    {
        GameObject holder = Shapes.Child("Balistics notebook holder", parent).gameObject;
        const float side = (Width * 0.6f) + 0.022f;
        Transform place = holder.transform;
        shapes.Box("Back", place, Brass, new Vector3(-side, -0.215f, 0.007f), new Vector3(side, -0.06f, 0.013f));
        shapes.Box("Bottom", place, Brass, new Vector3(-side, -0.225f, -0.034f), new Vector3(side, -0.205f, 0.013f));
        shapes.Box("Front", place, Brass, new Vector3(-side, -0.225f, -0.034f), new Vector3(side, -0.15f, -0.030f));
        shapes.Box("Left side", place, Brass, new Vector3(-side - 0.002f, -0.225f, -0.034f), new Vector3(-side, -0.06f, 0.013f));
        shapes.Box("Right side", place, Brass, new Vector3(side, -0.225f, -0.034f), new Vector3(side + 0.002f, -0.06f, 0.013f));
        shapes.Box("Upper arm", place, Brass, new Vector3(-side - 0.1f, -0.098f, 0.008f), new Vector3(-side, -0.082f, 0.014f));
        shapes.Box("Lower arm", place, Brass, new Vector3(-side - 0.1f, -0.198f, 0.008f), new Vector3(-side, -0.182f, 0.014f));
        return holder;
    }

    private Material? _tabPaint;
    private Material? _tabCurrentPaint;

    // The right-hand stack is as thick as the page block, and the left-hand one lies on the cover.
    private static float LeafDepth(float angle)
    {
        return Mathf.Lerp(-BlockThickness - 0.002f, -0.002f, angle / 180);
    }

    private void AddTab(int index, IReadOnlyList<string> tabNames)
    {
        _tabPaint ??= _shapes.Paint(TabPaper);
        _tabCurrentPaint ??= _shapes.Paint(TabCurrent);
        float middle = (float)NotebookLayout.TabY(index, tabNames.Count);
        float half = ((float)NotebookLayout.TabHeight(tabNames.Count) / 2) - 0.0009f;
        Transform tab = Shapes.Child($"Tab {tabNames[index]}", _root);
        GameObject face = _shapes.Box(
            "Tab",
            tab,
            TabPaper,
            new Vector3(Width - 0.002f, middle - half, -0.0002f),
            new Vector3(Width + TabWidth, middle + half, 0.0002f));
        _tabFaces.Add(face.GetComponent<MeshRenderer>());
        _tabs.Add(tab);

        foreach (bool isBack in new[] { false, true })
        {
            TextMeshPro label = Label(isBack ? "Back" : "Front", tab, Ink);
            label.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            label.rectTransform.sizeDelta = new Vector2(TabWidth, half * 2) * Shapes.TextScale;
            label.alignment = TextAlignmentOptions.Center;
            label.fontSize = 0.0062f * Shapes.TextScale * 10;
            label.text = tabNames[index];
            label.transform.localPosition = new Vector3(Width + (TabWidth / 2), middle, isBack ? 0.0006f : -0.0006f);
            label.transform.localRotation = Quaternion.Euler(0, isBack ? 180 : 0, 0);
        }
    }

    private void AddCorners(float edge)
    {
        const float size = 0.024f;
        foreach (float x in new[] { -Width - CoverMargin, -size })
        {
            foreach (float y in new[] { -edge, edge - size })
            {
                Box("Corner", _cover, Brass, new Vector3(x - 0.0005f, y - 0.0005f, -0.0001f), new Vector3(x + size, y + size, 0.0052f));
            }
        }
    }

    private void CoverText(string name, string text, float y, float letterSize)
    {
        TextMeshPro label = Label(name, _cover, Gilt);
        label.rectTransform.pivot = new Vector2(0.5f, 0.5f);
        label.alignment = TextAlignmentOptions.Center;
        label.fontSize = letterSize * Shapes.TextScale * 10;
        label.text = text;
        label.transform.localPosition = new Vector3(-Width / 2, y, 0.004f + InkGap);
        label.transform.localRotation = Quaternion.Euler(0, 180, 0);
    }

    private TextMeshPro Label(string name, Transform parent, Color color)
    {
        TextMeshPro text = _shapes.Sheet(name, parent, color);
        text.rectTransform.pivot = new Vector2(0, 0.5f);
        text.rectTransform.sizeDelta = new Vector2(Width, Height) * Shapes.TextScale;
        text.alignment = TextAlignmentOptions.TopLeft;
        return text;
    }

    private static void Write(TextMeshPro label, string text)
    {
        float letter = (float)NotebookLayout.LetterSize(text);
        float pitch = (float)NotebookLayout.LinePitch(text);
        float margin = (float)NotebookLayout.Margin * Shapes.TextScale;
        label.margin = new Vector4(margin, margin, 0, 0);
        label.fontSize = letter * Shapes.TextScale * 10;
        // Line spacing is counted in hundredths of a letter, on top of the font's own.
        float fontPitch = label.font.faceInfo.lineHeight / label.font.faceInfo.pointSize;
        label.lineSpacing = ((pitch / letter) - fontPitch) * 100;
        label.text = text;
        label.ForceMeshUpdate();
    }

    private void BendInk(TextMeshPro label, float bend, bool isBack)
    {
        if (!_flatInk.TryGetValue(label, out Vector3[]? flat))
        {
            return;
        }

        Vector3[] bent = new Vector3[flat.Length];
        for (int index = 0; index < flat.Length; index++)
        {
            Vector3 point = flat[index];
            // The back is written from the outer edge inwards, and faces the other way.
            float across = isBack ? Width - (point.x / Shapes.TextScale) : point.x / Shapes.TextScale;
            float depth = Curve(across, bend) * Shapes.TextScale;
            bent[index] = new Vector3(point.x, point.y, point.z + (isBack ? depth : -depth));
        }

        label.mesh.vertices = bent;
        label.mesh.RecalculateBounds();
    }

    private static float Curve(float across, float bend)
    {
        return bend * Mathf.Sin(Mathf.PI * Mathf.Clamp01(across / Width));
    }

    private void BuildLeaf()
    {
        BendLeaf(0);
        int perSide = (LeafStrips + 1) * 2;
        List<int> triangles = new();
        for (int strip = 0; strip < LeafStrips; strip++)
        {
            int first = strip * 2;
            triangles.AddRange(new[] { first, first + 1, first + 3, first, first + 3, first + 2 });
            int behind = first + perSide;
            triangles.AddRange(new[] { behind, behind + 3, behind + 1, behind, behind + 2, behind + 3 });
        }

        _leafMesh.triangles = triangles.ToArray();
        _leafMesh.RecalculateNormals();
    }

    private void BendLeaf(float bend)
    {
        int perSide = (LeafStrips + 1) * 2;
        Vector3[] points = new Vector3[perSide * 2];
        for (int column = 0; column <= LeafStrips; column++)
        {
            float x = Width * column / LeafStrips;
            float z = -Curve(x, bend);
            points[column * 2] = new Vector3(x, -Height / 2, z);
            points[(column * 2) + 1] = new Vector3(x, Height / 2, z);
            points[(column * 2) + perSide] = points[column * 2];
            points[(column * 2) + perSide + 1] = points[(column * 2) + 1];
        }

        _leafMesh.vertices = points;
        _leafMesh.RecalculateNormals();
        _leafMesh.RecalculateBounds();
    }

    private void Box(string name, Transform parent, Color color, Vector3 low, Vector3 high)
    {
        _shapes.Box(name, parent, color, low, high);
    }
}
