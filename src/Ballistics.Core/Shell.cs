namespace Ballistics.Core;

/// <summary>The physical properties that decide how a shell slows down in the air.</summary>
public sealed record Shell(string Id, double MassKilograms, double CalibreMetres, double DragCoefficient)
{
    public const int WeakestAirEffect = 1;
    public const int NormalAirEffect = 3;
    public const int StrongestAirEffect = 5;

    // The guns are 800 mm but the catalog describes 203 mm shells. The same shape scaled up to 800 mm is heavier by
    // the cube of the size and wider by the square, so air slows it less by the ratio of the calibres.
    private static readonly double[] DragScales = { 203.0 / 800.0, 0.6, 1, 1.5, 2 };

    /// <summary>Returns the shell with weaker or stronger drag, from 1 (a real 800 mm shell) to 5 (double).</summary>
    public Shell WithAirEffect(int level)
    {
        int index = Math.Clamp(level, WeakestAirEffect, StrongestAirEffect) - 1;
        return this with { DragCoefficient = DragCoefficient * DragScales[index] };
    }
}

/// <summary>Mass and drag for the game's shells. The game has no such data, so these are our own estimates.</summary>
public static class ShellCatalog
{
    private const double Calibre = 0.203;

    private static readonly Dictionary<string, Shell> Shells = new[]
    {
        Make("EMPT", 80, 0.22),
        Make("AP", 152, 0.15),
        Make("APHE", 143, 0.16),
        Make("ATMC", 125, 0.18),
        Make("CLMN", 108, 0.19),
        Make("CYAN", 104, 0.19),
        Make("DRIL", 150, 0.15),
        Make("EQKE", 160, 0.16),
        Make("FLCH", 105, 0.19),
        Make("HCHE", 112, 0.19),
        Make("HE", 118, 0.18),
        Make("INCN", 106, 0.19),
        Make("LE", 100, 0.18),
        Make("PLCM", 102, 0.19),
        Make("PHGN", 104, 0.19),
        Make("PRPG", 90, 0.21),
        Make("SMK", 98, 0.20),
        Make("STAR", 92, 0.21),
        Make("TEAR", 98, 0.20),
        Make("THRM", 114, 0.19),
        Make("WP", 108, 0.19),
    }.ToDictionary(shell => shell.Id, StringComparer.OrdinalIgnoreCase);

    /// <summary>The high-explosive shell, which stands in for any shell we don't know.</summary>
    public static Shell Reference => Shells["HE"];

    public static IReadOnlyCollection<Shell> All => Shells.Values;

    public static Shell Find(string? id)
    {
        if (id != null && Shells.TryGetValue(id, out Shell? shell))
        {
            return shell;
        }

        return Reference;
    }

    private static Shell Make(string id, double massKilograms, double dragCoefficient)
    {
        return new Shell(id, massKilograms, Calibre, dragCoefficient);
    }
}
