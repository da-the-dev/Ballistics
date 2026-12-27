using System.Numerics;
using System.Text;
using Ballistics.Core;

namespace Ballistics.Tests;

public class MeshFileTests
{
    // The surfaces the mod knows how to paint.
    private static readonly string[] Surfaces =
    {
        "enamel", "paint", "brass", "steel", "red", "wood", "cloth", "ink", "ivory", "pointer", "pointer_red",
    };

    private static readonly int[] OneCorner = { 0, 0, 0 };

    private static readonly string[] DeskPlaces =
    {
        "lamp", "light", "nameplate", "can", "compass", "pencil_red", "pencil_yellow", "pencil_white", "nut",
    };

    // The file the mod embeds, copied next to the tests.
    private static readonly MeshFile Models = Load();

    private static MeshFile Load()
    {
        using FileStream stream = File.OpenRead(Path.Combine(AppContext.BaseDirectory, "bunker.bin"));
        return MeshFile.Read(stream);
    }

    private static List<Vector3> PointsOf(string model, string part)
    {
        return Models.Parts.Where(mesh => mesh.Model == model && mesh.Part == part).SelectMany(mesh => mesh.Positions).ToList();
    }

    [Fact]
    public void Reads_a_part_and_a_marker()
    {
        using MemoryStream stream = new();
        using (BinaryWriter writer = new(stream, Encoding.UTF8, leaveOpen: true))
        {
            writer.Write("BALM"u8.ToArray());
            writer.Write(1);
            writer.Write(1);
            writer.Write("desk");
            writer.Write("Desk");
            writer.Write("brass");
            writer.Write(1);
            foreach (float number in new float[] { 1, 2, 3, 0, 1, 0, 4, 5 })
            {
                writer.Write(number);
            }

            writer.Write(3);
            writer.Write(0);
            writer.Write(0);
            writer.Write(0);
            writer.Write(1);
            writer.Write("desk");
            writer.Write("lamp");
            foreach (float number in new float[] { 1, 2, 3, 0, 1, 0, 1, 0, 0, 0.5f })
            {
                writer.Write(number);
            }
        }

        stream.Position = 0;
        MeshFile file = MeshFile.Read(stream);

        MeshPart part = Assert.Single(file.Parts);
        Assert.Equal(("desk", "Desk", "brass"), (part.Model, part.Part, part.Surface));
        Assert.Equal(new Vector3(1, 2, 3), Assert.Single(part.Positions));
        Assert.Equal(new Vector3(0, 1, 0), Assert.Single(part.Normals));
        Assert.Equal(new Vector2(4, 5), Assert.Single(part.Uvs));
        Assert.Equal(OneCorner, part.Triangles);
        PropMarker marker = Assert.Single(file.Markers);
        Assert.Equal(new PropMarker("desk", "lamp", new(1, 2, 3), new(0, 1, 0), new(1, 0, 0), 0.5f), marker);
    }

    [Fact]
    public void Refuses_another_kind_of_file()
    {
        using MemoryStream stream = new("PNG, not a model"u8.ToArray());
        Assert.Throws<InvalidDataException>(() => MeshFile.Read(stream));
    }

    [Fact]
    public void Every_part_can_be_painted_and_drawn()
    {
        foreach (MeshPart mesh in Models.Parts)
        {
            Assert.Contains(mesh.Surface, Surfaces);
            Assert.NotEmpty(mesh.Triangles);
            Assert.Equal(0, mesh.Triangles.Length % 3);
            Assert.All(mesh.Triangles, index => Assert.InRange(index, 0, mesh.Positions.Length - 1));
            Assert.All(mesh.Normals, normal => Assert.InRange(normal.Length(), 0.99f, 1.01f));
        }
    }

    // Unity draws a triangle from the side its corners run clockwise on. One wound the wrong way can't be seen.
    [Fact]
    public void Every_triangle_faces_the_way_its_normals_point()
    {
        foreach (MeshPart mesh in Models.Parts)
        {
            for (int first = 0; first < mesh.Triangles.Length; first += 3)
            {
                int a = mesh.Triangles[first];
                int b = mesh.Triangles[first + 1];
                int c = mesh.Triangles[first + 2];
                Vector3 face = Vector3.Cross(mesh.Positions[b] - mesh.Positions[a], mesh.Positions[c] - mesh.Positions[a]);
                Vector3 normal = mesh.Normals[a] + mesh.Normals[b] + mesh.Normals[c];

                // Rounded edges leave a few slivers with no direction of their own.
                if (face.Length() < 1e-8f)
                {
                    continue;
                }

                Assert.True(Vector3.Dot(face, normal) > 0, $"{mesh.Model} {mesh.Part} {mesh.Surface}, triangle {first / 3}");
            }
        }
    }

