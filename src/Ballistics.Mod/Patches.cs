using System.Globalization;
using Ballistics.Core;
using HarmonyLib;
using Il2Cpp;
using UnityEngine;

namespace Ballistics.Mod;

// Harmony finds these methods by name, and matches parameters such as __result and __instance by name too.
#pragma warning disable CA1707 // Harmony's own parameter names start with underscores.

internal static class Patches
{
    public static readonly Type[] All =
    [
        typeof(GunRangePatch),
        typeof(DesiredRangePatch),
        typeof(ShellSpeedPatch),
        typeof(FireShellPatch),
        typeof(ShellVisualPatch),
        typeof(ImpactMarkerPatch),
        typeof(ComputerPatch),
        typeof(TravelTimePatch),
        typeof(TravelTimeErrorPatch),
        typeof(CardPatch),
        typeof(CardTimePatch),
        typeof(OrdersPatch),
        typeof(StartRunPatch),
        typeof(CompleteRunPatch),
        typeof(SteamScorePatch),
        typeof(RepairRequisitionPatch),
        typeof(CheckpointCardsPatch),
        typeof(CampaignCardsPatch),
    ];
}

/// <summary>Elevation to range. The impact point, marker, stopwatch and gun prediction all come through here.</summary>
[HarmonyPatch(typeof(GunController), nameof(GunController.MapElevationToRange))]
internal static class GunRangePatch
{
    public static void Postfix(GunController __instance, float elevation, ref float __result)
    {
        if (!GameState.Active || __instance.parentTurret == null)
        {
            return;
        }

        Impact? impact = GameState.PredictShot(__instance, elevation, __instance.parentTurret.CurrentAngle);
        if (impact != null)
        {
            __result = (float)impact.RangeKilometres;
        }
    }
}

/// <summary>The game's way back from a range to an elevation, which assumes a straight line.</summary>
[HarmonyPatch(typeof(GunController), nameof(GunController.SetDesiredRange))]
internal static class DesiredRangePatch
{
    public static bool Prefix(GunController __instance, float targetRange)
    {
        ShellBlueprint blueprint = __instance.ChamberedShellBlueprint;
        TurretController turret = __instance.parentTurret;
        if (!GameState.Active || blueprint == null || turret == null ||
            !GameState.TryReadShell(blueprint.shellDefinition, blueprint.currentPowderCharge, out Shell shell, out ChargeSpec spec))
        {
            return true;
        }

        double bearing = GameState.CompassBearing(turret, turret.CurrentAngle);
        Solution? solution = GameState.Solver.Solve(shell, spec, targetRange, bearing, GameState.Conditions);
        if (solution == null)
        {
            return true;
        }

        __instance.SetDesiredElevationInternal((float)solution.ElevationDegrees, GunController.CommandSource.API);
        return false;
    }
}

/// <summary>
/// The game gets every flight time as range divided by shell speed. An arc takes a different time, so report the
/// speed that makes that division come out right.
/// </summary>
[HarmonyPatch(typeof(ShellBlueprint), nameof(ShellBlueprint.GetAdjustedShellSpeed))]
internal static class ShellSpeedPatch
{
    public static void Postfix(ShellBlueprint __instance, ref float __result)
    {
        if (!GameState.Active)
        {
            return;
        }

        foreach (GunController gun in GameState.Guns)
        {
            if (gun == null || gun.parentTurret == null || gun.ChamberedShellBlueprint == null ||
                gun.ChamberedShellBlueprint.Pointer != __instance.Pointer)
            {
                continue;
            }

            Impact? impact = GameState.PredictShot(gun, gun.CurrentElevation, gun.parentTurret.CurrentAngle);
            if (impact != null && impact.TimeSeconds > 0.01)
            {
                __result = (float)(impact.RangeKilometres / impact.TimeSeconds);
            }

            return;
        }
    }
}

[HarmonyPatch(typeof(GunController), nameof(GunController.FireShell))]
internal static class FireShellPatch
{
    /// <summary>How far the shell being fired drifts. FireShell creates the shell before it returns.</summary>
    public static double DriftDegrees { get; private set; }

