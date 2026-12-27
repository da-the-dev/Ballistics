using System.Globalization;
using Ballistics.Core;
using Il2Cpp;
using UnityEngine;

namespace Ballistics.Mod;

/// <summary>Turns the hand-written card into one of the game's fire mission cards, out of its own printer.</summary>
internal static class CardPrinter
{
    /// <summary>Returns the new card, or null if the printer isn't there.</summary>
    public static FireMissionCard? Print(HandCard card)
    {
        FireMissionCardPrinter printer = UnityEngine.Object.FindFirstObjectByType<FireMissionCardPrinter>();
        if (printer == null || printer.fireMissionCardPrefab == null || printer.spawnPoint == null ||
            card.ShellId == null || card.Charge == null || card.Elevation == null)
        {
            return null;
        }

        // The same steps the printer takes when the computer has an answer, with the player's numbers.
        GameObject instance = UnityEngine.Object.Instantiate(printer.fireMissionCardPrefab, printer.spawnParent, false);
        instance.transform.SetPositionAndRotation(printer.spawnPoint.position, printer.spawnPoint.rotation);
        FireMissionCard paper = instance.GetComponentInChildren<FireMissionCard>(true);
        if (paper == null)
        {
            UnityEngine.Object.Destroy(instance);
            return null;
        }

        MissionSaveManager.PrepareFireMissionCardIdentity(paper);
        printer.spawnedCardInstances?.Add(instance);

        double? range = card.RangeKilometres ?? card.RowKilometres;
        paper.Apply(
            Text(range, printer.distanceFormat, printer.distanceSuffix),
            Text(card.BearingDegrees, printer.bearingFormat, printer.bearingSuffix),
            Text(card.Elevation, printer.elevationFormat, printer.elevationSuffix),
            card.ChargeText,
            card.ShellId,
            printer.ResolveGunSelectionForPrint());
        paper.ApplyTimeToTarget(printer.notAvailableText);
        printer.ApplyTargetTextureToCard(paper);
        printer.ApplyPowderChargeTextureToCard(paper, card.Charge.Value);
        if (ShotLog.TryReadRound(printer, card.ShellId, card.Charge.Value, out Round? round))
        {
            ShotLog.Remember(paper, card.Figures(round!)!);
        }

        return paper;
    }

    private static string Text(double? value, string format, string suffix)
    {
        return value == null ? "" : value.Value.ToString(format, CultureInfo.CurrentCulture) + suffix;
    }
}
