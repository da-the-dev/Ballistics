using System.Globalization;
using Balistics.Core;
using HarmonyLib;
using Il2Cpp;
using UnityEngine;

namespace Balistics.Mod;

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
        typeof(CardBearingPatch),
        typeof(StartRunPatch),
        typeof(CompleteRunPatch),
        typeof(SteamScorePatch),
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
        if (GameState.UsedInRun != null)
        {
            GameState.UsedInRun.Value = true;
        }
    }

    public static void Postfix()
    {
        DriftDegrees = 0;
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
    /// <summary>The shell of the last calculation, for the flight time, and its drift, for the card.</summary>
    public static ShellDefinition? LastShell { get; private set; }

    public static double LastDriftDegrees { get; private set; }

    public static double LastAimBearing { get; private set; }

#if SELFTEST
    public static FireMissionCardPrinter? PrinterForTest { get; set; }
#endif

    public static bool Prefix(ArtilleryComputer __instance, out (float Lowest, float Highest)? __state)
    {
        __state = null;
        LastShell = null;
        LastDriftDegrees = 0;
        LastAimBearing = 0;
        if (!GameState.Active || __instance.rangeDial == null || __instance.powderChargeDial == null ||
            __instance.shellBlueprint == null)
        {
            return true;
        }

        FireMissionCardPrinter printer = UnityEngine.Object.FindFirstObjectByType<FireMissionCardPrinter>();
#if SELFTEST
        // The test's printer is hidden, and Find skips hidden objects.
        printer = PrinterForTest ?? printer;
#endif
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

        LastShell = definition;
        LastDriftDegrees = Math.IEEERemainder(bearing - solution.AimBearingDegrees, 360);
        LastAimBearing = solution.AimBearingDegrees;
        __state = (__instance.minElevation, __instance.maxElevation);
        __instance.minElevation = (float)solution.ElevationDegrees;
        __instance.maxElevation = (float)solution.ElevationDegrees;
        return true;
    }

    // A finalizer runs even if the game's method throws, so the computer is never left altered.
    public static void Finalizer(ArtilleryComputer __instance, (float Lowest, float Highest)? __state)
    {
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

/// <summary>The computer's flight time display and the card work it out without a gun.</summary>
[HarmonyPatch(typeof(TimeToTargetCalculator), nameof(TimeToTargetCalculator.TryComputeTravelTime))]
internal static class TravelTimePatch
{
    public static bool Prefix(
        TimeToTargetCalculator __instance,
        float elevationDegrees,
        int powderCharge,
        ref float travelTime,
        ref bool __result)
    {
        ArtilleryComputer computer = __instance.artilleryComputer;
        if (!GameState.Active || computer == null || computer.shellBlueprint == null)
        {
            return true;
        }

        ShellDefinition definition = ComputerPatch.LastShell ?? computer.shellBlueprint.shellDefinition;
        if (!GameState.TryReadShell(definition, powderCharge, out Shell shell, out ChargeSpec spec))
        {
            return true;
        }

        // The same weather and bearing as the solution, so that this agrees with the stopwatch.
        Impact impact = GameState.Solver.Fly(
            shell, spec, elevationDegrees, ComputerPatch.LastAimBearing, GameState.Conditions);
        travelTime = (float)impact.TimeSeconds;
        __result = true;
        return false;
    }
}

/// <summary>In Full, the card gives the bearing to lay the turret on, which allows for the drift.</summary>
[HarmonyPatch(typeof(FireMissionCardPrinter), nameof(FireMissionCardPrinter.ResolveBearingForPrint))]
internal static class CardBearingPatch
{
    public static void Postfix(FireMissionCardPrinter __instance, ref string __result)
    {
        // An empty or blank result means the game doesn't want a bearing printed yet.
        if (!GameState.Active || ComputerPatch.LastDriftDegrees == 0 || string.IsNullOrWhiteSpace(__result) ||
            __instance.bearingDial == null)
        {
            return;
        }

        double corrected = __instance.bearingDial.accumulatedValue - ComputerPatch.LastDriftDegrees;
        __result = corrected.ToString(__instance.bearingFormat, CultureInfo.CurrentCulture) + __instance.bearingSuffix;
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

        GameState.Log?.Msg("Leaderboard score not sent: this run used Balistics.");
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

        GameState.Log?.Msg("Steam leaderboard score not sent: this run used Balistics.");
        return false;
    }
}
