using Ballistics.Core;

namespace Ballistics.Tests;

public class AirEffectTests
{
    private static readonly Solver Shared = new();

    private static double Crosswind(Shell shell)
    {
        ChargeSpec spec = PowderCharge.Spec(6);
        Solution? solution = Shared.Solve(shell, spec, 30, 0, Conditions.Calm);
        Assert.NotNull(solution);
        return Shared.Fly(shell, spec, solution.ElevationDegrees, 0, new Conditions(10, 270, 0, false)).DriftDegrees;
    }

    [Fact]
    public void Each_level_lets_the_wind_push_harder()
    {
        double[] drifts = Enumerable.Range(1, 5).Select(level => Crosswind(ShellCatalog.Reference.WithAirEffect(level))).ToArray();

        Assert.Equal(drifts.OrderBy(drift => drift), drifts);
        Assert.InRange(drifts[4] / drifts[2], 1.7, 2.1);
        Assert.True(drifts[0] < drifts[2] / 3);
    }

    [Fact]
    public void Level_three_is_the_catalog_and_others_are_clamped()
    {
        Shell shell = ShellCatalog.Reference;

        Assert.Equal(shell, shell.WithAirEffect(Shell.NormalAirEffect));
        Assert.Equal(shell.WithAirEffect(1), shell.WithAirEffect(-4));
        Assert.Equal(shell.WithAirEffect(5), shell.WithAirEffect(9));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(5)]
    public void Every_shell_still_reaches_and_the_table_still_works(int level)
    {
        foreach (Shell shell in ShellCatalog.All.Select(shell => shell.WithAirEffect(level)))
        {
            foreach (int charge in new[] { 1, 6 })
            {
                ChargeSpec spec = PowderCharge.Spec(charge);
                IReadOnlyList<FiringTableRow> rows = FiringTable.Build(Shared, shell, spec);
                Assert.Equal(spec.MaximumRangeKilometres, rows[^1].RangeKilometres);

                for (int index = 1; index < rows.Count; index++)
                {
                    double middle = (rows[index - 1].ElevationDegrees + rows[index].ElevationDegrees) / 2;
                    double landed = Shared.Fly(shell, spec, middle, 0, Conditions.Calm).RangeKilometres;
                    Assert.InRange(landed, rows[index].RangeKilometres - 0.75, rows[index].RangeKilometres - 0.25);
                }
            }
        }
    }
}
