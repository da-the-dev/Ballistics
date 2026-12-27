namespace Ballistics.Core;

/// <summary>One page. The notes at the front have a number instead of a shell and charge.</summary>
public sealed record NotebookPage(string? ShellId, int Number)
{
    public bool IsNotes => ShellId == null;
}

/// <summary>
/// The order of the pages. Two facing pages make a spread: first two spreads of notes, then three for each shell with
/// charges 1 and 2, 3 and 4, and 5 and 6. The notes and each shell have a tab.
/// </summary>
public sealed class Notebook
{
    public const string NotesTab = "NOTES";
    private const int NotesSpreads = 2;
    private const int SpreadsPerShell = PowderCharge.Highest / 2;

    public Notebook(IEnumerable<string> shellIds)
    {
        Tabs = shellIds.OrderBy(id => id, StringComparer.Ordinal).Prepend(NotesTab).ToList();
    }

    public IReadOnlyList<string> Tabs { get; }

    public int SpreadCount => NotesSpreads + ((Tabs.Count - 1) * SpreadsPerShell);

    /// <summary>The spread the book is open at. It stays there when the book is put away.</summary>
    public int Spread { get; private set; }

    public void GoTo(int spread) => Spread = Math.Clamp(spread, 0, SpreadCount - 1);

    /// <summary>The spread one page turn on from where the book is open, or null past either cover.</summary>
    /// <param name="step">1 turns forwards, -1 back.</param>
    /// <param name="hasSecondNotes">False passes over the second spread of notes, which is blank on a calm day.</param>
    public int? Neighbour(int step, bool hasSecondNotes)
    {
        int next = Spread + step;
        if (!hasSecondNotes && next == 1)
        {
            next += step;
        }

        return next >= 0 && next < SpreadCount ? next : null;
    }

    /// <summary>The first spread behind a tab.</summary>
    public static int SpreadOfTab(int tab) => tab == 0 ? 0 : NotesSpreads + ((tab - 1) * SpreadsPerShell);

    /// <summary>The tab a spread belongs to.</summary>
    public static int TabOfSpread(int spread)
    {
        return spread < NotesSpreads ? 0 : 1 + ((spread - NotesSpreads) / SpreadsPerShell);
    }

    public NotebookPage LeftPage(int spread) => Page(spread, 1);

    public NotebookPage RightPage(int spread) => Page(spread, 2);

    private NotebookPage Page(int spread, int side)
    {
        int tab = TabOfSpread(spread);
        int number = ((spread - SpreadOfTab(tab)) * 2) + side;
        return new NotebookPage(tab == 0 ? null : Tabs[tab], number);
    }
}