    public static void Prefix(GunController __instance)
    {
        DriftDegrees = 0;
        if (!GameState.Active || __instance.parentTurret == null)
        {
            return;
        }

        float turretAngle = __instance.parentTurret.CurrentAngle;
        Impact? impact = GameState.PredictShot(__instance, __instance.CurrentElevation, turretAngle);
        if (impact == null)
        {
            return;
        }

        // Wind makes range depend on the bearing, and the game's stored range may be from before the turret turned.
        __instance._CurrentRange_k__BackingField = (float)impact.RangeKilometres;
        DriftDegrees = impact.DriftDegrees;
        ShotLog.Begin(__instance);
        if (GameState.UsedInRun != null)
        {
            GameState.UsedInRun.Value = true;
        }
    }

    public static void Postfix()
    {
        DriftDegrees = 0;
        ShotLog.End();
    }
}

[HarmonyPatch(typeof(ShellVisual), nameof(ShellVisual.Initialize))]
internal static class ShellVisualPatch
{
    public static void Prefix(Vector2 startPos, ref Vector2 targetPos, float travelDuration)
    {
        GameState.LandsAt = Mathf.Max(GameState.LandsAt, Time.time + travelDuration);
        if (FireShellPatch.DriftDegrees != 0)
        {
            targetPos = GameState.ApplyDrift(startPos, targetPos, FireShellPatch.DriftDegrees);
        }

        ShotLog.Lands(startPos, targetPos);
    }
}

/// <summary>The game places its markers along the barrel every frame. Turn them by the drift afterwards.</summary>
[HarmonyPatch(typeof(ImpactMarkerManager), nameof(ImpactMarkerManager.LateUpdate))]
internal static class ImpactMarkerPatch
{
    public static void Postfix(ImpactMarkerManager __instance)
    {
        TurretController turret = __instance.turretController;
        if (!GameState.Active || GameState.Mode != BallisticsMode.Full || turret == null || turret.turretBase == null)
        {
            return;
        }

        Vector2 origin = turret.turretBase.position;
        double total = 0;
        int count = 0;
        foreach (ImpactMarkerManager.MarkerData data in __instance.markerDataList)
        {
            if (data.gun == null)
            {
                continue;
            }

            Impact? impact = GameState.PredictShot(data.gun, turret.DesiredElevation, turret.DesiredRotation);
            if (impact == null)
            {
                continue;
            }

            Turn(data.activeMarkerInstance, origin, impact.DriftDegrees);
            total += impact.DriftDegrees;
            count++;
        }

        if (count > 0)
        {
            Turn(__instance.masterImpactMarkerInstance, origin, total / count);
        }
    }

    private static void Turn(GameObject marker, Vector2 origin, double driftDegrees)
    {
        if (marker == null)
        {
            return;
        }

        Vector3 position = marker.transform.position;
        Vector2 turned = GameState.ApplyDrift(origin, position, driftDegrees);
        marker.transform.position = new Vector3(turned.x, turned.y, position.z);
    }
}

/// <summary>
/// The computer works out elevation inline, as a straight line between its lowest and highest elevation. Setting
/// both to our answer for one button press gets that answer out, with all the game's checks and events intact.
/// </summary>
[HarmonyPatch(typeof(ArtilleryComputer), nameof(ArtilleryComputer.OnCalculateButtonPressed))]
internal static class ComputerPatch
{
    /// <summary>The answer the computer is giving right now, for the card and the flight time. Null otherwise.</summary>
    public static Solution? Current { get; private set; }

    public static FireMissionCardPrinter? Printer { get; private set; }

    /// <summary>The range and bearing dialled for that answer, and the shell and charge.</summary>
    public static (Polar Place, Round Round)? Dialled { get; private set; }

    public static bool Prefix(ArtilleryComputer __instance, out (float Lowest, float Highest)? __state)
    {
        __state = null;
        Current = null;
        // The canvas and the wreckage stop clicks already. This is for anything else that presses the button.
        if (GameState.CurrentStory is { Computer: not ComputerState.Working })
        {
            return false;
        }

        if (!GameState.Active || __instance.rangeDial == null || __instance.powderChargeDial == null ||
            __instance.shellBlueprint == null)
        {
            return true;
        }

        FireMissionCardPrinter printer = UnityEngine.Object.FindFirstObjectByType<FireMissionCardPrinter>();
        ShellDefinition definition = DialledShell(printer) ?? __instance.shellBlueprint.shellDefinition;
        int charge = Mathf.Clamp(
            Mathf.RoundToInt(__instance.powderChargeDial.accumulatedValue), 1, PowderCharge.Highest);
        float range = __instance.rangeDial.accumulatedValue;
        if (!GameState.TryReadShell(definition, charge, out Shell shell, out ChargeSpec spec) ||
            range <= 0 || range > spec.MaximumRangeKilometres)
        {
            // The game has its own messages for these.
            return true;
        }

        double bearing = printer == null || printer.bearingDial == null ? 0 : printer.bearingDial.accumulatedValue;
        Solution? solution = GameState.Solver.Solve(shell, spec, range, bearing, GameState.Conditions);
        if (solution == null)
        {
            __instance.InvokeCalculationError(range, charge, "Out of reach in this wind.");
            return false;
        }

        Current = solution;
        Printer = printer;
        Dialled = (new Polar(range, bearing), new Round(definition.ShellId, charge, shell, spec));
        __state = (__instance.minElevation, __instance.maxElevation);
        __instance.minElevation = (float)solution.ElevationDegrees;
        __instance.maxElevation = (float)solution.ElevationDegrees;
        return true;
    }

