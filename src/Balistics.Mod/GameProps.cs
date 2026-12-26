using Il2CppInterop.Runtime;
using MelonLoader;
using UnityEngine;

namespace Balistics.Mod;

/// <summary>
/// The game's own materials and objects that the mod borrows. It only reads them and makes copies. Anything that a
/// game update takes away is noted in the log, and its place gets something plain or nothing.
/// </summary>
internal static class GameProps
{
    // Where the computer's lamp is, to tell it from the other table lamps.
    private static readonly Vector3 ComputerLampAt = new(-3.874f, 0.6f, -17.134f);

    // The game has a label for each grade of coffee. This is the everyday one.
    private const string CanLabel = "Coffee Can Lable_lvl1";

    // Parts of the lamp that the copy leaves out. The pull cord would hang across the desk's name plate.
    private static readonly string[] LampLeftOut = { "Switch", "Light Bulb Off" };

    // Each prop: its mesh, an object it sits under, and the way the mesh points and a side of it, in the mesh's space.
    private static readonly Dictionary<string, (string Mesh, string Under, Vector3 Main, Vector3 Side)> Pieces = new()
    {
        ["pencil_red"] = ("Marker Pencil", "Marker Pencil Button Red", Vector3.left, Vector3.up),
        ["pencil_yellow"] = ("Marker Pencil", "Marker Pencil Button Yellow", Vector3.left, Vector3.up),
        ["pencil_white"] = ("Marker Pencil", "Marker Pencil Button White", Vector3.left, Vector3.up),
        ["compass"] = ("compass", "Marker Compas Button", Vector3.forward, Vector3.up),
        ["can"] = ("Coffee Can", "Coffee Can Item", Vector3.forward, Vector3.right),
        ["nut"] = ("Nut", "MapPeice Nut", Vector3.up, Vector3.right),
    };

    private static readonly Dictionary<string, Material> Materials = new();

    /// <summary>What was looked for and not found.</summary>
    public static HashSet<string> Missing { get; } = new();

    public static Material? FindMaterial(string name)
    {
        if (Materials.TryGetValue(name, out Material? known) && known != null)
        {
            return known;
        }

        foreach (UnityEngine.Object found in Resources.FindObjectsOfTypeAll(Il2CppType.Of<Material>()))
        {
            if (found.name == name)
            {
                Material material = found.Cast<Material>();
                Materials[name] = material;
                return material;
            }
        }

        Note($"the material {name}");
        return null;
    }

    /// <summary>
    /// Copies what is seen of the computer's lamp, without its switch and scripts. False if the lamp isn't there.
    /// </summary>
    public static bool CopyLamp(Transform parent, Vector3 place, float size)
    {
        Transform? lamp = FindLamp();
        if (lamp == null)
        {
            Note("the computer's lamp");
            return false;
        }

        Transform copy = Shapes.Child("Lamp", parent);
        Quaternion unturned = Quaternion.Inverse(parent.rotation);
        foreach (MeshRenderer source in lamp.GetComponentsInChildren<MeshRenderer>(true))
        {
            MeshFilter filter = source.GetComponent<MeshFilter>();
            if (filter == null || !IsShown(source.transform, lamp))
            {
                continue;
            }

            Transform part = AddRenderer(source.name, copy, filter.sharedMesh, source);
            part.localPosition = place + (unturned * (source.transform.position - lamp.position) * size);
            part.localRotation = unturned * source.transform.rotation;
            part.localScale = source.transform.lossyScale * size;
        }

        return true;
    }

    /// <summary>Copies one of the game's small things to a place. False if it isn't there.</summary>
    /// <param name="place">Where the middle of it goes.</param>
    /// <param name="main">The way its main axis points, such as a pencil's tip.</param>
    public static bool CopyPiece(string prop, Transform parent, Vector3 place, Vector3 main, Vector3 side, float size)
    {
        if (!Pieces.TryGetValue(prop, out (string Mesh, string Under, Vector3 Main, Vector3 Side) piece))
        {
            return false;
        }

        foreach (UnityEngine.Object found in Resources.FindObjectsOfTypeAll(Il2CppType.Of<MeshFilter>()))
        {
            MeshFilter filter = found.Cast<MeshFilter>();
            Mesh mesh = filter.sharedMesh;
            if (mesh == null || mesh.name != piece.Mesh || !IsUnder(filter.transform, piece.Under))
            {
                continue;
            }

            MeshRenderer source = filter.GetComponent<MeshRenderer>();
            if (source == null)
            {
                continue;
            }

            Quaternion turn = Quaternion.LookRotation(main, side) *
                Quaternion.Inverse(Quaternion.LookRotation(piece.Main, piece.Side));
            Transform copy = AddRenderer(prop, parent, mesh, source);
            copy.localRotation = turn;
            copy.localScale = Vector3.one * size;
            copy.localPosition = place - (turn * (mesh.bounds.center * size));
            if (prop == "can")
            {
                Relabel(copy.GetComponent<MeshRenderer>());
            }

            return true;
        }

        Note($"the {piece.Mesh} of {piece.Under}");
        return false;
    }

    // Whichever can was found, its first material is the label.
    private static void Relabel(MeshRenderer can)
    {
        Material? label = FindMaterial(CanLabel);
        if (label == null)
        {
            return;
        }

        var materials = can.sharedMaterials;
        materials[0] = label;
        can.sharedMaterials = materials;
    }

    private static Transform AddRenderer(string name, Transform parent, Mesh mesh, MeshRenderer source)
    {
        Transform copy = Shapes.Child(name, parent);
        copy.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
        copy.gameObject.AddComponent<MeshRenderer>().sharedMaterials = source.sharedMaterials;
        return copy;
    }

    private static Transform? FindLamp()
    {
        foreach (UnityEngine.Object found in Resources.FindObjectsOfTypeAll(Il2CppType.Of<Transform>()))
        {
            if (found.name != "Table Lamp")
            {
                continue;
            }

            Transform lamp = found.Cast<Transform>();
            Transform group = lamp.parent;
            if (group != null && group.name.StartsWith("- Lighting", StringComparison.Ordinal) &&
                Vector3.Distance(lamp.position, ComputerLampAt) < 0.3f)
            {
                return lamp;
            }
        }

        return null;
    }

    // The whole lamp may be switched off, so only its own parts say whether they are seen.
    private static bool IsShown(Transform part, Transform lamp)
    {
        for (Transform step = part; step != null && step != lamp; step = step.parent)
        {
            if (!step.gameObject.activeSelf || LampLeftOut.Contains(step.name) ||
                step.name.StartsWith("LOD", StringComparison.Ordinal))
            {
                return false;
            }
        }

        return true;
    }

    private static bool IsUnder(Transform part, string name)
    {
        for (Transform step = part.parent; step != null; step = step.parent)
        {
            if (step.name.StartsWith(name, StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }

    private static void Note(string what)
    {
        if (Missing.Add(what))
        {
            Melon<BalisticsMelon>.Logger.Warning($"Not found in the game: {what}. A plain stand-in is used, or it is left out.");
        }
    }
}
