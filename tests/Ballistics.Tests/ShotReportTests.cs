using Ballistics.Core;

namespace Ballistics.Tests;

public class ShotReportTests
{
    private const int Charge = 2;

    private static readonly Solver Solver = new();
    private static readonly Round He = MakeRound("HE", Charge);
    private static readonly IReadOnlyList<FiringTableRow> Rows = FiringTable.Build(Solver, He.Shell, He.Spec);
    private static readonly Polar Target = new(7.4, 214);
    private static readonly Conditions Wind = new(8, 300, 50, true);

    private static Round MakeRound(string shellId, int charge) =>
        new(shellId, charge, ShellCatalog.Find(shellId).WithAirEffect(Shell.NormalAirEffect), PowderCharge.Spec(charge));

    // A card worked by the book without a slip, for a map reading of this place.
    private static CardFigures Card(Polar measured, Conditions weather)
    {
        Polar corrected = BookWorking.Correct(Rows, measured, weather);
        double range = Math.Round(corrected.RangeKilometres, 2);
        double bearing = Math.Round(corrected.BearingDegrees, 1);
        double elevation = BookWorking.Elevation(Rows, range)!.Value;
        return new CardFigures(He, range, bearing, elevation, measured, IsFromComputer: false);
    }

    // The gun laid as the card says, with no scatter unless some is given.
    private static FiredShot Fire(
        CardFigures card, Conditions weather, double? elevation = null, double? bearing = null, Round? round = null,
        double scatterKilometres = 0)
    {
        Round loaded = round ?? card.Round;
        double laid = elevation ?? card.ElevationDegrees;
        double aim = bearing ?? card.BearingDegrees!.Value;
        Impact impact = Solver.Fly(loaded.Shell, loaded.Spec, laid, aim, weather);
        Polar landed = new(
            impact.RangeKilometres + scatterKilometres, Bearing.Normalize(aim + impact.DriftDegrees));
        return new FiredShot(loaded, laid, aim, weather, landed);
    }

    private static ShotReport Write(CardFigures card, FiredShot shot) => ShotReport.Write(Solver, card, shot, Target);

    private static ReportLine Line(ShotReport report, string name) => report.Lines.Single(line => line.Name == name);

