using System.Numerics;
using System.Text;

namespace Ballistics.Core;

/// <summary>
/// One surface of one part of a model. x points right, y up and z away from the reader, as in Unity, and a triangle's
/// corners run clockwise seen from outside. Uvs are in metres.
/// </summary>
public sealed record MeshPart(
    string Model,
    string Part,
    string Surface,
    Vector3[] Positions,
    Vector3[] Normals,
    Vector2[] Uvs,
    int[] Triangles);

/// <summary>Where the mod puts something itself, such as one of the game's props: its middle and which way it faces.</summary>
public sealed record PropMarker(string Model, string Prop, Vector3 Position, Vector3 Main, Vector3 Side, float Size);

/// <summary>The models that tools/models/export.py writes.</summary>
public sealed record MeshFile(IReadOnlyList<MeshPart> Parts, IReadOnlyList<PropMarker> Markers)
{
    private const int Version = 1;

    public static MeshFile Read(Stream stream)
    {
        using BinaryReader reader = new(stream, Encoding.UTF8, leaveOpen: true);
        string magic = Encoding.ASCII.GetString(reader.ReadBytes(4));
        if (magic != "BALM")
        {
            throw new InvalidDataException("This is not a model file.");
        }

        int version = reader.ReadInt32();
        if (version != Version)
        {
            throw new InvalidDataException($"The model file has version {version}, and this mod reads {Version}.");
        }

        List<MeshPart> parts = new();
        int partCount = reader.ReadInt32();
        for (int index = 0; index < partCount; index++)
        {
            parts.Add(ReadPart(reader));
        }

        List<PropMarker> markers = new();
        int markerCount = reader.ReadInt32();
        for (int index = 0; index < markerCount; index++)
        {
            string model = reader.ReadString();
            string prop = reader.ReadString();
            markers.Add(new PropMarker(
                model, prop, ReadVector(reader), ReadVector(reader), ReadVector(reader), reader.ReadSingle()));
        }

        return new MeshFile(parts, markers);
    }

    private static MeshPart ReadPart(BinaryReader reader)
    {
        string model = reader.ReadString();
        string part = reader.ReadString();
        string surface = reader.ReadString();
        int vertexCount = reader.ReadInt32();
        Vector3[] positions = new Vector3[vertexCount];
        Vector3[] normals = new Vector3[vertexCount];
        Vector2[] uvs = new Vector2[vertexCount];
        for (int vertex = 0; vertex < vertexCount; vertex++)
        {
            positions[vertex] = ReadVector(reader);
            normals[vertex] = ReadVector(reader);
            uvs[vertex] = new Vector2(reader.ReadSingle(), reader.ReadSingle());
        }

        int[] triangles = new int[reader.ReadInt32()];
        for (int index = 0; index < triangles.Length; index++)
        {
            triangles[index] = reader.ReadInt32();
        }

        return new MeshPart(model, part, surface, positions, normals, uvs, triangles);
    }

    private static Vector3 ReadVector(BinaryReader reader)
    {
        return new Vector3(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle());
    }
}
