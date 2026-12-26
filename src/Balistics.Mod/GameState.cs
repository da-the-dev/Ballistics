using Balistics.Core;
using Il2Cpp;
using Il2CppIronNest.Multiplayer;
using MelonLoader;
using UnityEngine;

namespace Balistics.Mod;

/// <summary>
/// What the patches need to know about the running game, converted to Core's types. There is one game, so this is
/// static, which Harmony patches require anyway.
/// </summary>
internal static class GameState
{
    private const float SecondsBetweenChecks = 1;

    private static GunController[] _guns = [];
    private static float _nextCheck;
    private static bool _computerBroken;
    private static string _mission = "";

    public static Solver Solver { get; } = new();

    public static BallisticsMode Mode { get; set; } = BallisticsMode.Standard;

    public static double LatitudeDegrees { get; set; }

    /// <summary>How hard air and wind act on shells, from 1 (real 800 mm shells) to 5.</summary>
    public static int AirEffect { get; set; } = Shell.NormalAirEffect;

    /// <summary>The scene of the running mission, or empty in the menu.</summary>
    public static string Mission => _mission;

    public static MelonLogger.Instance? Log { get; set; }

    public static WeatherPrinter? Weather { get; set; }

    /// <summary>Saved, so that a run resumed in a later session still keeps its score off the leaderboards.</summary>
    public static MelonPreferences_Entry<bool>? UsedInRun { get; set; }

    /// <summary>When the last shell fired lands, in Unity's clock.</summary>
    public static float LandsAt { get; set; }

    public static bool ShellInFlight => Time.time < LandsAt;

    /// <summary>True when the patches should change anything.</summary>
    public static bool Active => Mode != BallisticsMode.Standard && !InMultiplayer;

    public static bool InMultiplayer
    {
        get
        {
            MultiplayerMission multiplayer = MultiplayerMission.Instance;
            return multiplayer != null && multiplayer.IsActive;
        }
    }

    /// <summary>The weather for this mission. Calm unless the mode is Full and the computer works.</summary>
    public static Conditions Conditions
    {
        get
        {
            // Solving a windy shot by hand is too much to ask, so a broken computer gets a calm day.
            if (Mode != BallisticsMode.Full || _computerBroken)
            {
                return Conditions.Calm;
            }

            (double speed, double from) = MissionWind.For(_mission);
            return new Conditions(speed, from, LatitudeDegrees, true);
        }
    }

    public static IReadOnlyList<GunController> Guns => _guns;

#if SELFTEST
    /// <summary>Stands in for a mission in the main menu.</summary>
    public static string MissionForTest { get; set; } = "";

    public static void UseGuns(GunController[] guns) => _guns = guns;
#endif

    /// <summary>
    /// Call every frame. Looks again, about once a second, for things that change with the mission, and returns true
    /// when it did.
    /// </summary>
    public static bool Refresh() => Refresh(isUrgent: false);

    /// <param name="isUrgent">True looks right away, for events that can come before the next look.</param>
    public static bool Refresh(bool isUrgent)
    {
        if (!isUrgent && Time.unscaledTime < _nextCheck)
        {
            return false;
        }

        _nextCheck = Time.unscaledTime + SecondsBetweenChecks;
        _guns = UnityEngine.Object.FindObjectsByType<GunController>(FindObjectsSortMode.None);

        MissionManager missions = MissionManager.Instance;
        string mission = missions == null ? "" : missions.CurrentMissionSceneName ?? "";
#if SELFTEST
        mission = mission.Length == 0 ? MissionForTest : mission;
#endif
        MissionSaveManager saves = UnityEngine.Object.FindFirstObjectByType<MissionSaveManager>();
        bool broken = saves != null && saves.CaptureBallisticCalculatorState() is { Broken: true };
        if (mission == _mission && broken == _computerBroken)
        {
            return true;
        }

        // A shell from the last mission is gone with it, and Unity's clock runs on.
        if (mission != _mission)
        {
            LandsAt = 0;
        }

        _mission = mission;
        _computerBroken = broken;
        UpdateGunRanges();
        if (Mode == BallisticsMode.Full)
        {
            Conditions weather = Conditions;
            Log?.Msg(
                $"Mission '{mission}': wind {weather.WindMetresPerSecond:0} m/s from {weather.WindFromDegrees:0}" +
                (broken ? ", calm because the computer is broken." : "."));
        }

        return true;
    }

    /// <summary>The game only recomputes a gun's range when its elevation moves, so ask for it after a change.</summary>
    public static void UpdateGunRanges()
    {
        foreach (GunController gun in _guns)
        {
            if (gun != null && gun.parentTurret != null)
            {
                gun._CurrentRange_k__BackingField = gun.MapElevationToRange(gun.CurrentElevation);
                gun.NotifyPredictedImpactTime();
            }
        }
    }

    /// <summary>The compass bearing for a turret angle. Unity counts angles the other way round.</summary>
    public static double CompassBearing(TurretController turret, float turretAngle)
    {
        double bearing = turret.invertCompassBearing ? -turretAngle : turretAngle;
        return Bearing.Normalize(bearing + turret.compassBearingOffset);
    }

    public static bool TryReadShell(ShellDefinition definition, int charge, out Shell shell, out ChargeSpec spec)
    {
        shell = ShellCatalog.Reference;
        spec = new ChargeSpec(0, 0);
        if (definition == null || definition.chargeToSpeedMultiplier == null || definition.chargeRangeMappings == null)
        {
            return false;
        }

        float speed = definition.ShellSpeed * definition.chargeToSpeedMultiplier.Evaluate(charge);
        foreach (PowderChargeRangeMapping mapping in definition.chargeRangeMappings)
        {
            if (mapping.chargeLevel == charge && mapping.maxRange > 0 && speed > 0)
            {
                shell = ShellCatalog.Find(definition.ShellId).WithAirEffect(AirEffect);
                spec = new ChargeSpec(mapping.maxRange, speed);
                return true;
            }
        }

        return false;
    }

    /// <summary>Where the shell now in this gun would land, or null if the gun is empty.</summary>
    public static Impact? PredictShot(GunController gun, float elevation, float turretAngle)
    {
        ShellBlueprint blueprint = gun.ChamberedShellBlueprint;
        TurretController turret = gun.parentTurret;
        if (blueprint == null || turret == null ||
            !TryReadShell(blueprint.shellDefinition, blueprint.currentPowderCharge, out Shell shell, out ChargeSpec spec))
        {
            return null;
        }

        return Solver.Fly(shell, spec, elevation, CompassBearing(turret, turretAngle), Conditions);
    }

    /// <summary>Turns a map point about the gun, clockwise by the drift.</summary>
    public static Vector2 ApplyDrift(Vector2 gunPosition, Vector2 point, double driftDegrees)
    {
        Vector3 offset = Quaternion.Euler(0, 0, (float)-driftDegrees) * (Vector3)(point - gunPosition);
        return gunPosition + (Vector2)offset;
    }
}