    private static void CostsAddUpToTheMiss(ShotReport report)
    {
        Assert.Equal(report.Total.AlongMetres, report.Lines.Sum(line => line.Cost.AlongMetres), 3);
        Assert.Equal(report.Total.AcrossMetres, report.Lines.Sum(line => line.Cost.AcrossMetres), 3);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void A_shot_worked_without_a_slip_has_nothing_to_fix(bool windy)
    {
        Conditions weather = windy ? Wind : Conditions.Calm;
        CardFigures card = Card(Target, weather);

        ShotReport report = Write(card, Fire(card, weather));

        Assert.Null(report.Worst);
        // The book's own working lands close to the target.
        Assert.True(report.Total.Metres < 60, $"missed by {report.Total.Metres:0} m");
        Assert.Equal("NOTHING TO FIX. The book and the gun did the rest.", report.Type()[^1]);
        CostsAddUpToTheMiss(report);
    }

    [Fact]
    public void A_misread_map_costs_about_what_it_was_misread_by()
    {
        CardFigures card = Card(new Polar(Target.RangeKilometres - 0.2, Target.BearingDegrees), Wind);

        ShotReport report = Write(card, Fire(card, Wind));

        Assert.Equal("Map range", report.Worst!.Name);
        Assert.InRange(Line(report, "Map range").Cost.AlongMetres, -230, -170);
        Assert.Equal("7.20 km", Line(report, "Map range").Yours);
        Assert.Equal("7.40 km", Line(report, "Map range").Right);
        CostsAddUpToTheMiss(report);
    }

    [Fact]
    public void A_wrong_bearing_off_the_map_is_a_miss_to_the_side()
    {
        CardFigures card = Card(new Polar(Target.RangeKilometres, Target.BearingDegrees + 2), Wind);

        ShotReport report = Write(card, Fire(card, Wind));

        Assert.Equal("Map bearing", report.Worst!.Name);
        // Two degrees at 7.4 km is 258 m.
        Assert.InRange(report.Worst.Cost.AcrossMetres, 230, 290);
        CostsAddUpToTheMiss(report);
    }

    [Fact]
    public void Leaving_the_wind_out_is_named()
    {
        // A gale from the side, so that the slip is worth naming.
        Conditions gale = new(40, 304, 50, false);
        // The card carries the map's own figures, and the elevation is worked right for them.
        double elevation = BookWorking.Elevation(Rows, Target.RangeKilometres)!.Value;
        CardFigures card = new(He, Target.RangeKilometres, Target.BearingDegrees, elevation, Target, false);

        ShotReport report = Write(card, Fire(card, gale));

        Assert.Equal("Wind, bearing", report.Worst!.Name);
        Assert.Equal("0.00 km", Line(report, "Wind, range").Yours);
        Assert.Equal("0.0", Line(report, "Wind, bearing").Yours);
        Assert.EndsWith("right", Line(report, "Wind, bearing").Right, StringComparison.Ordinal);
        CostsAddUpToTheMiss(report);
    }

    [Fact]
    public void A_slip_in_the_elevation_sum_is_named_and_leaves_the_other_lines_alone()
    {
        CardFigures right = Card(Target, Wind);
        CardFigures card = right with { ElevationDegrees = right.ElevationDegrees - 1.4 };

        ShotReport report = Write(card, Fire(card, Wind));

        Assert.Equal("Elevation sum", report.Worst!.Name);
        Assert.True(report.Worst.Cost.AlongMetres < -150);
        Assert.True(Line(report, "Gun laid").Cost.Metres < 1);
        Assert.True(Line(report, "Wind, range").Cost.Metres < 25);
        Assert.Contains("SHORT", report.Type()[2], StringComparison.Ordinal);
        CostsAddUpToTheMiss(report);
    }

    [Fact]
    public void Two_slips_are_each_charged_their_own()
    {
        CardFigures right = Card(new Polar(Target.RangeKilometres + 0.1, Target.BearingDegrees), Wind);
        CardFigures card = right with { ElevationDegrees = right.ElevationDegrees + 1.5 };

        ShotReport report = Write(card, Fire(card, Wind));

        Assert.InRange(Line(report, "Map range").Cost.AlongMetres, 70, 130);
        Assert.True(Line(report, "Elevation sum").Cost.AlongMetres > 150);
        Assert.Equal("Elevation sum", report.Worst!.Name);
        CostsAddUpToTheMiss(report);
    }

    [Fact]
    public void A_gun_laid_off_the_card_is_named()
    {
        CardFigures card = Card(Target, Wind);
        FiredShot shot = Fire(
            card, Wind, elevation: card.ElevationDegrees + 1, bearing: card.BearingDegrees!.Value - 3);

        ShotReport report = Write(card, shot);

        Assert.True(Line(report, "Gun laid").Cost.AlongMetres > 100);
        Assert.True(Line(report, "Turret laid").Cost.AcrossMetres < -300);
        Assert.Equal("Turret laid", report.Worst!.Name);
        CostsAddUpToTheMiss(report);
    }

    [Fact]
    public void The_wrong_shell_is_named()
    {
        CardFigures card = Card(Target, Wind);

        ShotReport report = Write(card, Fire(card, Wind, round: MakeRound("AP", Charge)));

        Assert.Equal("Shell loaded", report.Worst!.Name);
        Assert.Equal("AP, 2", report.Worst.Yours);
        Assert.Equal("HE, 2", report.Worst.Right);
        CostsAddUpToTheMiss(report);
    }

    [Fact]
    public void The_guns_scatter_is_not_the_players_slip()
    {
        CardFigures card = Card(Target, Wind);

        ShotReport report = Write(card, Fire(card, Wind, scatterKilometres: 0.3));

        Assert.Equal(300, Line(report, "The gun's scatter").Cost.AlongMetres, 0);
        Assert.Null(report.Worst);
        CostsAddUpToTheMiss(report);
    }

    [Fact]
    public void Without_a_map_click_the_map_and_the_wind_share_their_lines()
    {
        CardFigures card = Card(Target, Wind) with { Measured = null };

        ShotReport report = Write(card, Fire(card, Wind));

        Assert.DoesNotContain(report.Lines, line => line.Name.StartsWith("Map ", StringComparison.Ordinal));
        Assert.True(Line(report, "Map+wind range").Cost.Metres < 25);
        CostsAddUpToTheMiss(report);
    }

    [Fact]
    public void A_computers_card_is_judged_on_what_was_dialled()
    {
        Polar dialled = new(Target.RangeKilometres - 0.3, Target.BearingDegrees);
        Solution solution = Solver.Solve(
            He.Shell, He.Spec, dialled.RangeKilometres, dialled.BearingDegrees, Wind)!;
        CardFigures card = new(
            He, dialled.RangeKilometres, solution.AimBearingDegrees, solution.ElevationDegrees, dialled, true);

        ShotReport report = Write(card, Fire(card, Wind));

        Assert.Equal("Range dialled", report.Worst!.Name);
        Assert.DoesNotContain(report.Lines, line => line.Name is "Elevation sum" or "The book itself");
        CostsAddUpToTheMiss(report);
    }

    [Fact]
    public void A_target_past_the_charges_reach_is_said_so()
    {
        Polar far = new(14, 214);
        CardFigures card = Card(Target, Wind);

        ShotReport report = ShotReport.Write(Solver, card, Fire(card, Wind), far);

        Assert.True(report.IsOutOfReach);
        Assert.Contains("Charge 2 can't reach that target.", report.Type());
        CostsAddUpToTheMiss(report);
    }

    [Fact]
    public void The_typed_report_fits_the_printers_paper()
    {
        CardFigures card = Card(new Polar(Target.RangeKilometres - 0.5, Target.BearingDegrees + 4), Wind);
        FiredShot shot = Fire(
            card, Wind, elevation: card.ElevationDegrees + 3, round: MakeRound("AP", Charge), scatterKilometres: 0.4);

        IReadOnlyList<string> page = Write(card, shot).Type();

        // The game's own orders run to 63 letters a line.
        Assert.All(page, line => Assert.True(line.Length <= 63, $"{line.Length}: {line}"));
    }

    [Fact]
    public void The_books_wind_working_lands_near_the_solvers()
    {
        foreach (double bearing in new double[] { 0, 60, 135, 214, 300 })
        {
            Polar measured = new(7.4, bearing);
            Polar corrected = BookWorking.Correct(Rows, measured, Wind);
            Solution solution = Solver.Solve(He.Shell, He.Spec, 7.4, bearing, Wind)!;

            double turn = Math.IEEERemainder(corrected.BearingDegrees - solution.AimBearingDegrees, 360);
            Assert.True(Math.Abs(turn) < 0.3, $"{turn:0.00} deg at {bearing}");
            Impact impact = Solver.Fly(
                He.Shell, He.Spec, BookWorking.Elevation(Rows, corrected.RangeKilometres)!.Value,
                corrected.BearingDegrees, Wind);
            Assert.InRange(impact.RangeKilometres, 7.35, 7.45);
        }
    }

    [Fact]
    public void The_map_reading_stays_on_the_card_when_a_wheel_is_turned()
    {
        HandCard card = new();
        card.Measure(new MapMeasurement(214, 7.4));

        card.Write(SheetField.Range, Math.Round(card.RangeKilometres!.Value + 0.05, 2));

        Assert.Equal(new Polar(7.4, 214), card.Measured);
        Assert.Equal(7.45, card.RangeKilometres);
        card.Clear();
        Assert.Null(card.Measured);
    }
}