    // A finalizer runs even if the game's method throws, so the computer is never left altered.
    public static void Finalizer(ArtilleryComputer __instance, (float Lowest, float Highest)? __state)
    {
        Current = null;
        if (__state != null)
        {
            __instance.minElevation = __state.Value.Lowest;
            __instance.maxElevation = __state.Value.Highest;
        }
    }

    /// <summary>The shell on the card printer's dial, or null if it shows none.</summary>
    public static ShellDefinition? DialledShell(FireMissionCardPrinter printer)
    {
        if (printer == null || printer.shellTypeDial == null || printer.shellDefinitions == null ||
            printer.shellDefinitions.Count == 0)
        {
            return null;
        }

        int index = Mathf.Clamp(
            Mathf.RoundToInt(printer.shellTypeDial.accumulatedValue), 0, printer.shellDefinitions.Count - 1);
        ShellDefinition definition = printer.shellDefinitions[index];
        if (definition == null || definition.ShellId == "EMPT")
        {
            return null;
        }

        return definition;
    }
}

// The game works out the flight time in TryComputeTravelTime, but a patch there throws when the game's own code calls
// it. So these put our time in the places where the game shows its own.

/// <summary>The flight time display on the computer.</summary>
[HarmonyPatch(typeof(TimeToTargetCalculator), nameof(TimeToTargetCalculator.HandleCalculationSuccess))]
internal static class TravelTimePatch
{
    public static void Postfix(TimeToTargetCalculator __instance)
    {
        if (ComputerPatch.Current == null)
        {
            return;
        }

        float seconds = (float)ComputerPatch.Current.TimeSeconds;
        __instance.lastCalculatedTravelTime = seconds;
        if (__instance.timeToTargetOdometer != null)
        {
            __instance.timeToTargetOdometer.targetNumber = seconds;
        }
    }
}

/// <summary>After an error the game works the time out again as a straight line. Keep the last good time instead.</summary>
[HarmonyPatch(typeof(TimeToTargetCalculator), nameof(TimeToTargetCalculator.HandleCalculationError))]
internal static class TravelTimeErrorPatch
{
    public static void Postfix(TimeToTargetCalculator __instance)
    {
        if (GameState.Active)
        {
            __instance.errorActive = false;
        }
    }
}

/// <summary>In Full, the card gives the bearing to lay the turret on, which allows for the drift.</summary>
[HarmonyPatch(typeof(FireMissionCard), nameof(FireMissionCard.Apply))]
internal static class CardPatch
{
    public static void Prefix(ref string bearingToTarget)
    {
        // Cards from a save come through here too, but not during a calculation. A blank bearing means the game
        // doesn't want one printed yet.
        FireMissionCardPrinter? printer = ComputerPatch.Printer;
        if (ComputerPatch.Current == null || printer == null || string.IsNullOrWhiteSpace(bearingToTarget) ||
            GameState.Conditions.IsCalm)
        {
            return;
        }

        bearingToTarget =
            ComputerPatch.Current.AimBearingDegrees.ToString(printer.bearingFormat, CultureInfo.CurrentCulture) +
            printer.bearingSuffix;
    }

    public static void Postfix(FireMissionCard __instance)
    {
        if (ComputerPatch.Current != null && ComputerPatch.Dialled is var (place, round))
        {
            double aim = GameState.Conditions.IsCalm ? place.BearingDegrees : ComputerPatch.Current.AimBearingDegrees;
            ShotLog.Remember(__instance, new CardFigures(
                round, place.RangeKilometres, aim, ComputerPatch.Current.ElevationDegrees, place, IsFromComputer: true));
        }
    }
}

