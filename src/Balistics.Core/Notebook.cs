namespace Balistics.Core;

/// <summary>One page. The notes at the front have no shell or charge.</summary>
public sealed record NotebookPage(string? ShellId, int Charge)
{
    public static NotebookPage HowToAim { get; } = new(null, 0);

    public static NotebookPage HowToCorrect { get; } = new(null, 1);
}

/// <summary>
/// The order of the pages. Two facing pages make a spread: first the notes, then three spreads for each shell with
/// charges 1 and 2, 3 and 4, and 5 and 6.
/// </summary>
public sealed class Notebook
{
    private const int SpreadsPerShell = PowderCharge.Highest / 2;

    public Notebook(IEnumerable<string> shellIds)
    {
        ShellIds = shellIds.OrderBy(id => id, StringComparer.Ordinal).ToList();
    }

    public IReadOnlyList<string> ShellIds { get; }

    public int SpreadCount => 1 + (ShellIds.Count * SpreadsPerShell);

    /// <summary>The spread the book is open at. It stays there when the book is put away.</summary>
    public int Spread { get; private set; }

    public void GoTo(int spread) => Spread = Math.Clamp(spread, 0, SpreadCount - 1);

    /// <summary>The shell's first spread.</summary>
    public static int SpreadOfShell(int shellIndex) => 1 + (shellIndex * SpreadsPerShell);

    /// <summary>The shell on a spread, or -1 for the notes.</summary>
    public static int ShellOnSpread(int spread) => spread == 0 ? -1 : (spread - 1) / SpreadsPerShell;

    public NotebookPage LeftPage(int spread) => spread == 0 ? NotebookPage.HowToAim : TablePage(spread, 1);

    public NotebookPage RightPage(int spread) => spread == 0 ? NotebookPage.HowToCorrect : TablePage(spread, 2);

    private NotebookPage TablePage(int spread, int chargeOnSpread)
    {
        int spreadOfShell = (spread - 1) % SpreadsPerShell;
        return new NotebookPage(ShellIds[ShellOnSpread(spread)], (spreadOfShell * 2) + chargeOnSpread);
    }
}
