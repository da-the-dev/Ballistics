using Il2CppTMPro;
using UnityEngine;

namespace Balistics.Mod;

/// <summary>
/// The desk that carries the firing tables, the calculator and the guide, from the model agreed in Blender. It stands
/// on the deck to the right of the artillery computer, with its back board behind the three of them.
/// </summary>
internal static class GunneryDesk
{
    // Heights and depths in the turret's space. The reader stands towards +x and reads towards -x.
    private const float Board = -3.745f;
    private const float Front = -3.40f;
    private const float Top = 0.27f;
    private const float DeskTop = -0.536f;
    private const float Deck = -1.82f;
    private const float Left = -16.34f;
    private const float Right = -15.50f;
    private const float LampAt = -15.92f;

    private static readonly Color Steel = new(0.34f, 0.39f, 0.36f);
    private static readonly Color Edge = new(0.22f, 0.24f, 0.23f);
    private static readonly Color Wood = new(0.40f, 0.26f, 0.17f);
    private static readonly Color Brass = new(0.62f, 0.48f, 0.24f);
    private static readonly Color Rivet = new(0.52f, 0.52f, 0.48f);
    private static readonly Color Shade = new(0.10f, 0.40f, 0.22f);
    private static readonly Color Bulb = new(1.00f, 0.82f, 0.55f);
    private static readonly Color Ink = new(0.08f, 0.07f, 0.06f);
    private static readonly Color[] Pencils = { new(0.62f, 0.16f, 0.10f), new(0.82f, 0.64f, 0.12f), new(0.14f, 0.18f, 0.44f) };

    /// <param name="stand">The space to build in: x right, y up and z away from the reader.</param>
    /// <param name="origin">Where that space is in the turret's space.</param>
    public static GameObject Build(Transform stand, Vector3 origin, Shapes shapes)
    {
        GameObject desk = Shapes.Child("Balistics gunnery desk", stand).gameObject;
        Builder build = new(desk.transform, origin, shapes);
        BuildBoard(build);
        BuildDeskTop(build);
        BuildLamp(build);
        BuildPencils(build);
        return desk;
    }

    private static void BuildBoard(Builder build)
    {
        build.Box(Steel, Board - 0.016f, Board, DeskTop, Top, Left + 0.02f, Right - 0.02f);
        foreach (float height in new[] { Top, DeskTop + 0.01f })
        {
            build.Rod(Edge, new Vector3(Board - 0.006f, height, Left), new Vector3(Board - 0.006f, height, Right), 0.018f);
        }

        foreach (float post in new[] { Left + 0.02f, Right - 0.02f })
        {
            build.Rod(Edge, new Vector3(Board - 0.006f, Deck, post), new Vector3(Board - 0.006f, Top + 0.02f, post), 0.024f);
            build.Box(Brass, Board - 0.034f, Board + 0.022f, Top + 0.02f, Top + 0.042f, post - 0.028f, post + 0.028f);
            build.Box(Edge, Board - 0.09f, Board + 0.09f, Deck, Deck + 0.018f, post - 0.07f, post + 0.07f);
            foreach (float across in new[] { -0.06f, 0.06f })
            {
                foreach (float along in new[] { -0.045f, 0.045f })
                {
                    Vector3 foot = new(Board + across, Deck + 0.018f, post + along);
                    build.Rod(Rivet, foot, foot + new Vector3(0, 0.018f, 0), 0.011f);
                }
            }
        }

        for (int index = 0; index < 9; index++)
        {
            float along = Left + 0.06f + (index * (Right - Left - 0.12f) / 8);
            foreach (float height in new[] { Top - 0.032f, DeskTop + 0.05f })
            {
                build.Rod(Rivet, new Vector3(Board - 0.002f, height, along), new Vector3(Board + 0.005f, height, along), 0.008f);
            }
        }

        build.Rod(Brass, new Vector3(Board - 0.006f, Deck + 0.2f, Left + 0.02f), new Vector3(Board - 0.006f, Deck + 0.2f, Right - 0.02f), 0.014f);

        // The nameplate, above the book.
        build.Box(Brass, Board, Board + 0.008f, Top - 0.072f, Top - 0.022f, -16.14f, -15.86f);
        build.Lettering("GUNNERY DESK", Ink, new Vector3(Board + 0.0095f, Top - 0.047f, -16.0f), 0.027f);
    }

