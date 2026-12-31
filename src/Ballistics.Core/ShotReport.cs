using System.Globalization;

namespace Ballistics.Core;

/// <summary>A shell and its charge, with what the solver needs to know about them.</summary>
public sealed record Round(string ShellId, int Charge, Shell Shell, ChargeSpec Spec);

/// <summary>
/// What was written on a fire mission card. A blank field is null. A card from the artillery computer holds what was
/// dialled into it as the measurement.
/// </summary>
public sealed record CardFigures(
    Round Round,
    double? RangeKilometres,
    double? BearingDegrees,
    double ElevationDegrees,
    Polar? Measured,
    bool IsFromComputer);

/// <summary>A shell as it left the gun, and where it came down.</summary>
public sealed record FiredShot(
    Round Round, double ElevationDegrees, double BearingDegrees, Conditions Weather, Polar Landed);

/// <summary>How far off the target, along the line of fire and across it. Positive is long and right.</summary>
public sealed record Miss(double AlongMetres, double AcrossMetres)
{
    public double Metres => Math.Sqrt((AlongMetres * AlongMetres) + (AcrossMetres * AcrossMetres));
}

/// <summary>One step of the working, and how much of the miss it caused.</summary>
/// <param name="IsSlip">False for what the player couldn't have done better: the book's error and the gun's.</param>
public sealed record ReportLine(string Name, string Yours, string Right, Miss Cost, bool IsSlip);

/// <summary>
/// Tells a player where a shot's miss came from. It starts from a perfect shot and changes one figure at a time into
/// the player's, so that each line is judged against the player's own earlier figures and the costs add up to the
/// miss.
/// </summary>
public sealed record ShotReport(Round Card, Miss Total, IReadOnlyList<ReportLine> Lines, bool IsOutOfReach)
{
    /// <summary>Closer than this is on target, and a line that costs less is no slip worth naming.</summary>
    private const double NearMetres = 25;

    private const int NameWidth = 16;
    private const int FigureWidth = 10;

    private static readonly CultureInfo Culture = CultureInfo.InvariantCulture;

    /// <summary>The target the shot was judged against, as the report names it. Empty if it has no name.</summary>
    public string Against { get; init; } = "";

    /// <param name="target">Where the shot was meant to go.</param>
    /// <param name="name">What the game calls what stands there.</param>
    public static ShotReport Write(Solver solver, CardFigures card, FiredShot shot, Polar target, string name = "")
    {
        ArgumentNullException.ThrowIfNull(solver);
        ArgumentNullException.ThrowIfNull(card);
        ArgumentNullException.ThrowIfNull(shot);
        ArgumentNullException.ThrowIfNull(target);
        Walk walk = new(solver, card.Round, shot.Weather, target);
        Polar measured = card.Measured ?? target;
        Solution? fromTarget = walk.Solve(target);
        if (card.Measured != null)
        {
            Polar rangeOnly = new(card.Measured.RangeKilometres, target.BearingDegrees);
            walk.Step(
                card.IsFromComputer ? "Range dialled" : "Map range",
                Range(card.Measured.RangeKilometres),
                Range(target.RangeKilometres),
                walk.Fall(walk.Solve(rangeOnly)));
            walk.Step(
                card.IsFromComputer ? "Bearing dialled" : "Map bearing",
                Degrees(card.Measured.BearingDegrees),
                Degrees(target.BearingDegrees),
                // The computer's card is its own answer to what was dialled, so this step ends on it.
                card.IsFromComputer
                    ? walk.Fall(card.ElevationDegrees, card.BearingDegrees ?? card.Measured.BearingDegrees)
                    : walk.Fall(walk.Solve(card.Measured)));
        }

        double laidFor = card.BearingDegrees ?? shot.BearingDegrees;
        if (!card.IsFromComputer)
        {
            WalkTheBook(walk, solver, card, shot.Weather, measured, laidFor);
        }

        walk.Step("Gun laid", Elevation(shot.ElevationDegrees), Elevation(card.ElevationDegrees),
            walk.Fall(shot.ElevationDegrees, laidFor));
        walk.Step("Turret laid", Degrees(shot.BearingDegrees), Degrees(laidFor),
            walk.Fall(shot.ElevationDegrees, shot.BearingDegrees));
        Impact loaded = solver.Fly(
            shot.Round.Shell, shot.Round.Spec, shot.ElevationDegrees, shot.BearingDegrees, shot.Weather);
        walk.Step("Shell loaded", Name(shot.Round), Name(card.Round), Place(loaded, shot.BearingDegrees));
        walk.Step("The gun's scatter", "", "", shot.Landed, isSlip: false);

        string against = name.Length == 0
            ? ""
            : $"Judged against {name}, {Degrees(target.BearingDegrees)} at {Range(target.RangeKilometres)}.";
        return new ShotReport(card.Round, walk.MissOf(shot.Landed), walk.Lines, fromTarget == null) { Against = against };
    }

