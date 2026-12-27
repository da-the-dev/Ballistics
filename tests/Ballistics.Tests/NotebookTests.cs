using Ballistics.Core;

namespace Ballistics.Tests;

public class NotebookTests
{
    private const int Tabs = 22;
    private static readonly string[] ThreeShells = { "HE", "AP", "WP" };
    private static readonly Solver Shared = new();
    private static readonly Conditions Windy = new(8, 175, 50, true);

    [Fact]
    public void Every_shell_and_charge_has_one_page()
    {
        Notebook book = new(ShellCatalog.All.Select(shell => shell.Id));
        List<NotebookPage> pages = new();
        for (int spread = 0; spread < book.SpreadCount; spread++)
        {
            pages.Add(book.LeftPage(spread));
            pages.Add(book.RightPage(spread));
        }

        Assert.Equal(4 + (ShellCatalog.All.Count * PowderCharge.Highest), pages.Count);
        Assert.Equal(pages.Count, pages.Distinct().Count());
        Assert.True(pages.Take(4).All(page => page.IsNotes));
    }

    [Theory]
    [InlineData(0, 1, true, 1)]
    [InlineData(0, 1, false, 2)]
    [InlineData(2, -1, false, 0)]
    [InlineData(2, -1, true, 1)]
    public void A_blank_spread_of_notes_is_passed_over(int open, int step, bool hasSecondNotes, int expected)
    {
        Notebook book = new(ThreeShells);
        book.GoTo(open);

        Assert.Equal(expected, book.Neighbour(step, hasSecondNotes));
    }

    [Fact]
    public void There_is_no_page_past_a_cover()
    {
        Notebook book = new(ThreeShells);

        Assert.Null(book.Neighbour(-1, true));
    }

    [Fact]
    public void Notes_on_a_day_without_the_Earths_turning_leave_it_out()
    {
        Conditions still = new(8, 175, 50, false);

        Assert.Contains("CORRECTING THE SHOT", NotebookText.Notes(4, BallisticsMode.Full, still), StringComparison.Ordinal);
        Assert.DoesNotContain("Earth", NotebookText.Notes(4, BallisticsMode.Full, still), StringComparison.Ordinal);
        Assert.Contains("Earth", NotebookText.Notes(4, BallisticsMode.Full, Windy), StringComparison.Ordinal);
    }

    [Fact]
    public void A_tab_opens_the_shells_first_page()
    {
        Notebook book = new(ThreeShells);

        book.GoTo(Notebook.SpreadOfTab(2));

        Assert.Equal(new NotebookPage("HE", 1), book.LeftPage(book.Spread));
        Assert.Equal(new NotebookPage("HE", 2), book.RightPage(book.Spread));
        Assert.Equal(2, Notebook.TabOfSpread(book.Spread));
        Assert.Equal("HE", book.Tabs[2]);
    }

    [Theory]
    [InlineData(-1, 0)]
    [InlineData(99, 10)]
    public void The_book_stops_at_its_covers(int wanted, int expected)
    {
        Notebook book = new(ThreeShells);

        book.GoTo(wanted);

        Assert.Equal(expected, book.Spread);
    }

    [Theory]
    [InlineData(0.1, 0.0, NotebookSpot.RightPage)]
    [InlineData(-0.1, 0.0, NotebookSpot.LeftPage)]
    [InlineData(0.1, 0.2, NotebookSpot.Outside)]
    [InlineData(0.3, 0.0, NotebookSpot.Outside)]
    public void The_cursor_finds_the_pages(double x, double y, NotebookSpot expected)
    {
        Assert.Equal(expected, NotebookLayout.HitOpenBook(x, y, Tabs, 0).Spot);
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(10, 0)]
    [InlineData(20, 5)]
    [InlineData(3, 5)]
    public void Tabs_are_found_on_the_side_they_lie_on(int tab, int tabsOnLeft)
    {
        double x = NotebookLayout.PageWidth + 0.01;
        double y = NotebookLayout.TabY(tab, Tabs);
        double side = tab < tabsOnLeft ? -1 : 1;

        Assert.Equal(new NotebookHit(NotebookSpot.Tab, tab), NotebookLayout.HitOpenBook(side * x, y, Tabs, tabsOnLeft));
        Assert.NotEqual(NotebookSpot.Tab, NotebookLayout.HitOpenBook(-side * x, y, Tabs, tabsOnLeft).Spot);
    }