    private static void BuildDeskTop(Builder build)
    {
        build.Box(Wood, Board, Front, DeskTop - 0.032f, DeskTop, Left + 0.03f, Right - 0.03f);
        build.Box(Brass, Front, Front + 0.012f, DeskTop - 0.036f, DeskTop + 0.008f, Left + 0.025f, Right - 0.025f);
        foreach (float side in new[] { Left + 0.03f, Right - 0.03f })
        {
            build.Box(Edge, Board, Front, DeskTop - 0.06f, DeskTop + 0.03f, side - 0.006f, side + 0.006f);
        }

        foreach (float side in new[] { Left + 0.09f, Right - 0.09f })
        {
            build.Rod(Steel, new Vector3(Board, DeskTop - 0.36f, side), new Vector3(Front - 0.05f, DeskTop - 0.05f, side), 0.013f);
        }

        // A drawer for spare cards.
        build.Box(Steel, -3.72f, -3.44f, DeskTop - 0.14f, DeskTop - 0.034f, -16.12f, -15.72f);
        build.Box(Edge, -3.44f, -3.428f, DeskTop - 0.145f, DeskTop - 0.032f, -16.13f, -15.71f);
        build.Rod(Brass, new Vector3(-3.405f, DeskTop - 0.09f, -15.98f), new Vector3(-3.405f, DeskTop - 0.09f, -15.86f), 0.008f);
        foreach (float along in new[] { -15.98f, -15.86f })
        {
            build.Rod(Brass, new Vector3(-3.43f, DeskTop - 0.09f, along), new Vector3(-3.405f, DeskTop - 0.09f, along), 0.005f);
        }
    }

    // A green-shaded lamp on a brass arm, like the computer's.
    private static void BuildLamp(Builder build)
    {
        Vector3 root = new(Board, Top, LampAt);
        Vector3 bend = new(Board + 0.025f, Top + 0.052f, LampAt);
        Vector3 head = new(-3.55f, Top + 0.066f, LampAt);
        build.Rod(Brass, root, bend, 0.011f);
        build.Rod(Brass, bend, head, 0.011f);
        build.LampShade(Shade, head + new Vector3(0.01f, 0, 0), 0.022f, 0.08f, 0.062f);
        build.Glow(Bulb, head + new Vector3(0.01f, -0.052f, -0.03f), head + new Vector3(0.01f, -0.052f, 0.03f), 0.016f);
        build.Light(Bulb, head + new Vector3(0.03f, -0.08f, 0));
    }

    private static void BuildPencils(Builder build)
    {
        Vector3 cup = new(-3.55f, DeskTop, -15.58f);
        build.Rod(Brass, cup, cup + new Vector3(0, 0.08f, 0), 0.032f);
        Vector3[] leans = { new(0.012f, 0, 0.006f), new(-0.01f, 0, -0.008f), new(0, 0, 0.014f) };
        for (int index = 0; index < leans.Length; index++)
        {
            Vector3 low = cup + leans[index] + new Vector3(0, 0.03f, 0);
            Vector3 high = cup + (leans[index] * 3) + new Vector3(0, 0.17f, 0);
            build.Rod(Pencils[index], low, high, 0.006f);
        }
    }

    /// <summary>Takes places in the turret's space and builds them in the stand's.</summary>
    private sealed class Builder
    {
        private readonly Transform _desk;
        private readonly Vector3 _origin;
        private readonly Shapes _shapes;

        public Builder(Transform desk, Vector3 origin, Shapes shapes)
        {
            _desk = desk;
            _origin = origin;
            _shapes = shapes;
        }

        public void Box(Color color, float x0, float x1, float y0, float y1, float z0, float z1)
        {
            Vector3 one = Here(new Vector3(x0, y0, z0));
            Vector3 other = Here(new Vector3(x1, y1, z1));
            _shapes.Box("Desk part", _desk, color, Vector3.Min(one, other), Vector3.Max(one, other));
        }

        public void Rod(Color color, Vector3 from, Vector3 to, float radius)
        {
            _shapes.Rod("Desk rod", _desk, color, Here(from), Here(to), radius);
        }

        public void Glow(Color color, Vector3 from, Vector3 to, float radius)
        {
            GameObject bulb = _shapes.Rod("Bulb", _desk, color, Here(from), Here(to), radius);
            Shapes.MakeGlow(bulb, color);
        }

        public void LampShade(Color color, Vector3 top, float topRadius, float bottomRadius, float height)
        {
            _shapes.Cone("Lamp shade", _desk, color, Here(top), topRadius, bottomRadius, height, 1.7f);
        }

        public void Light(Color color, Vector3 place)
        {
            Transform lamp = Shapes.Child("Desk light", _desk);
            lamp.localPosition = Here(place);
            Light light = lamp.gameObject.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = color;
            light.range = 0.9f;
            light.intensity = 0.12f;
        }

        public void Lettering(string text, Color color, Vector3 place, float letterSize)
        {
            TextMeshPro label = _shapes.Label(text, _desk, color, text, letterSize);
            label.transform.localPosition = Here(place);
        }

        // The stand's x runs along the turret's z, and its z runs back along the turret's x.
        private Vector3 Here(Vector3 place)
        {
            return new Vector3(place.z - _origin.z, place.y - _origin.y, _origin.x - place.x);
        }
    }
}
