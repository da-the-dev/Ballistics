using Il2CppTMPro;
using UnityEngine;

namespace Ballistics.Mod;

/// <summary>A thought cloud before the player's eyes, gone after a few seconds.</summary>
internal sealed class Thought
{
    private const float Seconds = 3.5f;

    private static readonly Color Ink = new(0.10f, 0.08f, 0.06f);
    private static readonly Color CloudColour = new(0.85f, 0.82f, 0.74f);

    private GameObject? _cloud;
    private float _goneAt;

    public void Show(string words)
    {
        Camera camera = Camera.main;
        if (camera == null)
        {
            return;
        }

        Hide();
        Shapes? shapes = DeskItem.MakeShapes(out GameObject? template);
        if (shapes == null)
        {
            return;
        }

        _cloud = Shapes.Child("Ballistics thought", camera.transform).gameObject;
        Transform root = _cloud.transform;
        // Below the middle of the view, near enough that nothing in the bunker comes between.
        root.localPosition = new Vector3(0, -0.045f, 0.25f);

        Material paper = shapes.Paper(CloudColour, 0.4f);
        Puff(root, paper, 0, 0, 0.16f, 0.036f);
        for (int puff = 0; puff < 12; puff++)
        {
            float angle = puff * Mathf.PI / 6;
            Puff(root, paper, 0.068f * Mathf.Cos(angle), 0.015f * Mathf.Sin(angle), 0.036f, 0.022f);
        }

        // The little ones that lead back to the thinker.
        Puff(root, paper, -0.03f, -0.037f, 0.014f, 0.010f);
        Puff(root, paper, -0.042f, -0.050f, 0.008f, 0.006f);

        TextMeshPro label = shapes.Label("Words", root, Ink, words, 0.0062f);
        label.transform.localPosition = new Vector3(0, 0, -0.004f);
        UnityEngine.Object.Destroy(template);
        _goneAt = Time.unscaledTime + Seconds;
    }

    /// <summary>Call every frame.</summary>
    public void Update()
    {
        if (_cloud != null && Time.unscaledTime >= _goneAt)
        {
            Hide();
        }
    }

    private void Hide()
    {
        if (_cloud != null)
        {
            UnityEngine.Object.Destroy(_cloud);
            _cloud = null;
        }
    }

    private static void Puff(Transform parent, Material paper, float x, float y, float width, float height)
    {
        GameObject puff = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        // It is only to look at.
        UnityEngine.Object.Destroy(puff.GetComponent<Collider>());
        puff.transform.SetParent(parent, false);
        puff.transform.localPosition = new Vector3(x, y, 0);
        puff.transform.localScale = new Vector3(width, height, 0.004f);
        puff.GetComponent<Renderer>().sharedMaterial = paper;
    }
}
