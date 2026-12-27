using Ballistics.Core;

namespace Ballistics.Tests;

public class WeatherReportTests
{
    private const string Letterhead = "<i><b><smallcaps>High Command</smallcaps> to <smallcaps>Iron Nest:</smallcaps></b></i>";
    private const string SignOff = "<i><b><smallcaps>Glory to Castile! ! !</smallcaps></b></i>";
    private const string Wind = "WIND CALM";
    private static readonly string[] OtherMessage = { "Target destroyed." };
    private static readonly string[] ReportedAlready = { Letterhead, Wind };

    private static readonly string[] OnlyWind = { Wind };
    private static readonly string[] TwoLines = { "ONE", "TWO" };

    [Fact]
    public void The_wind_goes_between_the_spotters_and_the_sign_off()
    {
        string[] orders = { Letterhead, ".", "Spotter#3 - E8 2:2", ".", SignOff, "  - - -" };

        IReadOnlyList<string>? changed = WeatherReport.AddToOrders(orders, OnlyWind);

        Assert.Equal(new[] { Letterhead, ".", "Spotter#3 - E8 2:2", ".", Wind, ".", SignOff, "  - - -" }, changed);
    }

    [Fact]
    public void A_message_in_one_piece_works_too()
    {
        IReadOnlyList<string>? changed = WeatherReport.AddToOrders(new[] { $"{Letterhead}\nFire.\n.\n{SignOff}" }, OnlyWind);

        Assert.Equal(new[] { Letterhead, "Fire.", ".", Wind, ".", SignOff }, changed);
    }

    [Fact]
    public void Without_a_sign_off_it_goes_last()
    {
        List<string> orders = new() { Letterhead, "Fire." };

        IReadOnlyList<string>? changed = WeatherReport.AddToOrders(orders, OnlyWind);

        Assert.NotNull(changed);
        Assert.Equal(Wind, changed[^1]);
        Assert.Equal(orders, changed.Take(2));
    }

    [Fact]
    public void Other_messages_and_reports_are_left_alone()
    {
        Assert.Null(WeatherReport.AddToOrders(OtherMessage, OnlyWind));
        Assert.Null(WeatherReport.AddToOrders(ReportedAlready, OnlyWind));
        Assert.Null(WeatherReport.AddToOrders(Array.Empty<string>(), OnlyWind));
    }

    [Fact]
    public void Several_lines_go_in_together()
    {
        string[] orders = { Letterhead, "Fire.", SignOff };

        IReadOnlyList<string>? changed = WeatherReport.AddToOrders(orders, TwoLines);

        Assert.Equal(new[] { Letterhead, "Fire.", ".", "ONE", "TWO", SignOff }, changed);
        Assert.Null(WeatherReport.AddToOrders(orders, Array.Empty<string>()));
    }
}
