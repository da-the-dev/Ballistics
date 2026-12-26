using Il2Cpp;
using Il2CppInterop.Runtime;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using Il2CppTMPro;
using UnityEngine;

namespace Balistics.Mod;

/// <summary>
/// Builds simple shapes and lettering in code, painted with a copy of one of the game's materials so that they are lit
/// like everything else.
/// </summary>
internal sealed class Shapes
{
    /// <summary>TextMeshPro works in tenths of a unit per point, and very small sizes lose precision.</summary>
    public const float TextScale = 100;

    private const int Sides = 36;

    private readonly Material _surface;
    private readonly GameObject _textTemplate;
    private readonly Dictionary<Color, Material> _paints = new();

    /// <param name="surface">A material from the game to copy.</param>
    /// <param name="textTemplate">One of the game's printed labels, for its font.</param>
    public Shapes(Material surface, GameObject textTemplate)
    {
        _surface = surface;
        _textTemplate = textTemplate;
    }

    public static Transform Child(string name, Transform parent)
    {
        GameObject child = new(name);
        child.transform.SetParent(parent, false);
        return child.transform;
    }

    /// <summary>One of the game's fonts, or null if it isn't loaded.</summary>
    public static TMP_FontAsset? FindFont(string name)
    {
        foreach (UnityEngine.Object found in Resources.FindObjectsOfTypeAll(Il2CppType.Of<TMP_FontAsset>()))
        {
            TMP_FontAsset font = found.Cast<TMP_FontAsset>();
            if (font.name == name)
            {
                return font;
            }
        }

        return null;
    }

    public Material Paint(Color color)
    {
        if (_paints.TryGetValue(color, out Material? paint) && paint != null)
        {
            return paint;
        }

        paint = new Material(_surface) { name = "Balistics paint" };
        foreach (string texture in paint.GetTexturePropertyNames())
        {
            paint.SetTexture(texture, null);
        }

        paint.SetColor("_BaseColor", color);
        paint.SetFloat("_Metallic", 0);
        paint.SetFloat("_Smoothness", 0.15f);
        _paints[color] = paint;
        return paint;
    }

    public GameObject Box(string name, Transform parent, Color color, Vector3 low, Vector3 high)
    {
        List<Vector3> points = new();
        List<int> triangles = new();
        Vector3 middle = (low + high) / 2;
        Vector3 half = (high - low) / 2;
        foreach (Vector3 outward in new[] { Vector3.right, Vector3.left, Vector3.up, Vector3.down, Vector3.forward, Vector3.back })
        {
            // Two directions along the face, ordered so that its corners run clockwise seen from outside.
            Vector3 up = outward.y == 0 ? Vector3.up : Vector3.forward;
            Vector3 right = Vector3.Cross(up, -outward);
            int first = points.Count;
            foreach ((float x, float y) in new[] { (-1f, -1f), (-1f, 1f), (1f, 1f), (1f, -1f) })
            {
                points.Add(middle + Vector3.Scale(outward + (right * x) + (up * y), half));
            }

            triangles.AddRange(new[] { first, first + 1, first + 2, first, first + 2, first + 3 });
        }

        return Solid(name, parent, color, points, triangles);
    }

    /// <summary>A flat triangle facing the reader, between two depths, such as a pointer.</summary>
    public GameObject Triangle(string name, Transform parent, Color color, Vector2 a, Vector2 b, Vector2 c, float near, float far)
    {
        List<Vector3> points = new();
        List<int> triangles = new();
        Vector2[] corners = { a, b, c };
        foreach (float depth in new[] { near, far })
        {
            AddFace(points, triangles, corners.Select(corner => new Vector3(corner.x, corner.y, depth)).ToArray());
        }

        for (int index = 0; index < corners.Length; index++)
        {
            Vector2 here = corners[index];
            Vector2 next = corners[(index + 1) % corners.Length];
            AddFace(
                points,
                triangles,
                new[] { new Vector3(here.x, here.y, near), new Vector3(next.x, next.y, near), new Vector3(next.x, next.y, far), new Vector3(here.x, here.y, far) });
        }

        return Solid(name, parent, color, points, triangles);
    }

    /// <summary>A cylinder lying left to right, from x0 to x1, around the given height and depth.</summary>
    public GameObject Cylinder(
        string name, Transform parent, Color color, float x0, float x1, float radius, float height = 0, float depth = 0)
    {
        List<Vector2> circle = new();
        for (int side = 0; side < Sides; side++)
        {
            float angle = Mathf.PI * 2 * side / Sides;
            circle.Add(new Vector2(height + (radius * Mathf.Sin(angle)), depth + (radius * Mathf.Cos(angle))));
        }

        return Prism(name, parent, color, x0, x1, circle);
    }

    /// <summary>
    /// A shape drawn as (height, depth) points around a convex outline, stretched from x0 to x1. Every face is made
    /// from both sides, so the outline can run either way round.
    /// </summary>
    public GameObject Prism(
        string name, Transform parent, Color color, float x0, float x1, IReadOnlyList<Vector2> outline)
    {
        List<Vector3> points = new();
        List<int> triangles = new();
        for (int index = 0; index < outline.Count; index++)
        {
            Vector2 here = outline[index];
            Vector2 next = outline[(index + 1) % outline.Count];
            AddFace(
                points,
                triangles,
                new[] { new Vector3(x0, here.x, here.y), new Vector3(x1, here.x, here.y), new Vector3(x1, next.x, next.y), new Vector3(x0, next.x, next.y) });
        }

        foreach (float x in new[] { x0, x1 })
        {
            AddFace(points, triangles, outline.Select(corner => new Vector3(x, corner.x, corner.y)).ToArray());
        }

        return Solid(name, parent, color, points, triangles);
    }

