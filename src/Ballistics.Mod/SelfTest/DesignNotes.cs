#if SELFTEST
using Il2Cpp;
using Il2CppFMODUnity;
using MelonLoader;
using UnityEngine;

namespace Ballistics.Mod.SelfTest;

/// <summary>
/// Lists what a design needs from the running game: the sounds it has, and how the clipboard is put together. It
/// checks nothing.
/// </summary>
internal static class DesignNotes
{
    public static void Write(MelonLogger.Instance log)
    {
        foreach (UnityEngine.Object found in Resources.FindObjectsOfTypeAll(Il2CppInterop.Runtime.Il2CppType.Of<StudioEventEmitter>()))
        {
            StudioEventEmitter emitter = found.Cast<StudioEventEmitter>();
            log.Msg($"SELFTEST sound: '{emitter.gameObject.name}' in '{Parents(emitter.transform)}'");
        }

        NotepadSection notes = NotepadSection.ResolveByTag("MarkerNotes");
        if (notes == null || notes.TargetText == null)
        {
            return;
        }

        Transform top = notes.TargetText.transform;
        while (top.parent != null && top.GetComponent<ClipboardStateController>() == null)
        {
            top = top.parent;
        }

        log.Msg($"SELFTEST clipboard: under '{Parents(top)}'");
        List(log, top, 0);
    }

    private static string Parents(Transform transform)
    {
        string path = transform.name;
        for (Transform parent = transform.parent; parent != null; parent = parent.parent)
        {
            path = parent.name + "/" + path;
        }

        return path;
    }

    private static void List(MelonLogger.Instance log, Transform transform, int depth)
    {
        List<string> parts = new();
        foreach (Component component in transform.GetComponents<Component>())
        {
            parts.Add(component.GetIl2CppType().Name);
        }

        Vector3 place = transform.position;
        log.Msg($"SELFTEST clipboard: {new string(' ', depth * 2)}{transform.name} active={transform.gameObject.activeSelf} at ({place.x:0.000}, {place.y:0.000}, {place.z:0.000}) [{string.Join(", ", parts)}]");
        for (int child = 0; child < transform.childCount; child++)
        {
            List(log, transform.GetChild(child), depth + 1);
        }
    }
}
#endif
