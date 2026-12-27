using Ballistics.Core;

namespace Ballistics.Tests;

public class StoryTests
{
    [Theory]
    [InlineData(1, ComputerState.Covered, true, 2)]
    [InlineData(2, ComputerState.Covered, false, 0)]
    [InlineData(3, ComputerState.Covered, false, 0)]
    [InlineData(4, ComputerState.Working, false, 1)]
    [InlineData(5, ComputerState.Working, false, 0)]
    [InlineData(7, ComputerState.Working, false, 0)]
    [InlineData(8, ComputerState.Broken, false, 1)]
    [InlineData(15, ComputerState.Broken, false, 1)]
    public void Each_mission_of_the_campaign_has_its_state(int number, ComputerState computer, bool isCalm, int orders)
    {
        StoryMission? mission = Story.For(Story.CampaignId, number, isRepaired: false);

        Assert.NotNull(mission);
        Assert.Equal(computer, mission.Computer);
        Assert.Equal(isCalm, mission.IsCalm);
        Assert.Equal(orders, mission.Orders.Count);
        Assert.Equal(computer == ComputerState.Broken, mission.OffersRepair);
        Assert.Equal(number == 1, mission.TeachesTheHandMethod);
    }

    [Theory]
    [InlineData(2, false)]
    [InlineData(3, true)]
    [InlineData(5, true)]
    [InlineData(9, true)]
    public void The_turning_of_the_Earth_comes_in_after_the_wind(int number, bool isThere)
    {
        Assert.Equal(isThere, Story.For(Story.CampaignId, number, isRepaired: false)?.HasEarthRotation);
    }

    [Fact]
    public void A_paid_repair_fixes_the_computer_after_the_gorge()
    {
        StoryMission? mission = Story.For(Story.CampaignId, 9, isRepaired: true);

        Assert.NotNull(mission);
        Assert.Equal(ComputerState.Working, mission.Computer);
        Assert.False(mission.OffersRepair);
        Assert.Empty(mission.Orders);
    }

    [Fact]
    public void A_repair_does_not_deliver_the_computer_early()
    {
        Assert.Equal(ComputerState.Covered, Story.For(Story.CampaignId, 2, isRepaired: true)?.Computer);
    }

    [Theory]
    [InlineData("Skirmish", 1)]
    [InlineData("Tutorial", 2)]
    [InlineData("", 0)]
    [InlineData(Story.CampaignId, 0)]
    public void Other_games_are_left_alone(string operation, int number)
    {
        Assert.Null(Story.For(operation, number, isRepaired: false));
    }
}
