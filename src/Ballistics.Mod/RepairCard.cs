using Ballistics.Core;
using Il2Cpp;
using Il2CppLocalisation;
using Il2CppSleepyNodes;
using MelonLoader;
using UnityEngine;

namespace Ballistics.Mod;

/// <summary>
/// The punchcard that buys the computer back. It is a copy of one of the game's cards. The mod redeems it itself,
/// because the game's way would record it in medals and statistics, which are saved.
/// </summary>
internal static class RepairCard
{
    public const string Id = "BallisticsRepair";
    private const string CopiedCard = "PowderCharges";

    private static PunchcardDefinitionV2? _definition;

    public static bool IsOurs(PunchcardRuntime card) =>
        card != null && card.CurrentDefinition != null && card.CurrentDefinition.ID == Id;

    /// <summary>Call about once a second. Puts the card in the deck while it is on offer, and takes it out after.</summary>
    public static void Update(bool isOffered)
    {
        RequisitionConsoleManager console = RequisitionConsoleManager.Instance;
        if (console == null || !console.initialized || console.AllDefinitions == null)
        {
            return;
        }

        List<PunchcardRuntime> ours = console.GetAllCards().Where(IsOurs).ToList();
        RequisitionSlot slot = console.RequisitionSlot;
        if (slot != null && IsOurs(slot.CurrentCard))
        {
            ours.Add(slot.CurrentCard);
        }

        if (!isOffered)
        {
            foreach (PunchcardRuntime card in ours)
            {
                Remove(slot, card);
            }

            return;
        }

        PunchcardDefinitionV2? definition = Definition(console);
        if (ours.Count > 0 || definition == null)
        {
            return;
        }

        Il2CppSystem.Collections.Generic.List<PunchcardDefinitionV2> cards = new();
        cards.Add(definition);
        console.AddNewCardsToDeck(cards);
    }

    /// <summary>Runs instead of the game's redemption. False if the card isn't ours.</summary>
    public static bool TryRedeem(RequisitionSlot slot, PunchcardRuntime card)
    {
        if (!IsOurs(card))
        {
            return false;
        }

        MissionStatsTracker stats = MissionStatsTracker.Instance;
        bool isPaid = stats != null && stats.SpendPoints(card.CurrentDefinition.Cost);
        slot.FireRequisitionTrigger(isPaid);
        if (isPaid && GameState.StoryRepaired != null)
        {
            GameState.StoryRepaired.Value = true;
            MelonPreferences.Save();
            Remove(slot, card);
            Melon<BallisticsMelon>.Logger.Msg("The artillery computer is repaired.");
        }

        return true;
    }

    private static void Remove(RequisitionSlot? slot, PunchcardRuntime card)
    {
        if (slot != null && slot.CurrentCard == card)
        {
            slot.ClearSlot();
        }

        UnityEngine.Object.Destroy(card.gameObject);
    }

    private static PunchcardDefinitionV2? Definition(RequisitionConsoleManager console)
    {
        if (_definition != null)
        {
            return _definition;
        }

        if (!console.AllDefinitions.ContainsKey(CopiedCard))
        {
            return null;
        }

        PunchcardDefinitionV2 card = UnityEngine.Object.Instantiate(console.AllDefinitions[CopiedCard]);
        card.name = "Punchcard_BallisticsRepair";
        card.ID = Id;
        card.Cost = Story.RepairCost;
        card.MaxUses = 1;
        card.Title = new TextIdentifier { Key = "", Raw = "Computer repair" };
        card.Description = new TextIdentifier { Key = "", Raw = "Fitters repair the artillery computer." };
        // The copied card's graph hands out powder. Ours never runs, and gets an empty one in case it does.
        card.Graph = ScriptableObject.CreateInstance<PunchcardGraph>();
        card.hideFlags = HideFlags.DontUnloadUnusedAsset;
        _definition = card;
        return card;
    }
}
