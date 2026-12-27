using Ballistics.Core;

namespace Ballistics.Tests;

public class CrankMachineTests
{
    private static void Set(CrankMachine machine, int number)
    {
        for (int index = 0; index < CrankMachine.LeverCount; index++)
        {
            machine.SetLever(index, CrankMachine.Digit(number, index));
        }
    }

    [Fact]
    public void Finds_an_elevation_between_two_rows()
    {
        // AP at 10.15 km: 17.18 at 10 km and 2.28 more at 11 km, so 0.15 of the gap is added.
        CrankMachine machine = new();
        Set(machine, 1718);
        machine.ShiftCarriage(2);
        machine.Crank(1);
        machine.ClearTurns();

        Set(machine, 228);
        machine.ShiftCarriage(-1);
        machine.Crank(1);
        machine.ShiftCarriage(-1);
        for (int turn = 0; turn < 5; turn++)
        {
            machine.Crank(1);
        }

        Assert.Equal(175220, machine.Result);
        Assert.Equal(17.522, machine.Reading, 6);
        Assert.Equal(15, machine.Turns);
    }

    [Fact]
    public void Turning_backwards_takes_away_and_wraps_like_the_machine()
    {
        CrankMachine machine = new();
        Set(machine, 7);

        machine.Crank(-1);

        Assert.Equal(99_999_993, machine.Result);
        Assert.Equal(9999, machine.Turns);
        machine.Crank(1);
        Assert.Equal(0, machine.Result);
        Assert.Equal(0, machine.Turns);
    }

    [Fact]
    public void The_carriage_goes_round_its_four_places()
    {
        CrankMachine machine = new();

        machine.ShiftCarriage(-1);
        Assert.Equal(3, machine.Carriage);
        machine.ShiftCarriage(1);
        Assert.Equal(0, machine.Carriage);
    }

    [Theory]
    [InlineData(-3, 0)]
    [InlineData(4, 4)]
    [InlineData(12, 9)]
    public void A_lever_stops_at_its_ends(int wanted, int set)
    {
        CrankMachine machine = new();

        machine.SetLever(5, wanted);

        Assert.Equal(set, machine.Lever(5));
        Assert.Equal(set * 100_000, machine.Setting);
    }
}
