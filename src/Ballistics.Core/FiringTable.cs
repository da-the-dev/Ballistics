using System.Globalization;
using System.Text;

namespace Ballistics.Core;

/// <summary>One line of a paper firing table.</summary>
/// <param name="HeadwindMetres">How far short a 10 m/s headwind drops the shell.</param>
/// <param name="CrosswindDegrees">How far right a 10 m/s wind from the left pushes it.</param>
public sealed record FiringTableRow(
    double RangeKilometres,
    double ElevationDegrees,
    double TimeSeconds,
    double HeadwindMetres,
    double CrosswindDegrees);

/// <summary>The fallback for a broken computer: one page per shell and charge, in 1 km steps.</summary>
public static class FiringTable
{
    public static IReadOnlyList<FiringTableRow> Build(Solver solver, Shell shell, ChargeSpec charge)
    {
        List<FiringTableRow> rows = new() { new FiringTableRow(0, 0, 0, 0, 0) };
        // The gun points north, so a wind from the north is a headwind and one from the west comes from the left.
        Conditions headwind = new(10, 0, 0, false);
        Conditions fromLeft = new(10, 270, 0, false);

        for (int kilometres = 1; kilometres <= charge.MaximumRangeKilometres; kilometres++)
        {
            Solution? solution = solver.Solve(shell, charge, kilometres, 0, Conditions.Calm);
            if (solution == null)
            {
                break;
            }

            double calmRange = solver.Fly(shell, charge, solution.ElevationDegrees, 0, Conditions.Calm).RangeKilometres;
            double headRange = solver.Fly(shell, charge, solution.ElevationDegrees, 0, headwind).RangeKilometres;
            double drift = solver.Fly(shell, charge, solution.ElevationDegrees, 0, fromLeft).DriftDegrees;
            rows.Add(new FiringTableRow(
                kilometres,
                solution.ElevationDegrees,
                solution.TimeSeconds,
                (calmRange - headRange) * 1000,
                drift));
        }

        return rows;
    }

    /// <summary>Lays the page out in fixed-width columns.</summary>
    public static string Format(string shellId, int charge, IReadOnlyList<FiringTableRow> rows, bool withWind)
    {
        CultureInfo culture = CultureInfo.InvariantCulture;
        StringBuilder page = new();
        page.Append(culture, $"{shellId}, charge {charge}").Append('\n');
        page.Append("  km    elev    time");
        if (withWind)
        {
            page.Append("   head 10   cross 10");
        }

        page.Append('\n');
        foreach (FiringTableRow row in rows)
        {
            page.Append(culture, $"{row.RangeKilometres,4:0}  {row.ElevationDegrees,6:0.00}  {row.TimeSeconds,6:0.0}");
            if (withWind)
            {
                page.Append(culture, $"  {-row.HeadwindMetres,6:0} m  {row.CrosswindDegrees,7:0.00}");
            }

            page.Append('\n');
        }

        return page.ToString();
    }
}