    [Fact]
    public void A_dragged_page_follows_the_cursor()
    {
        Assert.Equal(0, NotebookLayout.DraggedPageAngle(1), 6);
        Assert.Equal(90, NotebookLayout.DraggedPageAngle(0), 6);
        Assert.Equal(180, NotebookLayout.DraggedPageAngle(-1), 6);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(6)]
    public void Tables_fit_the_page(int charge)
    {
        IReadOnlyList<FiringTableRow> rows = FiringTable.Build(Shared, ShellCatalog.Reference, PowderCharge.Spec(charge));
        string page = NotebookText.Table("HE", charge, rows, withWind: true);
        string[] lines = page.Split('\n');

        Assert.Equal(rows.Count + 4, lines.Length);
        Assert.Single(lines.Skip(2).Select(line => line.Length).Distinct());
        Assert.DoesNotContain("-", page, StringComparison.Ordinal);
        Assert.True(NotebookLayout.LinePitch(page) * lines.Length < NotebookLayout.PageHeight);
        Assert.True(NotebookLayout.LetterSize(page) < NotebookLayout.LinePitch(page));
        Assert.DoesNotContain("CROSS", NotebookText.Table("HE", charge, rows, withWind: false), StringComparison.Ordinal);
    }

    [Fact]
    public void Notes_follow_the_mode_and_the_wind()
    {
        Assert.Contains("8 M/S FROM 175", NotebookText.Notes(1, BallisticsMode.Full, Windy), StringComparison.Ordinal);
        Assert.Contains("0.1 deg left", NotebookText.Notes(4, BallisticsMode.Full, Windy), StringComparison.Ordinal);
        Assert.StartsWith("NO WIND", NotebookText.Notes(2, BallisticsMode.Arc, Conditions.Calm), StringComparison.Ordinal);
        Assert.Contains("12 x KM", NotebookText.Notes(1, BallisticsMode.Standard, Conditions.Calm), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("0", "0.8", "0.0")]
    [InlineData("45", "0.6", "0.6")]
    [InlineData("90", "0.0", "0.8")]
    [InlineData("180", "-0.8", "0.0")]
    public void The_wind_table_does_the_trigonometry(string angle, string head, string cross)
    {
        string page = NotebookText.Notes(3, BallisticsMode.Full, Windy);
        string[] row = page.Split('\n')
            .Select(line => line.Split(' ', StringSplitOptions.RemoveEmptyEntries))
            .Single(cells => cells.Length == 3 && cells[0] == angle);

        Assert.Equal(new[] { angle, head, cross }, row);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    public void Notes_fit_the_page_in_large_print(int number)
    {
        string page = NotebookText.Notes(number, BallisticsMode.Full, Windy);

        Assert.True(NotebookLayout.LinePitch(page) * page.Split('\n').Length < NotebookLayout.PageHeight);
        Assert.True(NotebookLayout.LetterSize(page) > 0.008);
    }

    [Theory]
    [InlineData(99.5, 11.03)]
    [InlineData(250, 14)]
    [InlineData(20, 12)]
    public void Following_the_notes_hits_the_target(double bearing, double range)
    {
        // The same steps the pages ask for, with the exact angle.
        Shell shell = ShellCatalog.Reference;
        ChargeSpec spec = PowderCharge.Spec(3);
        IReadOnlyList<FiringTableRow> rows = FiringTable.Build(Shared, shell, spec);
        FiringTableRow row = rows[(int)Math.Round(range)];
        double fromReader = Bearing.Normalize(Windy.WindFromDegrees - bearing);
        double side = fromReader <= 180 ? 1 : -1;
        double angle = (fromReader <= 180 ? fromReader : 360 - fromReader) * Math.PI / 180;
        double lookUp = range + (row.HeadwindMetres * 0.8 * Math.Cos(angle) / 1000);
        double aim = bearing + (side * row.CrosswindDegrees * 0.8 * Math.Sin(angle)) - 0.1;
        int below = (int)lookUp;
        double part = lookUp - below;
        FiringTableRow above = rows[Math.Min(below + 1, rows.Count - 1)];
        double elevation = (rows[below].ElevationDegrees * (1 - part)) + (above.ElevationDegrees * part);

        Impact impact = Shared.Fly(shell, spec, elevation, aim, Windy);

        Assert.InRange(impact.RangeKilometres, range - 0.1, range + 0.1);
        double missDegrees = Math.IEEERemainder(aim + impact.DriftDegrees - bearing, 360);
        Assert.InRange(missDegrees * Math.PI / 180 * range, -0.02, 0.02);
    }

    [Theory]
    [InlineData(0.002, 0.003, NotebookGesture.Undecided)]
    [InlineData(-0.05, 0.02, NotebookGesture.TurnPage)]
    [InlineData(0.01, -0.04, NotebookGesture.SelectLines)]
    public void The_direction_of_a_drag_decides_what_it_does(double x, double y, NotebookGesture expected)
    {
        Assert.Equal(expected, NotebookLayout.GestureOf(x, y));
    }

    [Fact]
    public void A_copied_row_says_what_it_belongs_to()
    {
        IReadOnlyList<FiringTableRow> rows = FiringTable.Build(Shared, ShellCatalog.Reference, PowderCharge.Spec(3));
        string text = NotebookText.Table("HE", 3, rows, withWind: true);
        int line = NotebookLayout.LineAt(text, NotebookLayout.LineY(text, 15));
        NotebookPage page = new("HE", 3);

        Assert.Equal(15, line);
        Assert.Equal("HE charge 3: 11 km = 18.70°, head 89 m, cross 0.22°", NotebookText.Copy(page, text, line, line));
        Assert.Equal(2, NotebookText.Copy(page, text, line, line + 1).Split('\n').Length);
        Assert.Equal("", NotebookText.Copy(page, text, 0, 3));
        Assert.Equal(
            "HE charge 3: 11 km = 18.70°",
            NotebookText.Copy(page, NotebookText.Table("HE", 3, rows, withWind: false), line, line));
    }

    [Fact]
    public void Only_lines_that_copy_something_are_marked()
    {
        IReadOnlyList<FiringTableRow> rows = FiringTable.Build(Shared, ShellCatalog.Reference, PowderCharge.Spec(3));
        string text = NotebookText.Table("HE", 3, rows, withWind: true);
        NotebookPage page = new("HE", 3);
        int row = NotebookLayout.LineUnder(text, NotebookLayout.LineY(text, 14));

        Assert.Equal(14, row);
        Assert.True(NotebookText.CanCopy(page, text, row));
        Assert.False(NotebookText.CanCopy(page, text, NotebookLayout.LineUnder(text, NotebookLayout.LineY(text, 2))));
        Assert.Equal(-1, NotebookLayout.LineUnder(text, -(NotebookLayout.PageHeight / 2)));
        Assert.Equal(-1, NotebookLayout.LineUnder(text, NotebookLayout.PageHeight / 2));
    }

    [Fact]
    public void Copied_notes_keep_their_words()
    {
        Assert.Equal("one\ntwo", NotebookText.Copy(new NotebookPage(null, 1), "one\n\n  two\nthree", 0, 2));
    }

    [Theory]
    [InlineData(0, "NORTH")]
    [InlineData(175, "SOUTH")]
    [InlineData(300, "NORTHWEST")]
    [InlineData(350, "NORTH")]
    public void Wind_is_named_by_where_it_comes_from(double from, string expected)
    {
        Assert.EndsWith($"({expected})", WeatherReport.WindLine(new Conditions(5, from, 0, false)), StringComparison.Ordinal);
    }

    [Fact]
    public void No_wind_is_calm()
    {
        Assert.Equal("WIND CALM", WeatherReport.WindLine(Conditions.Calm));
    }
}
