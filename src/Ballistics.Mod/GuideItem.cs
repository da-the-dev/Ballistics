using Il2CppInterop.Runtime.InteropTypes.Arrays;
using MelonLoader;
using UnityEngine;

namespace Ballistics.Mod;

/// <summary>
/// The gunnery guide: a clipboard like the game's operating manuals, with our five sheets on its paper. A click on the
/// paper turns to the next, and a click beside it puts it down.
/// </summary>
internal sealed class GuideItem : DeskItem
{
    private const int SheetCount = 5;
    // The paper glows with its own picture, so both the lit picture and the glowing one are swapped.
    private static readonly string[] PictureSlots = { "_BaseMap", "_MainTex", "_EmissionMap" };

    private readonly Texture2D?[] _sheets = new Texture2D?[SheetCount];
    private Material? _paper;
    private Renderer? _face;

    public GuideItem(MelonLogger.Instance log)
        : base(log)
    {
    }

    public int Sheet { get; private set; }

    protected override string Name => "Gunnery guide";

    // To the right of the firing table book.
    protected override Vector3 RestingPlace => new(-3.66f, -0.06f, -15.70f);

    protected override float RestingSize => 0.95f;

    // As the game's manuals are held.
    protected override Vector3 HeldPosition => new(0, 0, 0.328f);

    protected override float HeldSize => 0.78f;

    protected override bool KeepsPaper => true;

    /// <summary>Call every frame.</summary>
    /// <param name="isAvailable">True while a mission runs.</param>
    public void Update(bool isAvailable)
    {
        if (!Prepare(isAvailable) || !IsHeld || IsMoving || Cursor == null)
        {
            ShowPointer(Pointer.Normal);
            return;
        }

        bool isOnPaper = IsOnPaper(Cursor.Value);
        ShowPointer(isOnPaper ? Pointer.Hand : Pointer.Normal);
        if (IsClick)
        {
            Click(isOnPaper);
        }
    }

    public void Click(bool isOnPaper)
    {
        if (isOnPaper)
        {
            Show((Sheet + 1) % SheetCount);
        }
        else
        {
            PutBack();
        }
    }

    // It hangs showing its first sheet.
    public override void PutBack()
    {
        Show(0);
        base.PutBack();
    }

    /// <summary>Whether a point on screen is on the paper.</summary>
    public bool IsOnPaper(Vector2 screen)
    {
        Camera? camera = Eye;
        if (camera == null || _face == null)
        {
            return false;
        }

        Bounds bounds = _face.bounds;
        Vector2 low = new(float.MaxValue, float.MaxValue);
        Vector2 high = new(float.MinValue, float.MinValue);
        for (int corner = 0; corner < 8; corner++)
        {
            Vector3 way = new((corner & 1) == 0 ? -1 : 1, (corner & 2) == 0 ? -1 : 1, (corner & 4) == 0 ? -1 : 1);
            Vector2 point = camera.WorldToScreenPoint(bounds.center + Vector3.Scale(bounds.extents, way));
            low = Vector2.Min(low, point);
            high = Vector2.Max(high, point);
        }

        return screen.x >= low.x && screen.x <= high.x && screen.y >= low.y && screen.y <= high.y;
    }

    /// <summary>Gives a clipboard's paper one of our pictures in place of its own.</summary>
    /// <returns>Each part of the paper and the material it had.</returns>
    public static List<(Renderer Part, Material Before)> Repaper(Transform paper, Material sheet)
    {
        List<(Renderer, Material)> before = new();
        // The paper's mesh has simpler copies for when it is far away, which need the same picture.
        foreach (Renderer part in paper.GetComponentsInChildren<Renderer>(true))
        {
            before.Add((part, part.sharedMaterial));
            part.sharedMaterial = sheet;
        }

        return before;
    }

    /// <summary>One of the drawn sheets the mod carries.</summary>
    public static Texture2D LoadSheet(string name)
    {
        using Stream stream = typeof(GuideItem).Assembly.GetManifestResourceStream("Ballistics.Mod.Guide." + name)
            ?? throw new InvalidOperationException($"The mod is missing its picture {name}.");
        using MemoryStream bytes = new();
        stream.CopyTo(bytes);
        Texture2D texture = new(2, 2) { name = name, wrapMode = TextureWrapMode.Clamp };
        // Unity would otherwise unload it on the next scene change.
        texture.hideFlags = HideFlags.HideAndDontSave;
        ImageConversion.LoadImage(texture, (Il2CppStructArray<byte>)bytes.ToArray());
        return texture;
    }

    /// <summary>Puts a picture on a paper material.</summary>
    public static void Print(Material paper, Texture2D picture)
    {
        foreach (string slot in PictureSlots)
        {
            paper.SetTexture(slot, picture);
        }
    }

    protected override GameObject BuildContents(Transform pageSpace, Transform stand, Shapes shapes)
    {
        Transform paper = pageSpace.parent.Find("Paper mesh");
        _face = paper.GetComponent<Renderer>();
        _paper = new Material(_face.sharedMaterial) { name = "Ballistics guide paper" };
        Repaper(paper, _paper);

        for (int sheet = 0; sheet < SheetCount; sheet++)
        {
            _sheets[sheet] = LoadSheet($"guide-{sheet + 1}.jpg");
        }

        // The peg it hangs on, from the desk's board.
        GameObject peg = Shapes.Child("Ballistics guide peg", stand).gameObject;
        BunkerModels.Add("peg", "Peg", peg.transform, shapes);
        return peg;
    }

    protected override void OnBuilt()
    {
        Show(0);
        Log.Msg("The gunnery guide hangs to the right of the firing tables.");
    }

    private void Show(int sheet)
    {
        Sheet = sheet;
        if (_paper != null && _sheets[sheet] != null)
        {
            Print(_paper, _sheets[sheet]!);
        }
    }
}
