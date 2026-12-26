using Balistics.Core;

namespace Balistics.Tests;

public class GestureTests
{
    [Fact]
    public void A_swipe_is_one_step_however_long_it_lasts()
    {
        ScrollGate gate = new();

        Assert.True(gate.Starts(10));
        for (double now = 10.016; now < 11; now += 0.016)
        {
            Assert.False(gate.Starts(now));
        }

        Assert.True(gate.Starts(11.3));
    }

    [Theory]
    [InlineData(90, 60, 0.1, 30.0 / 360)]
    [InlineData(60, 90, 0.1, -30.0 / 360)]
    [InlineData(-170, 170, 0.1, 20.0 / 360)]
    public void Clockwise_goes_forwards(double from, double to, double radius, double turns)
    {
        Assert.Equal(turns, CrankGesture.Turns(from, to, radius), 9);
    }

    [Theory]
    [InlineData(0, 150, 0.1)]
    [InlineData(0, -20, 0.005)]
    public void A_wild_jump_or_a_tiny_circle_turns_nothing(double from, double to, double radius)
    {
        Assert.Equal(0, CrankGesture.Turns(from, to, radius));
    }

    [Theory]
    [InlineData(2, 0, 100, 2)]
    [InlineData(2, -160, 100, 0.4)]
    [InlineData(2, 500, 100, 3)]
    [InlineData(1, -500, 100, 0)]
    [InlineData(1, 40, 0, 1)]
    public void A_dragged_carriage_follows_the_cursor_within_its_travel(int start, double moved, double perPlace, double place)
    {
        Assert.Equal(place, CalculatorLayout.DraggedCarriage(start, moved, perPlace), 9);
    }

    [Fact]
    public void The_carriage_stops_at_its_ends_when_put_somewhere()
    {
        CrankMachine machine = new();

        machine.MoveCarriageTo(9);
        Assert.Equal(3, machine.Carriage);
        machine.MoveCarriageTo(-2);
        Assert.Equal(0, machine.Carriage);
    }

    [Fact]
    public void A_pointer_sits_level_with_its_digit()
    {
        for (int digit = 0; digit <= 9; digit++)
        {
            Point3 printed = CalculatorLayout.LeverDigit(0, digit);
            double angle = Math.Atan2(printed.Y - CalculatorLayout.DrumHeight, -printed.Z) * 180 / Math.PI;

            Assert.Equal(CalculatorLayout.LeverAngle(digit), angle, 6);
        }
    }
}