    // The cloth has one side only, so wound backwards it can't be seen from the room. The player stands towards +x.
    [Theory]
    [InlineData("Blanket")]
    [InlineData("BlanketHand")]
    public void The_blanket_shows_its_outer_side(string part)
    {
        MeshPart cloth = Models.Parts.Single(mesh => mesh.Model == "blanket" && mesh.Part == part);
        float front = cloth.Positions.Max(point => point.X);
        float top = cloth.Positions.Max(point => point.Y);

        for (int index = 0; index < cloth.Positions.Length; index++)
        {
            if (cloth.Positions[index].X > front - 0.02f)
            {
                Assert.True(cloth.Normals[index].X > 0, $"front, point {index}");
            }

            if (cloth.Positions[index].Y > top - 0.01f)
            {
                Assert.True(cloth.Normals[index].Y > 0, $"top, point {index}");
            }
        }
    }

    [Fact]
    public void The_housing_is_as_wide_as_the_calculator_it_is_clicked_as()
    {
        List<Vector3> housing = PointsOf("calculator", "Housing");

        // The end plates stand just outside the drum, and the base a little further.
        Assert.InRange(housing.Min(point => point.X), (float)CalculatorLayout.HousingLeft - 0.03f, (float)CalculatorLayout.HousingLeft);
        Assert.InRange(housing.Max(point => point.X), (float)CalculatorLayout.HousingRight, (float)CalculatorLayout.HousingRight + 0.03f);
    }

    [Theory]
    [InlineData("Lever")]
    [InlineData("LeverRed")]
    public void A_lever_is_a_pointer_just_off_the_drum_beside_its_digits(string part)
    {
        List<Vector3> lever = PointsOf("calculator", part);

        Assert.InRange(lever.Min(point => point.Z), -(float)CalculatorLayout.DrumRadius - 0.004f, -(float)CalculatorLayout.DrumRadius);
        Assert.InRange(lever.Min(point => point.X), -0.01f, -0.007f);
        Assert.InRange(lever.Max(point => point.X), 0.004f, 0.007f);
    }

    [Fact]
    public void A_dial_fits_between_its_neighbours()
    {
        List<Vector3> dial = PointsOf("calculator", "Dial");

        Assert.True(dial.Max(point => point.X) - dial.Min(point => point.X) < CalculatorLayout.Pitch);
        float radius = dial.Max(point => MathF.Sqrt((point.Y * point.Y) + (point.Z * point.Z)));
        Assert.InRange(radius, (float)CalculatorLayout.DialRadius, (float)CalculatorLayout.DialRadius + 0.0015f);
    }

    [Fact]
    public void The_peg_stays_behind_the_clipboard_it_carries()
    {
        Assert.True(PointsOf("peg", "Peg").Min(point => point.Z) >= 0.006f);
    }

    [Theory]
    [InlineData("pencil_red")]
    [InlineData("pencil_yellow")]
    [InlineData("pencil_white")]
    public void A_pencil_stands_inside_the_can(string prop)
    {
        // The game's can and pencil: how wide and tall the can is as placed, and how thick the pencil.
        const float canRadius = 0.042f;
        const float canHeight = 0.103f;
        const float halfPencil = 0.01f;
        const float halfLength = 0.088f;
        PropMarker can = Models.Markers.Single(marker => marker.Prop == "can");
        PropMarker pencil = Models.Markers.Single(marker => marker.Prop == prop);
        float rim = can.Position.Y + (canHeight / 2);
        Vector3 foot = pencil.Position - (pencil.Main * halfLength);
        Vector3 atRim = foot + (pencil.Main * ((rim - foot.Y) / pencil.Main.Y));

        foreach (Vector3 point in new[] { foot, atRim })
        {
            float fromMiddle = new Vector2(point.X - can.Position.X, point.Z - can.Position.Z).Length();
            Assert.True(fromMiddle + halfPencil < canRadius, $"{prop} is {fromMiddle} from the middle of the can");
        }
    }

    [Fact]
    public void The_desk_has_a_place_for_everything_the_mod_adds_to_it()
    {
        string[] places = Models.Markers.Where(marker => marker.Model == "desk").Select(marker => marker.Prop).ToArray();

        foreach (string prop in DeskPlaces)
        {
            Assert.Contains(prop, places);
        }
    }
}