    /// <summary>The line that cost the most of those the player could have got right, or null if none did.</summary>
    public ReportLine? Worst =>
        Lines.Where(line => line.IsSlip && line.Cost.Metres >= NearMetres).MaxBy(line => line.Cost.Metres);

    /// <summary>The report as it is typed, in columns of a typewriter's letters.</summary>
    public IReadOnlyList<string> Type()
    {
        List<string> page = new()
        {
            "GUNNERY OFFICE to IRON NEST:",
            "",
            $"{Card.ShellId}, charge {Card.Charge}. {Summary(Total)}",
        };
        if (Against.Length > 0)
        {
            page.Add(Against);
        }

        if (IsOutOfReach)
        {
            page.Add($"Charge {Card.Charge} can't reach that target.");
        }

        page.Add("");
        page.Add($"{"",-NameWidth} {"yours",-FigureWidth} {"right",-FigureWidth} cost");
        foreach (ReportLine line in Lines)
        {
            page.Add($"{line.Name,-NameWidth} {line.Yours,-FigureWidth} {line.Right,-FigureWidth} {Cost(line.Cost)}");
        }

        page.Add("");
        ReportLine? worst = Worst;
        page.Add(worst == null
            ? "NOTHING TO FIX. The book and the gun did the rest."
            : $"LOOK FIRST AT: {worst.Name.ToLowerInvariant()}.");
        return page;
    }

    private static void WalkTheBook(
        Walk walk, Solver solver, CardFigures card, Conditions weather, Polar measured, double laidFor)
    {
        IReadOnlyList<FiringTableRow> rows = FiringTable.Build(solver, card.Round.Shell, card.Round.Spec);
        Polar corrected = BookWorking.Correct(rows, measured, weather);
        double? bookElevation = BookWorking.Elevation(rows, corrected.RangeKilometres);
        walk.Step("The book itself", "", "", walk.Fall(bookElevation, corrected.BearingDegrees), isSlip: false);

        double range = card.RangeKilometres ?? corrected.RangeKilometres;
        double? forCard = BookWorking.Elevation(rows, range);
        bool hasMap = card.Measured != null;
        if (hasMap && !weather.IsCalm)
        {
            walk.Step(
                "Wind, range",
                Change(range - measured.RangeKilometres, "0.00", " km"),
                Change(corrected.RangeKilometres - measured.RangeKilometres, "0.00", " km"),
                walk.Fall(forCard, corrected.BearingDegrees));
            walk.Step(
                "Wind, bearing",
                Turn(laidFor - measured.BearingDegrees),
                Turn(corrected.BearingDegrees - measured.BearingDegrees),
                walk.Fall(forCard, laidFor));
        }
        else
        {
            // With no map click, reading the map and allowing for the wind can't be told apart.
            bool isMerged = !hasMap && !weather.IsCalm;
            walk.Step(
                isMerged ? "Map+wind range" : "Card range",
                Range(range),
                Range(corrected.RangeKilometres),
                walk.Fall(forCard, corrected.BearingDegrees));
            walk.Step(
                isMerged ? "Map+wind bearing" : "Card bearing",
                Degrees(laidFor),
                Degrees(corrected.BearingDegrees),
                walk.Fall(forCard, laidFor));
        }

        walk.Step("Elevation sum", Elevation(card.ElevationDegrees), forCard == null ? "-" : Elevation(forCard.Value),
            walk.Fall(card.ElevationDegrees, laidFor));
    }

