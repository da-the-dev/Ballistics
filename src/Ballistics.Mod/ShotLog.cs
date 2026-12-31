using Ballistics.Core;
using Il2Cpp;
using UnityEngine;

namespace Ballistics.Mod;

/// <summary>
/// What a gunnery report is written from: what went onto each printed card, and the last shot fired with the targets
/// there were at the time. Static, like <see cref="GameState"/>, because patches feed it.
/// </summary>
internal static class ShotLog
{
    private const EntityRoles Targeted = EntityRoles.Enemy | EntityRoles.Target | EntityRoles.OptionalTarget;

    private static readonly Dictionary<IntPtr, CardFigures> Cards = new();
    private static readonly List<Vector2> Landings = new();
    private static Pending? _pending;

    private sealed record Pending(
        TurretController Turret, Vector2 Gun, Round Round, double Elevation, double Bearing, Conditions Weather,
        List<(string Name, Polar Place)> Targets);

    /// <summary>The figures of the card printed last.</summary>
    public static CardFigures? LastCard { get; private set; }

    public static FiredShot? LastShot { get; private set; }

    /// <summary>Where the targets stood when the last shot was fired, from the gun.</summary>
    public static IReadOnlyList<(string Name, Polar Place)> Targets { get; private set; } = [];

    /// <summary>A new mission has none of the last one's cards or shots.</summary>
    public static void Clear()
    {
        Cards.Clear();
        LastCard = null;
        LastShot = null;
        Targets = [];
        _pending = null;
    }

    public static void Remember(FireMissionCard card, CardFigures figures)
    {
        Cards[card.Pointer] = figures;
        LastCard = figures;
    }

    /// <summary>What was printed on a card, or null if it wasn't printed while the mod was watching.</summary>
    public static CardFigures? Read(FireMissionCard card) => Cards.GetValueOrDefault(card.Pointer);

    /// <summary>The shell and charge named on a card, as the game's printer knows them.</summary>
    public static bool TryReadRound(FireMissionCardPrinter printer, string shellId, int charge, out Round? round)
    {
        round = null;
        if (printer.shellDefinitions == null)
        {
            return false;
        }

        foreach (ShellDefinition definition in printer.shellDefinitions)
        {
            if (definition != null && definition.ShellId == shellId &&
                GameState.TryReadShell(definition, charge, out Shell shell, out ChargeSpec spec))
            {
                round = new Round(shellId, charge, shell, spec);
                return true;
            }
        }

        return false;
    }

    /// <summary>A gun is about to fire.</summary>
    public static void Begin(GunController gun)
    {
        _pending = null;
        Landings.Clear();
        TurretController turret = gun.parentTurret;
        ShellBlueprint blueprint = gun.ChamberedShellBlueprint;
        if (turret == null || turret.turretBase == null || blueprint == null || blueprint.shellDefinition == null ||
            !GameState.TryReadShell(blueprint.shellDefinition, blueprint.currentPowderCharge, out Shell shell, out ChargeSpec spec))
        {
            return;
        }

        // The map works in the turret's own place on its board, one unit to the kilometre.
        Vector2 origin = turret.turretBase.localPosition;
        _pending = new Pending(
            turret,
            origin,
            new Round(blueprint.shellDefinition.ShellId, blueprint.currentPowderCharge, shell, spec),
            gun.CurrentElevation,
            GameState.CompassBearing(turret, turret.CurrentAngle),
            GameState.Conditions,
            FindTargets(turret, origin));
    }

    /// <summary>The game has decided where a shell of the shot being fired will land.</summary>
    public static void Lands(Vector2 start, Vector2 landing)
    {
        if (_pending != null)
        {
            Landings.Add(landing);
            GameState.Log?.Msg(
                $"Shot from {Show(_pending.Gun)} (barrel {Show(start)}) lands at {Show(landing)}, " +
                $"{(landing - _pending.Gun).magnitude:0.000} km away.");
        }
    }

    /// <summary>The gun has fired.</summary>
    public static void End()
    {
        if (_pending == null || Landings.Count == 0)
        {
            _pending = null;
            return;
        }

        // A shell that bursts into several lands around their middle.
        Vector2 middle = Vector2.zero;
        foreach (Vector2 landing in Landings)
        {
            middle += landing / Landings.Count;
        }

        LastShot = new FiredShot(
            _pending.Round,
            _pending.Elevation,
            _pending.Bearing,
            _pending.Weather,
            FromGun(_pending.Turret, _pending.Gun, middle));
        Targets = _pending.Targets;
        _pending = null;
    }

    private static List<(string Name, Polar Place)> FindTargets(TurretController turret, Vector2 gun)
    {
        List<(string Name, Polar Place)> targets = new();
        Il2CppSystem.Collections.Generic.Dictionary<string, EntityLocation> entities = ImpactTracker.EntityLocations;
        if (entities == null)
        {
            return targets;
        }

        foreach (Il2CppSystem.Collections.Generic.KeyValuePair<string, EntityLocation> pair in entities)
        {
            EntityLocation location = pair.Value;
            if (location == null || location.Entity == null || !location.Entity.IsAlive ||
                (location.Entity.Role & Targeted) == 0)
            {
                continue;
            }

            targets.Add((pair.Key, FromGun(turret, gun, location.LocalPosition)));
        }

        return targets;
    }

    private static Polar FromGun(TurretController turret, Vector2 gun, Vector2 place)
    {
        Vector2 offset = place - gun;
        // The game turns the map's up by the turret's angle to aim, so the angle back is the turret's.
        float turretAngle = -Mathf.Atan2(offset.x, offset.y) * Mathf.Rad2Deg;
        return new Polar(offset.magnitude, GameState.CompassBearing(turret, turretAngle));
    }

    private static string Show(Vector2 place) => $"({place.x:0.000}, {place.y:0.000})";
}
