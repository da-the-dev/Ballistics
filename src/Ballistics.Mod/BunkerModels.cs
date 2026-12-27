using Ballistics.Core;
using UnityEngine;

namespace Ballistics.Mod;

/// <summary>The shapes made in Blender by tools/models/build.py, which the mod carries inside it.</summary>
internal static class BunkerModels
{
    private const string Resource = "Ballistics.Mod.Models.bunker.bin";

    private static readonly Dictionary<MeshPart, Mesh> Meshes = new();
    private static MeshFile? _file;

    private static MeshFile File => _file ??= Load();

    /// <summary>Adds one part of a model under a transform, each of its surfaces painted.</summary>
    /// <param name="isDim">True to make its ivory darker.</param>
    public static void Add(string model, string part, Transform parent, Shapes shapes, bool isDim = false)
    {
        foreach (MeshPart mesh in File.Parts)
        {
            if (mesh.Model != model || mesh.Part != part)
            {
                continue;
            }

            GameObject piece = Shapes.Child($"{part} {mesh.Surface}", parent).gameObject;
            piece.AddComponent<MeshFilter>().sharedMesh = MeshOf(mesh);
            string surface = isDim && mesh.Surface == "ivory" ? "ivory_dim" : mesh.Surface;
            piece.AddComponent<MeshRenderer>().sharedMaterial = shapes.Surface(surface);
        }
    }

    public static IEnumerable<PropMarker> Markers(string model)
    {
        return File.Markers.Where(marker => marker.Model == model);
    }

    public static Vector3 ToUnity(System.Numerics.Vector3 vector) => new(vector.X, vector.Y, vector.Z);

    private static MeshFile Load()
    {
        using Stream stream = typeof(BunkerModels).Assembly.GetManifestResourceStream(Resource)
            ?? throw new InvalidOperationException("The mod is missing its models.");
        return MeshFile.Read(stream);
    }

    private static Mesh MeshOf(MeshPart part)
    {
        // A scene change can unload a mesh, and then it equals null.
        if (Meshes.TryGetValue(part, out Mesh? known) && known != null)
        {
            return known;
        }

        Mesh mesh = new()
        {
            name = $"Ballistics {part.Part} {part.Surface}",
            vertices = part.Positions.Select(ToUnity).ToArray(),
            normals = part.Normals.Select(ToUnity).ToArray(),
            uv = part.Uvs.Select(uv => new Vector2(uv.X, uv.Y)).ToArray(),
        };
        mesh.triangles = part.Triangles;
        // For the bumps of the wood.
        mesh.RecalculateTangents();
        mesh.RecalculateBounds();
        Meshes[part] = mesh;
        return mesh;
    }
}
