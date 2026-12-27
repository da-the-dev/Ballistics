using Ballistics.Core;

namespace Ballistics.Tests;

public class FiringTableTests
{
    private const double BlastRadiusKilometres = 0.25;

    private static readonly Solver Shared = new();

    public static TheoryData<int> Charges => new() { 1, 2, 3, 4, 5, 6 };

    [Theory]
    [MemberData(nameof(Charges))]
    public void Interpolating_the_table_lands_inside_the_blast(int charge)
    {
        ChargeSpec spec = PowderCharge.Spec(charge);

        foreach (Shell shell in ShellCatalog.All)
        {
            IReadOnlyList<FiringTableRow> rows = FiringTable.Build(Shared, shell, spec);
            Assert.Equal(spec.MaximumRangeKilometres, rows[^1].RangeKilometres);

            for (int index = 1; index < rows.Count; index++)
            {
                FiringTableRow below = rows[index - 1];
                FiringTableRow above = rows[index];
                double elevation = (below.ElevationDegrees + above.ElevationDegrees) / 2;
                double wanted = (below.RangeKilometres + above.RangeKilometres) / 2;

                double landed = Shared.Fly(shell, spec, elevation, 0, Conditions.Calm).RangeKilometres;

                Assert.InRange(landed, wanted - BlastRadiusKilometres, wanted + BlastRadiusKilometres);
            }
        }
    }

    [Fact]
    public void A_page_lists_wind_columns_only_when_asked()
    {
        IReadOnlyList<FiringTableRow> rows = FiringTable.Build(Shared, ShellCatalog.Reference, PowderCharge.Spec(1));

        string plain = FiringTable.Format("HE", 1, rows, withWind: false);
        string windy = FiringTable.Format("HE", 1, rows, withWind: true);

        Assert.StartsWith("HE, charge 1\n", plain, StringComparison.Ordinal);
        Assert.DoesNotContain("cross", plain, StringComparison.Ordinal);
        Assert.Contains("cross", windy, StringComparison.Ordinal);
        Assert.Equal(rows.Count + 2, windy.TrimEnd('\n').Split('\n').Length);
    }
}
