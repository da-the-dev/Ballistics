using Ballistics.Core;

namespace Ballistics.Tests;

public class SolverTests
{
    // Fitting a muzzle speed takes a moment, so the tests share one solver and its memory.
    private static readonly Solver Shared = new();

    public static TheoryData<int> Charges => new() { 1, 2, 3, 4, 5, 6 };

    [Theory]
    [MemberData(nameof(Charges))]
    public void Every_charge_reaches_its_band(int charge)
    {
        ChargeSpec spec = PowderCharge.Spec(charge);

        foreach (Shell shell in ShellCatalog.All)
        {
            Assert.NotNull(Shared.Solve(shell, spec, spec.MaximumRangeKilometres, 0, Conditions.Calm));
        }
    }

    [Theory]
    [MemberData(nameof(Charges))]
    public void Flying_a_solution_returns_the_target(int charge)
    {
        ChargeSpec spec = PowderCharge.Spec(charge);

        foreach (double share in new[] { 0.1, 0.5, 1.0 })
        {
            double range = spec.MaximumRangeKilometres * share;
            Solution? solution = Shared.Solve(ShellCatalog.Reference, spec, range, 40, Conditions.Calm);

            Assert.NotNull(solution);
            Impact impact = Shared.Fly(
                ShellCatalog.Reference, spec, solution.ElevationDegrees, solution.AimBearingDegrees, Conditions.Calm);
            Assert.Equal(range, impact.RangeKilometres, 3);
            Assert.Equal(solution.TimeSeconds, impact.TimeSeconds, 3);
        }
    }

    [Theory]
    [InlineData(0)]
    [InlineData(90)]
    [InlineData(217)]
    public void Wind_and_rotation_are_corrected_on_any_bearing(double bearing)
    {
        ChargeSpec spec = PowderCharge.Spec(6);
        Conditions weather = new(10, 300, 50, true);

        Solution? solution = Shared.Solve(ShellCatalog.Reference, spec, 25, bearing, weather);

        Assert.NotNull(solution);
        Impact impact = Shared.Fly(
            ShellCatalog.Reference, spec, solution.ElevationDegrees, solution.AimBearingDegrees, weather);
        Assert.Equal(25, impact.RangeKilometres, 2);
        double hit = Bearing.Normalize(solution.AimBearingDegrees + impact.DriftDegrees);
        Assert.Equal(0, Math.IEEERemainder(hit - bearing, 360), 2);
    }

    [Fact]
    public void Headwind_shortens_the_shot_and_wind_from_the_left_pushes_right()
    {
        ChargeSpec spec = PowderCharge.Spec(4);
        Shell shell = ShellCatalog.Reference;

        double calm = Shared.Fly(shell, spec, 25, 0, Conditions.Calm).RangeKilometres;
        double against = Shared.Fly(shell, spec, 25, 0, new Conditions(10, 0, 0, false)).RangeKilometres;
        double pushed = Shared.Fly(shell, spec, 25, 0, new Conditions(10, 270, 0, false)).DriftDegrees;

        Assert.True(against < calm);
        Assert.True(pushed > 0);
    }

    [Fact]
    public void Rotation_pushes_right_in_the_north_and_left_in_the_south()
    {
        ChargeSpec spec = PowderCharge.Spec(6);
        Shell shell = ShellCatalog.Reference;

        Assert.True(Shared.Fly(shell, spec, 30, 0, new Conditions(0, 0, 50, true)).DriftDegrees > 0);
        Assert.True(Shared.Fly(shell, spec, 30, 0, new Conditions(0, 0, -50, true)).DriftDegrees < 0);
    }

    [Fact]
    public void Results_hold_at_smaller_time_steps()
    {
        ChargeSpec spec = PowderCharge.Spec(6);
        Solver fine = new(stepSeconds: 0.02);

        double coarseRange = Shared.Fly(ShellCatalog.Reference, spec, 30, 0, Conditions.Calm).RangeKilometres;
        double fineRange = fine.Fly(ShellCatalog.Reference, spec, 30, 0, Conditions.Calm).RangeKilometres;

        Assert.True(Math.Abs(coarseRange - fineRange) < 0.005);
    }

    [Theory]
    [MemberData(nameof(Charges))]
    public void Maximum_range_takes_as_long_as_in_the_base_game(int charge)
    {
        ChargeSpec spec = PowderCharge.Spec(charge);

        Solution? solution = Shared.Solve(ShellCatalog.Reference, spec, spec.MaximumRangeKilometres, 0, Conditions.Calm);

        Assert.NotNull(solution);
        double gameSeconds = spec.MaximumRangeKilometres / spec.GameSpeedKilometresPerSecond;
        Assert.Equal(gameSeconds, solution.TimeSeconds, 2);
    }

    [Fact]
    public void Real_flight_time_is_longer_than_the_game_for_a_long_shot()
    {
        ChargeSpec spec = PowderCharge.Spec(6);
        Solver real = new(realFlightTime: true);

        double seconds = real.Fly(ShellCatalog.Reference, spec, 30, 0, Conditions.Calm).TimeSeconds;

        Assert.True(seconds > 30 / spec.GameSpeedKilometresPerSecond);
    }

    [Theory]
    [InlineData(0.0)]
    [InlineData(36.0)]
    [InlineData(45.0)]
    [InlineData(double.NaN)]
    public void Impossible_ranges_have_no_solution(double range)
    {
        ChargeSpec spec = PowderCharge.Spec(6);

        Assert.Null(Shared.Solve(ShellCatalog.Reference, spec, range, 0, Conditions.Calm));
    }

    [Fact]
    public void A_flat_gun_lands_at_its_feet()
    {
        Impact impact = Shared.Fly(ShellCatalog.Reference, PowderCharge.Spec(3), 0, 90, Conditions.Calm);

        Assert.Equal(0, impact.RangeKilometres);
        Assert.Equal(0, impact.DriftDegrees);
    }
}
