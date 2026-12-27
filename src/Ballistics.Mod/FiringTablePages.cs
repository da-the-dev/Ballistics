using System.Collections.Concurrent;
using System.Diagnostics;
using System.Globalization;
using System.Text;
using Ballistics.Core;
using MelonLoader;
using MelonLoader.Utils;

namespace Ballistics.Mod;

/// <summary>
/// Builds every page of the firing table in the background, for the notebook and for a text file to print. The
/// notebook builds a page itself if the reader gets there first.
/// </summary>
internal static class FiringTablePages
{
    private static readonly ConcurrentDictionary<(Shell, int, bool), IReadOnlyList<FiringTableRow>> AllPages = new();
    private static int _run;

    public static bool IsFinished { get; private set; }

    public static IReadOnlyList<FiringTableRow> Page(string shellId, int charge)
    {
        return Page(ShellCatalog.Find(shellId).WithAirEffect(GameState.AirEffect), charge);
    }

    // It takes a few seconds, so it runs in the background. It must not touch any Unity or game object.
    public static void Start(MelonLogger.Instance log)
    {
        IsFinished = false;
        string folder = Path.Combine(MelonEnvironment.UserDataDirectory, "Ballistics");
        int run = Interlocked.Increment(ref _run);
        int airEffect = GameState.AirEffect;
        Task.Run(() => Write(folder, log, run, airEffect));
    }

    private static IReadOnlyList<FiringTableRow> Page(Shell shell, int charge)
    {
        return AllPages.GetOrAdd(
            (shell, charge, GameState.Solver.RealFlightTime),
            _ => FiringTable.Build(GameState.Solver, shell, PowderCharge.Spec(charge)));
    }

    private static void Write(string folder, MelonLogger.Instance log, int run, int airEffect)
    {
        try
        {
            Stopwatch watch = Stopwatch.StartNew();
            StringBuilder text = new();
            text.Append(CultureInfo.InvariantCulture, $"Ballistics firing tables, air effect {airEffect}: the last two columns show what a 10 m/s wind does.\n");
            foreach (Shell shell in ShellCatalog.All.OrderBy(shell => shell.Id, StringComparer.Ordinal))
            {
                for (int charge = 1; charge <= PowderCharge.Highest; charge++)
                {
                    // The settings changed again, and a newer run is writing the file.
                    if (run != _run)
                    {
                        return;
                    }

                    IReadOnlyList<FiringTableRow> rows = Page(shell.WithAirEffect(airEffect), charge);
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
