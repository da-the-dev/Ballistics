using Il2Cpp;
using MelonLoader;
using UnityEngine;

namespace Ballistics.Mod;

/// <summary>
/// Temporary, for building the book's drag: logs where the game lets a card be put down, and what each card is made of
/// and lies on.
/// </summary>
internal static class SurfaceList
{
    public static void Write(MelonLogger.Instance log, string when)
    {
        log.Msg($"SURFACES {when}");
        foreach (UnityEngine.Object found in Resources.FindObjectsOfTypeAll(Il2CppInterop.Runtime.Il2CppType.Of<DragSurface>()))
        {
            DragSurface surface = found.Cast<DragSurface>();
            BoxCollider box = surface.GetComponent<BoxCollider>();
            Vector3 size = box == null ? Vector3.zero : Vector3.Scale(box.size, box.transform.lossyScale);
            string deck = surface.sourceDeckArea == null ? "none" : surface.sourceDeckArea.name;
            log.Msg(
                $"SURFACE {PathOf(surface.transform)} active={surface.isActiveAndEnabled} at={surface.transform.position} " +
                $"forward={surface.transform.forward} size={size} scale={surface.surfaceScaleMultiplier} " +
                $"priority={surface.handoffPriority} clamp={surface.clampToBounds} lift={surface.defaultDragLift} " +
                $"deck={deck} layer={surface.gameObject.layer}");
        }

        foreach (UnityEngine.Object found in Resources.FindObjectsOfTypeAll(Il2CppInterop.Runtime.Il2CppType.Of<DraggableItem>()))
        {
            DraggableItem item = found.Cast<DraggableItem>();
            string surface = item.surfaceRef == null ? "none" : PathOf(item.surfaceRef.transform);
            string collider = item.Col == null ? "none" : item.Col.GetIl2CppType().Name;
            log.Msg(
                $"ITEM {PathOf(item.transform)} surface={surface} handoff={item.enableSurfaceHandoff} collider={collider} " +
                $"layer={item.gameObject.layer} anchor={item.dragAnchorMode} scales={item.useSurfaceScaleMultiplier} " +
                $"rotates={item.matchSurfaceRotation} parts=[{PartsOf(item.gameObject)}]");
        }
    }

    private static string PartsOf(GameObject item)
    {
        List<string> parts = new();
        foreach (Component part in item.GetComponentsInChildren<Component>(true))
        {
            parts.Add($"{part.gameObject.name}:{part.GetIl2CppType().Name}");
        }

        return string.Join(" ", parts);
    }

    private static string PathOf(Transform part)
    {
        string path = part.name;
        for (Transform above = part.parent; above != null; above = above.parent)
        {
            path = above.name + "/" + path;
        }

        return path;
    }
}
