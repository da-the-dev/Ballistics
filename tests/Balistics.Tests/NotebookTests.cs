using Balistics.Core;

namespace Balistics.Tests;

public class NotebookTests
{
    private const int Tabs = 21;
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

        Assert.Equal(2 + (ShellCatalog.All.Count * PowderCharge.Highest), pages.Count);
        Assert.Equal(pages.Count, pages.Distinct().Count());
        Assert.Equal(NotebookPage.HowToAim, pages[0]);
    }

    [Fact]
    public void A_tab_opens_the_shells_first_page()
    {
        Notebook book = new(ThreeShells);

        book.GoTo(Notebook.SpreadOfShell(1));

        Assert.Equal(new NotebookPage("HE", 1), book.LeftPage(book.Spread));
        Assert.Equal(new NotebookPage("HE", 2), book.RightPage(book.Spread));
        Assert.Equal(1, Notebook.ShellOnSpread(book.Spread));
    }

    [Theory]
    [InlineData(-1, 0)]
    [InlineData(99, 9)]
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
        Assert.Contains("8 M/S FROM 175", NotebookText.HowToAim(BallisticsMode.Full, Windy), StringComparison.Ordinal);
        Assert.Contains("8/10", NotebookText.HowToCorrect(BallisticsMode.Full, Windy), StringComparison.Ordinal);
        Assert.StartsWith("NO WIND", NotebookText.HowToCorrect(BallisticsMode.Arc, Conditions.Calm), StringComparison.Ordinal);
        Assert.Contains("12 x KM", NotebookText.HowToAim(BallisticsMode.Standard, Conditions.Calm), StringComparison.Ordinal);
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