    private static string Summary(Miss miss)
    {
        if (miss.Metres < NearMetres)
        {
            return "ON TARGET.";
        }

        List<string> parts = new();
        if (Math.Abs(miss.AlongMetres) >= NearMetres)
        {
            parts.Add($"{Metres(miss.AlongMetres)} m {(miss.AlongMetres < 0 ? "SHORT" : "LONG")}");
        }

        if (Math.Abs(miss.AcrossMetres) >= NearMetres)
        {
            parts.Add($"{Metres(miss.AcrossMetres)} m {(miss.AcrossMetres < 0 ? "LEFT" : "RIGHT")}");
        }

        return parts.Count == 0 ? $"Fell {Metres(miss.Metres)} m off." : $"Fell {string.Join(" and ", parts)}.";
    }

    private static string Cost(Miss cost)
    {
        List<string> parts = new();
        if (Math.Round(Math.Abs(cost.AlongMetres) / 5) >= 1)
        {
            parts.Add($"{Metres(cost.AlongMetres)} m {(cost.AlongMetres < 0 ? "short" : "long")}");
        }

        if (Math.Round(Math.Abs(cost.AcrossMetres) / 5) >= 1)
        {
            parts.Add($"{Metres(cost.AcrossMetres)} m {(cost.AcrossMetres < 0 ? "left" : "right")}");
        }

        return parts.Count == 0 ? "none" : string.Join(", ", parts);
    }

    // To the nearest five metres. The solver is not finer than that.
    private static string Metres(double metres) => (Math.Round(Math.Abs(metres) / 5) * 5).ToString("0", Culture);

    private static string Range(double kilometres) => kilometres.ToString("0.00", Culture) + " km";

    private static string Degrees(double degrees) => degrees.ToString("0.0", Culture);

    private static string Elevation(double degrees) => degrees.ToString("0.00", Culture);

    private static string Name(Round round) => $"{round.ShellId}, {round.Charge}";

    private static string Change(double value, string format, string unit)
    {
        string text = Math.Abs(value).ToString(format, Culture);
        double shown = double.Parse(text, Culture);
        return (shown == 0 ? "" : value < 0 ? "-" : "+") + text + unit;
    }

    // A turn between two bearings, the short way round.
    private static string Turn(double degrees)
    {
        double turn = Math.IEEERemainder(degrees, 360);
        double shown = Math.Round(Math.Abs(turn), 1);
        if (shown == 0)
        {
            return "0.0";
        }

        return $"{shown.ToString("0.0", Culture)} {(turn < 0 ? "left" : "right")}";
    }

    private static Polar Place(Impact impact, double aimDegrees) =>
        new(impact.RangeKilometres, Bearing.Normalize(aimDegrees + impact.DriftDegrees));

    /// <summary>The way from the target to the shot, one figure at a time, with the shell on the card.</summary>
    private sealed class Walk
    {
        private readonly Solver _solver;
        private readonly Round _round;
        private readonly Conditions _weather;
        private readonly Polar _target;
        private Miss _last = new(0, 0);

        public Walk(Solver solver, Round round, Conditions weather, Polar target)
        {
            _solver = solver;
            _round = round;
            _weather = weather;
            _target = target;
        }

        public List<ReportLine> Lines { get; } = new();

        public Solution? Solve(Polar place) => _solver.Solve(
            _round.Shell, _round.Spec, place.RangeKilometres, place.BearingDegrees, _weather);

        public Polar? Fall(Solution? solution) =>
            solution == null ? null : Fall(solution.ElevationDegrees, solution.AimBearingDegrees);

        public Polar? Fall(double? elevation, double bearing) =>
            elevation == null ? null : Fall(elevation.Value, bearing);

        public Polar Fall(double elevation, double bearing) =>
            Place(_solver.Fly(_round.Shell, _round.Spec, elevation, bearing, _weather), bearing);

        public Miss MissOf(Polar place)
        {
            double turned = (place.BearingDegrees - _target.BearingDegrees) * Math.PI / 180;
            double along = (place.RangeKilometres * Math.Cos(turned)) - _target.RangeKilometres;
            double across = place.RangeKilometres * Math.Sin(turned);
            return new Miss(along * 1000, across * 1000);
        }

        /// <summary>Adds a line for moving to a new place. Without one, the next step carries its cost.</summary>
        public void Step(string name, string yours, string right, Polar? place, bool isSlip = true)
        {
            if (place == null)
            {
                return;
            }

            Miss miss = MissOf(place);
            Miss cost = new(miss.AlongMetres - _last.AlongMetres, miss.AcrossMetres - _last.AcrossMetres);
            _last = miss;
            Lines.Add(new ReportLine(name, yours, right, cost, isSlip));
        }
    }
}
