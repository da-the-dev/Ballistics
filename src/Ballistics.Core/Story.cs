namespace Ballistics.Core;

public enum ComputerState
{
    Working,

    /// <summary>Under a blanket, not yet delivered.</summary>
    Covered,

    /// <summary>Wrecked in The Gorge and not repaired since.</summary>
    Broken,
}

/// <summary>What story mode does in one mission.</summary>
/// <param name="Orders">Lines for High Command to add to its orders.</param>
public sealed record StoryMission(ComputerState Computer, bool IsCalm, IReadOnlyList<string> Orders)
{
    /// <summary>False until the mission that brings it in, one after the wind.</summary>
    public bool HasEarthRotation { get; init; } = true;

    public bool OffersRepair => Computer == ComputerState.Broken;

    /// <summary>The first mission, which has to show how a gun is laid without the computer.</summary>
    public bool TeachesTheHandMethod => Computer == ComputerState.Covered && IsCalm;
}

/// <summary>
/// The campaign in which the artillery computer has to be earned. Working by hand comes in one idea at a time: the
/// tables and the crank, then the wind, then the turning of the Earth. The computer arrives for the first
/// counter-battery mission,
/// the game wrecks it in The Gorge, and it stays wrecked until the player buys the repair.
/// </summary>
public static class Story
{
    public const string CampaignId = "Base_Campaign";
    public const int RepairCost = 70;

    private const int EarthRotationMission = 3;
    private const int DeliveryMission = 4;
    public const int GorgeMission = 7;

    private static readonly string[] FirstOrders =
    {
        "THE ARTILLERY COMPUTER IS NOT YET RELEASED. LAY ALL GUNS BY HAND.",
        "FIRING TABLES AND CRANK CALCULATOR ARE ON THE GUNNERY DESK.",
    };

    private static readonly string[] DeliveryOrders = { "THE FITTERS HAVE RELEASED YOUR ARTILLERY COMPUTER." };

    private static readonly string[] RepairOrders =
    {
        "YOUR ARTILLERY COMPUTER IS DAMAGED. A REPAIR CARD IS IN REQUISITIONS.",
    };

    private static readonly string[] NoOrders = Array.Empty<string>();

    /// <summary>
    /// The mission, or null outside the story: skirmishes, the other campaigns and the menu play as usual.
    /// </summary>
    /// <param name="missionNumber">The mission's place in the campaign, from 1.</param>
    public static StoryMission? For(string operationId, int missionNumber, bool isRepaired)
    {
        if (operationId != CampaignId || missionNumber < 1)
        {
            return null;
        }

        if (missionNumber < DeliveryMission)
        {
            bool isFirst = missionNumber == 1;
            return new StoryMission(ComputerState.Covered, isFirst, isFirst ? FirstOrders : NoOrders)
            {
                HasEarthRotation = missionNumber >= EarthRotationMission,
            };
        }

        if (missionNumber <= GorgeMission)
        {
            string[] orders = missionNumber == DeliveryMission ? DeliveryOrders : NoOrders;
            return new StoryMission(ComputerState.Working, false, orders);
        }

        return isRepaired
            ? new StoryMission(ComputerState.Working, false, NoOrders)
            : new StoryMission(ComputerState.Broken, false, RepairOrders);
    }
}
