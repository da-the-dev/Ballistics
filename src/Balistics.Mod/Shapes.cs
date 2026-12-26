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

    // The game's material for each surface of our models, and the flat colour that stands in if it is gone.
    private static readonly Dictionary<string, (string Material, Color Plain)> GameSurfaces = new()
    {
        ["enamel"] = ("Artistic black", new Color(0.16f, 0.17f, 0.17f)),
        ["paint"] = ("Artistic GrayLight", new Color(0.34f, 0.39f, 0.36f)),
        ["brass"] = ("Artistic bronze", new Color(0.62f, 0.50f, 0.28f)),
        ["steel"] = ("Artistic METALIC", new Color(0.56f, 0.56f, 0.53f)),
        ["red"] = ("Artistic Interaction Red", new Color(0.68f, 0.24f, 0.18f)),
        ["wood"] = ("Wood Tileing Tabletop", new Color(0.43f, 0.29f, 0.19f)),
        // The game's tarps wear this.
        ["canvas"] = ("Artistic Paper", new Color(0.45f, 0.42f, 0.32f)),
    };

    // Surfaces of our own: colour, how metal and how smooth.
    private static readonly Dictionary<string, (Color Colour, float Metal, float Smooth)> OwnSurfaces = new()
    {
        ["ink"] = (new Color(0.08f, 0.07f, 0.06f), 0, 0.15f),
        ["ivory"] = (new Color(0.80f, 0.76f, 0.66f), 0, 0.3f),
        ["ivory_dim"] = (new Color(0.55f, 0.52f, 0.46f), 0, 0.3f),
        ["pointer"] = (new Color(1.00f, 0.80f, 0.34f), 0.6f, 0.65f),
        ["pointer_red"] = (new Color(0.95f, 0.34f, 0.22f), 0.3f, 0.6f),
        ["rope"] = (new Color(0.63f, 0.53f, 0.38f), 0, 0.05f),
    };

    // Held close to the eye, the computer's glossy enamel glares over our lettering, so ours is a little duller.
    private const float EnamelSmoothness = 0.5f;

    // The books' leather is one picture with stitching and a stretched strip in it. This is a clean part of it.
    private static readonly Vector2 CleanLeatherSize = new(0.38f, 0.46f);
    private static readonly Vector2 CleanLeatherAt = new(0.02f, 0.02f);

    private readonly Material _surface;
    private readonly GameObject _textTemplate;
    private readonly Dictionary<(Color, float, float), Material> _paints = new();
    private Material? _enamel;
    private Material? _canvas;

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

    /// <summary>A flat colour.</summary>
    public Material Paint(Color color, float metal = 0, float smooth = 0.15f)
    {
        if (_paints.TryGetValue((color, metal, smooth), out Material? paint) && paint != null)
        {
            return paint;
        }

        paint = new Material(_surface) { name = "Balistics paint" };
        foreach (string texture in paint.GetTexturePropertyNames())
        {
            paint.SetTexture(texture, null);
        }

        paint.SetColor("_BaseColor", color);
        paint.SetFloat("_Metallic", metal);
        paint.SetFloat("_Smoothness", smooth);
        _paints[(color, metal, smooth)] = paint;
        return paint;
    }

    /// <summary>The material for a surface of our models, by the name the model gives it.</summary>
    public Material Surface(string name)
    {
        if (GameSurfaces.TryGetValue(name, out (string Material, Color Plain) borrowed))
        {
            Material? material = GameProps.FindMaterial(borrowed.Material);
            if (material == null)
            {
                return Paint(borrowed.Plain);
            }

            return name switch
            {
                "enamel" => Duller(material),
                "canvas" => Khaki(material, borrowed.Plain),
                _ => material,
            };
        }

        (Color colour, float metal, float smooth) = OwnSurfaces[name];
        return Paint(colour, metal, smooth);
    }

    /// <summary>The leather of the game's books, once over each face of a box.</summary>
    public Material Leather(Color plain)
    {
        return Textured("Book Leather", new Color(1.55f, 1.25f, 1.2f), CleanLeatherSize, CleanLeatherAt, plain);
    }

    /// <summary>The game's old paper with its darker edges, once over each face of a box.</summary>
    /// <param name="shade">Darkens it, for the edges of a stack of pages.</param>
    public Material Paper(Color plain, float shade = 1)
    {
        // Chosen so that a sheet is on average the colour our flat paper was, which the small print was set for.
        Color tint = new(0.903f * shade, 0.876f * shade, 0.806f * shade);
        return Textured("Raw Paper", tint, Vector2.one, Vector2.zero, plain);
    }

    private Material Khaki(Material source, Color tint)
    {
        if (_canvas == null)
        {
            _canvas = new Material(source) { name = "Balistics paint" };
            _canvas.SetColor("_BaseColor", tint);
        }

        return _canvas;
    }

    private Material Duller(Material source)
    {
        if (_enamel == null)
        {
            _enamel = new Material(source) { name = "Balistics paint" };
            _enamel.SetFloat("_Smoothness", EnamelSmoothness);
        }

        return _enamel;
    }

    private Material Textured(string name, Color tint, Vector2 scale, Vector2 offset, Color plain)
    {
        Material? source = GameProps.FindMaterial(name);
        if (source == null)
        {
            return Paint(plain);
        }

        Material material = new(source) { name = "Balistics paint" };
        material.SetColor("_BaseColor", tint);
        material.SetTextureScale("_BaseMap", scale);
        material.SetTextureOffset("_BaseMap", offset);
        return material;
    }

    public GameObject Box(string name, Transform parent, Color color, Vector3 low, Vector3 high)
    {
        return Box(name, parent, Paint(color), low, high);
    }

    // It needs no instance, but it sits beside the Box above, and the two should be called the same way.
#pragma warning disable CA1822
    public GameObject Box(string name, Transform parent, Material material, Vector3 low, Vector3 high)
#pragma warning restore CA1822
    {
        List<Vector2> uvs = new();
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
                Vector3 point = middle + Vector3.Scale(outward + (right * x) + (up * y), half);
                points.Add(point);
                // A picture lies once over each face, the right way up seen from outside.
                uvs.Add(new Vector2((x + 1) / 2, (y + 1) / 2));
            }

            triangles.AddRange(new[] { first, first + 1, first + 2, first, first + 2, first + 3 });
        }

        GameObject box = Solid(name, parent, material, points, triangles);
        Mesh mesh = box.GetComponent<MeshFilter>().sharedMesh;
        mesh.uv = uvs.ToArray();
        // For the grain of the leather.
        mesh.RecalculateTangents();
        return box;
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

        return Solid(name, parent, Paint(color), points, triangles);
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

        return Solid(name, parent, Paint(color), points, triangles);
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

        return Solid(name, parent, Paint(color), points, triangles);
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

    private static GameObject Solid(
        string name, Transform parent, Material material, List<Vector3> points, List<int> triangles)
    {
        GameObject solid = Child(name, parent).gameObject;
        Mesh mesh = new() { vertices = points.ToArray(), triangles = (Il2CppStructArray<int>)triangles.ToArray() };
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        solid.AddComponent<MeshFilter>().sharedMesh = mesh;
        solid.AddComponent<MeshRenderer>().sharedMaterial = material;
        return solid;
    }
}
