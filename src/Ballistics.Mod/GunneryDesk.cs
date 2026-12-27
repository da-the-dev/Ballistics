using Ballistics.Core;
using Il2CppTMPro;
using MelonLoader;
using UnityEngine;

namespace Ballistics.Mod;

/// <summary>
/// The desk that carries the firing tables, the calculator and the guide, from the model agreed in Blender. It stands
/// on the deck to the right of the artillery computer. On it go the computer's lamp and some of the game's own things.
/// </summary>
internal static class GunneryDesk
{
    // Where the desk stands, in the turret's space. It was modelled around this point.
    private static readonly Vector3 Place = new(-3.52f, -0.52f, -15.98f);

    // The unseen box that stops the player, in the desk's space. It reaches from under the floor to the top of the back
    // board, because the player can step up onto anything as low as the desk top.
    private static readonly Vector3 SolidMiddle = new(0.06f, -0.08f, 0.06f);
    private static readonly Vector3 SolidSize = new(0.78f, 1.8f, 0.34f);

    // The game's layer for walls you can't see. The player is stopped by it, and the cursor looks straight through it.
    private const string WallLayer = "InvisibleWall";

    private static readonly Color Gilt = new(0.88f, 0.74f, 0.46f);
    private static readonly Color Bulb = new(1.00f, 0.82f, 0.55f);
    private static readonly Color Brass = new(0.62f, 0.48f, 0.24f);
    private static readonly Color Shade = new(0.10f, 0.40f, 0.22f);

    // For a pencil of the game's that can't be found.
    private static readonly Dictionary<string, Color> PlainPencils = new()
    {
        ["pencil_red"] = new Color(0.62f, 0.16f, 0.10f),
        ["pencil_yellow"] = new Color(0.82f, 0.64f, 0.12f),
        ["pencil_white"] = new Color(0.85f, 0.83f, 0.78f),
    };

    /// <param name="stand">The calculator's stand. The desk is turned as it is.</param>
    public static GameObject Build(Transform stand, Shapes shapes)
    {
        GameObject desk = Shapes.Child("Ballistics gunnery desk", stand).gameObject;
        desk.transform.position = stand.parent.TransformPoint(Place);
        MakeSolid(desk.transform);
        BunkerModels.Add("desk", "Desk", desk.transform, shapes);
        foreach (PropMarker marker in BunkerModels.Markers("desk"))
        {
            Furnish(desk.transform, marker, shapes);
        }

        return desk;
    }

    private static void MakeSolid(Transform desk)
    {
        int layer = LayerMask.NameToLayer(WallLayer);
        if (layer < 0)
        {
            Melon<BallisticsMelon>.Logger.Warning($"Not found in the game: the {WallLayer} layer. The desk can be walked through.");
            return;
        }

        Transform solid = Shapes.Child("Solid", desk);
        solid.gameObject.layer = layer;
        BoxCollider box = solid.gameObject.AddComponent<BoxCollider>();
        box.center = SolidMiddle;
        box.size = SolidSize;
    }

    private static void Furnish(Transform desk, PropMarker marker, Shapes shapes)
    {
        Vector3 place = BunkerModels.ToUnity(marker.Position);
        Vector3 main = BunkerModels.ToUnity(marker.Main);
        switch (marker.Prop)
        {
            case "nameplate":
                TextMeshPro label = shapes.Label("Name", desk, Gilt, "GUNNERY DESK", 0.027f);
                label.transform.localPosition = place;
                break;
            case "light":
                AddLight(desk, place);
                break;
            case "lamp":
                if (!GameProps.CopyLamp(desk, place, marker.Size))
                {
                    PlainLamp(desk, place, shapes);
                }

                break;
            default:
                Vector3 side = BunkerModels.ToUnity(marker.Side);
                bool isCopied = GameProps.CopyPiece(marker.Prop, desk, place, main, side, marker.Size);
                if (!isCopied && PlainPencils.TryGetValue(marker.Prop, out Color colour))
                {
                    shapes.Rod("Pencil", desk, colour, place - (main * 0.085f), place + (main * 0.085f), 0.006f);
                }
                else if (!isCopied && marker.Prop == "can")
                {
                    shapes.Rod("Pencil cup", desk, Brass, place - (main * 0.05f), place + (main * 0.04f), 0.035f);
                }

                break;
        }
    }

    // A green shade on a brass arm, if the computer's lamp can't be copied.
    private static void PlainLamp(Transform desk, Vector3 root, Shapes shapes)
    {
        Vector3 head = root + new Vector3(0, -0.02f, -0.2f);
        shapes.Rod("Lamp arm", desk, Brass, root, head, 0.011f);
        shapes.Cone("Lamp shade", desk, Shade, head, 0.022f, 0.08f, 0.062f, 1.7f);
        GameObject bulb = shapes.Rod(
            "Bulb", desk, Bulb, head + new Vector3(-0.03f, -0.052f, 0), head + new Vector3(0.03f, -0.052f, 0), 0.016f);
        Shapes.MakeGlow(bulb, Bulb);
    }

    private static void AddLight(Transform desk, Vector3 place)
    {
        Transform lamp = Shapes.Child("Desk light", desk);
        lamp.localPosition = place;
        Light light = lamp.gameObject.AddComponent<Light>();
        light.type = LightType.Point;
        light.color = Bulb;
        light.range = 0.9f;
        light.intensity = 0.12f;
    }
}
