using Ballistics.Core;

namespace Ballistics.Tests;

public class DeskTests
{
    [Theory]
    [InlineData(DeskView.Book, 0.3, DeskView.Book)]
    [InlineData(DeskView.Book, 0.05, DeskView.Machine)]
    [InlineData(DeskView.Machine, 0.3, DeskView.Machine)]
    [InlineData(DeskView.Machine, 0.7, DeskView.Book)]
    public void The_cursor_brings_forward_what_it_points_at(DeskView current, double height, DeskView expected)
    {
        Assert.Equal(expected, DeskFocus.Next(current, height, false));
    }

    [Fact]
    public void Nothing_changes_while_the_button_is_down()
    {
        Assert.Equal(DeskView.Machine, DeskFocus.Next(DeskView.Machine, 0.9, true));
    }

    // Takes the cursor this many turns clockwise round a hub at the origin, in eighths.
    private static int Circle(CrankTurn crank, double turns)
    {
        int made = 0;
        for (int step = 1; step <= Math.Abs(turns) * 8; step++)
        {
            double angle = -Math.Sign(turns) * step * Math.PI / 4;
            made += crank.Move(100 * Math.Cos(angle), 100 * Math.Sin(angle));
        }

        return made;
    }

    [Theory]
    [InlineData(1, 1)]
    [InlineData(2.5, 2)]
    [InlineData(-1, -1)]
    [InlineData(0.5, 0)]
    public void A_circle_of_the_cursor_is_a_turn(double turns, int expected)
    {
        Assert.Equal(expected, Circle(new CrankTurn(0, 0, 100, 0), turns));
    }

    [Fact]
    public void Let_go_nearly_round_and_the_turn_is_made()
    {
        CrankTurn crank = new(0, 0, 100, 0);

        Assert.Equal(0, Circle(crank, 0.875));
        Assert.Equal(1, crank.Release());
        Assert.True(crank.HasTurned);
    }

    [Fact]
    public void Movement_at_the_hub_is_ignored()
    {
        CrankTurn crank = new(0, 0, 100, 0);

        crank.Move(1, 1);

        Assert.Equal(0, crank.Turns);
    }
}
