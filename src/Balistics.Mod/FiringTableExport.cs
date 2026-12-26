using System.Diagnostics;
using System.Text;
using Balistics.Core;
using MelonLoader;
using MelonLoader.Utils;

namespace Balistics.Mod;

/// <summary>Writes every page of the firing table to a text file, for printing.</summary>
internal static class FiringTableExport
{
    public static bool IsFinished { get; private set; }

    // It takes a few seconds, so it runs in the background. It must not touch any Unity or game object.
    public static void Start(MelonLogger.Instance log)
    {
        string folder = Path.Combine(MelonEnvironment.UserDataDirectory, "Balistics");
        Task.Run(() => Write(folder, log));
    }

    private static void Write(string folder, MelonLogger.Instance log)
    {
        try
        {
            Stopwatch watch = Stopwatch.StartNew();
            // The game's own solver, so that this also does the slow first-time work before a shell needs it.
            Solver solver = GameState.Solver;
            StringBuilder text = new();
            text.Append("Balistics firing tables: the last two columns show what a 10 m/s wind does.\n");
            foreach (Shell shell in ShellCatalog.All.OrderBy(shell => shell.Id, StringComparer.Ordinal))
            {
                for (int charge = 1; charge <= PowderCharge.Highest; charge++)
                {
                    IReadOnlyList<FiringTableRow> rows = FiringTable.Build(solver, shell, PowderCharge.Spec(charge));
                    text.Append('\n').Append(FiringTable.Format(shell.Id, charge, rows, withWind: true));
                }
            }

            Directory.CreateDirectory(folder);
            File.WriteAllText(Path.Combine(folder, "firing-tables.txt"), text.ToString());
            log.Msg($"Firing tables written to {folder} in {watch.Elapsed.TotalSeconds:0} s.");
            IsFinished = true;
        }
        // A missing printout shouldn't stop the game, whatever caused it.
        catch (Exception exception)
        {
            log.Warning($"Could not write the firing tables: {exception.Message}");
        }
    }
}