    // Each side gets corners of its own. Shared ones would average the two sides' normals to nothing.
    private static void AddFace(List<Vector3> points, List<int> triangles, Vector3[] corners)
    {
        foreach (bool isReversed in new[] { false, true })
        {
            int first = points.Count;
            points.AddRange(corners);
            for (int index = 1; index < corners.Length - 1; index++)
            {
                int second = first + index;
                triangles.AddRange(
                    isReversed ? new[] { first, second + 1, second } : new[] { first, second, second + 1 });
            }
        }
    }

    /// <summary>A round bar from one point to another.</summary>
    public GameObject Rod(string name, Transform parent, Color color, Vector3 from, Vector3 to, float radius)
    {
        Vector3 along = to - from;
        GameObject rod = Cylinder(name, parent, color, 0, along.magnitude, radius);
        rod.transform.localPosition = from;
        rod.transform.localRotation = Quaternion.FromToRotation(Vector3.right, along.normalized);
        return rod;
    }

    /// <summary>A hollow cone opening downwards, such as a lamp shade, stretched sideways by a factor.</summary>
    public GameObject Cone(
        string name, Transform parent, Color color, Vector3 top, float topRadius, float bottomRadius, float height, float stretch)
    {
        List<Vector3> points = new();
        List<int> triangles = new();
        for (int side = 0; side < Sides; side++)
        {
            float here = Mathf.PI * 2 * side / Sides;
            float next = Mathf.PI * 2 * (side + 1) / Sides;
            AddFace(
                points,
                triangles,
                new[]
                {
                    Ring(top, topRadius, here, 0, stretch),
                    Ring(top, topRadius, next, 0, stretch),
                    Ring(top, bottomRadius, next, height, stretch),
                    Ring(top, bottomRadius, here, height, stretch),
                });
        }

        return Solid(name, parent, color, points, triangles);
    }

    /// <summary>Makes a shape give off its own light.</summary>
    public static void MakeGlow(GameObject shape, Color color)
    {
        MeshRenderer renderer = shape.GetComponent<MeshRenderer>();
        Material glow = new(renderer.sharedMaterial) { name = "Balistics paint" };
        glow.EnableKeyword("_EMISSION");
        glow.SetColor("_EmissionColor", color * 2);
        renderer.sharedMaterial = glow;
    }

    private static Vector3 Ring(Vector3 top, float radius, float angle, float drop, float stretch)
    {
        return top + new Vector3(radius * Mathf.Cos(angle) * stretch, -drop, radius * Mathf.Sin(angle));
    }

    /// <summary>
    /// A label with no box around it. Its middle goes where it is placed, or its left edge if it is written from the
    /// left.
    /// </summary>
    public TextMeshPro Label(
        string name,
        Transform parent,
        Color color,
        string text,
        float letterSize,
        TMP_FontAsset? font = null,
        bool fromLeft = false)
    {
        TextMeshPro label = Sheet(name, parent, color);
        label.rectTransform.pivot = new Vector2(fromLeft ? 0 : 0.5f, 0.5f);
        label.rectTransform.sizeDelta = new Vector2(letterSize * 40, letterSize * 3) * TextScale;
        label.alignment = fromLeft ? TextAlignmentOptions.Left : TextAlignmentOptions.Center;
        if (font != null)
        {
            label.font = font;
        }

        label.fontSize = letterSize * TextScale * 10;
        label.text = text;
        return label;
    }

    /// <summary>An empty piece of the game's lettering, ready to be laid out.</summary>
    public TextMeshPro Sheet(string name, Transform parent, Color color)
    {
        GameObject label = UnityEngine.Object.Instantiate(_textTemplate, parent, false);
        label.name = name;
        // It would put the manual's own words back.
        StaticLocalisedText localised = label.GetComponent<StaticLocalisedText>();
        if (localised != null)
        {
            UnityEngine.Object.DestroyImmediate(localised);
        }

        label.transform.localScale = Vector3.one / TextScale;
        label.transform.localRotation = Quaternion.identity;
        label.transform.localPosition = Vector3.zero;
        TextMeshPro text = label.GetComponent<TextMeshPro>();
        text.margin = Vector4.zero;
        text.enableAutoSizing = false;
        text.textWrappingMode = TextWrappingModes.NoWrap;
        text.overflowMode = TextOverflowModes.Overflow;
        text.color = color;
        text.text = "";
        label.SetActive(true);
        return text;
    }

    private GameObject Solid(
        string name, Transform parent, Color color, List<Vector3> points, List<int> triangles)
    {
        GameObject solid = Child(name, parent).gameObject;
        Mesh mesh = new() { vertices = points.ToArray(), triangles = (Il2CppStructArray<int>)triangles.ToArray() };
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        solid.AddComponent<MeshFilter>().sharedMesh = mesh;
        solid.AddComponent<MeshRenderer>().sharedMaterial = Paint(color);
        return solid;
    }
}