[HarmonyPatch(typeof(FireMissionCard), nameof(FireMissionCard.ApplyTimeToTarget))]
internal static class CardTimePatch
{
    public static void Prefix(ref string timeToTarget)
    {
        FireMissionCardPrinter? printer = ComputerPatch.Printer;
        if (ComputerPatch.Current != null && printer != null)
        {
            timeToTarget =
                ComputerPatch.Current.TimeSeconds.ToString(printer.timeToTargetFormat, CultureInfo.CurrentCulture) +
                printer.timeToTargetSuffix;
        }
    }
}

/// <summary>Puts the wind into High Command's first orders.</summary>
[HarmonyPatch(typeof(Teleprinter), nameof(Teleprinter.SubmitLines))]
internal static class OrdersPatch
{
    public static void Prefix(
        Teleprinter __instance, ref Il2CppSystem.Collections.Generic.IEnumerable<string> lines)
    {
        GameState.Orders?.AddToOrders(__instance, ref lines);
    }
}

[HarmonyPatch(typeof(LeaderboardManager), nameof(LeaderboardManager.Leaderboard_StartRun))]
internal static class StartRunPatch
{
    public static void Prefix()
    {
        if (GameState.UsedInRun != null)
        {
            GameState.UsedInRun.Value = false;
        }
    }
}

internal static class Scores
{
    /// <summary>Scores made with other ballistics would not compare with anyone else's.</summary>
    public static bool Blocked => GameState.Active || GameState.UsedInRun is { Value: true };
}

[HarmonyPatch(typeof(LeaderboardManager), nameof(LeaderboardManager.Leaderboard_CompleteRun))]
internal static class CompleteRunPatch
{
    public static bool Prefix(Il2CppSystem.Action onCompleted)
    {
        if (!Scores.Blocked)
        {
            return true;
        }

        GameState.Log?.Msg("Leaderboard score not sent: this run used Ballistics.");
        // The game waits for this before it carries on.
        onCompleted?.Invoke();
        return false;
    }
}

[HarmonyPatch(typeof(SteamLeaderboardScoreController), nameof(SteamLeaderboardScoreController.SubmitScoreInternal))]
internal static class SteamScorePatch
{
    public static bool Prefix()
    {
        if (!Scores.Blocked)
        {
            return true;
        }

        GameState.Log?.Msg("Steam leaderboard score not sent: this run used Ballistics.");
        return false;
    }
}

/// <summary>The requisition lever. The mod redeems its own card, so that the game records nothing about it.</summary>
[HarmonyPatch(typeof(RequisitionSlot), nameof(RequisitionSlot.AttemptRequisition))]
internal static class RepairRequisitionPatch
{
    public static bool Prefix(RequisitionSlot __instance)
    {
        return !RepairCard.TryRedeem(__instance, __instance.CurrentCard);
    }
}

// A card the game doesn't know must not be left in a save for when the mod is gone.

/// <summary>The cards written into a mission's checkpoint.</summary>
[HarmonyPatch(typeof(MissionSaveManager), nameof(MissionSaveManager.CapturePunchcards))]
internal static class CheckpointCardsPatch
{
    public static void Postfix(Il2CppSystem.Collections.Generic.List<PunchcardSaveData> __result)
    {
        if (__result == null)
        {
            return;
        }

        for (int index = __result.Count - 1; index >= 0; index--)
        {
            if (__result[index].Id == RepairCard.Id)
            {
                __result.RemoveAt(index);
            }
        }
    }
}

/// <summary>The cards written into the campaign's progress.</summary>
[HarmonyPatch(typeof(ProgressionManager), nameof(ProgressionManager.SaveUnlockedCardStates))]
internal static class CampaignCardsPatch
{
    public static void Prefix(ref Il2CppSystem.Collections.Generic.IEnumerable<PunchcardRuntime> cards)
    {
        if (cards == null)
        {
            return;
        }

        Il2CppSystem.Collections.Generic.List<PunchcardRuntime> kept = new();
        foreach (PunchcardRuntime card in new Il2CppSystem.Collections.Generic.List<PunchcardRuntime>(cards))
        {
            if (!RepairCard.IsOurs(card))
            {
                kept.Add(card);
            }
        }

        cards = kept.Cast<Il2CppSystem.Collections.Generic.IEnumerable<PunchcardRuntime>>();
    }
}
