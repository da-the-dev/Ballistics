using Ballistics.Core;

namespace Ballistics.Tests;

public class LayoutTests
{
    // From a lever's pointer to the right edge of its digit, measured from the middle of the digit.
    private static readonly double[] AcrossAColumn = { -0.019, -0.012, -0.005, 0, 0.004 };

    // Roughly where the eye is when the machine is held: in front and a little above.
    private static readonly Point3 Eye = new(-0.04, 0.33, -0.40);

    private static CalculatorHit Aim(Point3 target, int carriage = 0)
    {
        Point3 direction = new(target.X - Eye.X, target.Y - Eye.Y, target.Z - Eye.Z);
        return CalculatorLayout.Hit(Eye, direction, carriage);
    }

    [Fact]
    public void Every_printed_digit_belongs_to_its_lever()
    {
        for (int lever = 0; lever < CrankMachine.LeverCount; lever++)
        {
            for (int digit = 0; digit <= 9; digit++)
            {
                Assert.Equal(new CalculatorHit(CalculatorControl.Lever, lever), Aim(CalculatorLayout.LeverDigit(lever, digit)));
            }
        }
    }

    // Seen from where the game holds it, off to the left, which is where clicks used to land on the next lever.
    [Fact]
    public void A_pointer_and_its_digit_belong_to_their_lever()
    {
        Point3 eye = new(-0.025, 0.264, -0.307);
        for (int lever = 0; lever < CrankMachine.LeverCount; lever++)
        {
            for (int digit = 0; digit <= 9; digit++)
            {
                Point3 printed = CalculatorLayout.LeverDigit(lever, digit);
                foreach (double across in AcrossAColumn)
                {
                    Point3 target = printed with { X = printed.X + across };
                    Point3 direction = new(target.X - eye.X, target.Y - eye.Y, target.Z - eye.Z);

                    CalculatorHit hit = CalculatorLayout.Hit(eye, direction, 2);

                    Assert.Equal(new CalculatorHit(CalculatorControl.Lever, lever), hit);
                }
            }
        }
    }

    [Theory]
    [InlineData(CalculatorControl.Crank)]
    [InlineData(CalculatorControl.ShiftKey)]
    [InlineData(CalculatorControl.ClearTurns)]
    [InlineData(CalculatorControl.ClearResult)]
    [InlineData(CalculatorControl.ResultWindow)]
    public void Every_control_is_found_wherever_the_carriage_is(CalculatorControl control)
    {
        for (int carriage = 0; carriage < CrankMachine.CarriagePlaces; carriage++)
        {
            Assert.Equal(control, Aim(CalculatorLayout.ControlPoint(control, carriage), carriage).Control);
        }
    }

    [Fact]
    public void The_machine_is_told_apart_from_the_room()
    {
        Assert.Equal(CalculatorControl.Body, Aim(new Point3(-0.1, 0.11, -0.06)).Control);
        Assert.Equal(CalculatorControl.None, Aim(new Point3(-0.5, 0.1, -0.06)).Control);
    }

    [Fact]
    public void Card_wheels_are_found_and_the_rest_is_card()
    {
        for (int wheel = 0; wheel < HandCard.WheelCount; wheel++)
        {
            Assert.Equal(
                new CardHit(CardSpot.RangeWheel, wheel),
                CardLayout.Hit(CardLayout.RangeWheelX(wheel), CardLayout.RangeWheelY));
            Assert.Equal(
                new CardHit(CardSpot.BearingWheel, wheel),
                CardLayout.Hit(CardLayout.BearingWheelX(wheel), CardLayout.BearingWheelY));
        }

        Assert.Equal(CardSpot.Card, CardLayout.Hit(0, CardLayout.Y(112)).Spot);
        Assert.Equal(CardSpot.Outside, CardLayout.Hit(0.2, 0).Spot);
    }

    [Theory]
    [InlineData(SheetField.Head)]
    [InlineData(SheetField.Range)]
    [InlineData(SheetField.Cross)]
    [InlineData(SheetField.Bearing)]
    public void A_line_of_the_worksheet_is_found_beside_its_wheels(SheetField field)
    {
        CardHit hit = CardLayout.Hit(CardLayout.X(100), CardLayout.LineY(field));

        Assert.Equal(new CardHit(CardSpot.Field, -1, field), hit);
    }
}
