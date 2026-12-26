using Balistics.Core;
using Il2Cpp;
using MelonLoader;
using UnityEngine;

namespace Balistics.Mod.SelfTest;

/// <summary>
/// Checks the patches inside the running game, from the main menu, without loading a mission or writing a save.
/// It builds a hidden gun and computer and calls the game's own methods on them. Built only with -p:SelfTest=true.
/// </summary>
internal sealed class SelfTestRunner
{
    private const float SecondsBeforeStart = 15;
    private const int Charge = 3;
    private const float Elevation = 30;
    private const float Range = 10;

    private readonly MelonLogger.Instance _log;
    private readonly BalisticsMelon _melon;
    private readonly FiringTableWindow _table;
    private int _failures;
    private float _screenshotAt;
    private float _quitAt;
    private bool _hasRun;

    public SelfTestRunner(BalisticsMelon melon, FiringTableWindow table)
    {
        _melon = melon;
        _table = table;
        _log = melon.LoggerInstance;
    }

    public void Update()
    {
        float now = Time.unscaledTime;
        if (!_hasRun && now > SecondsBeforeStart)
        {
            _hasRun = true;
            Run();
            _table.IsOpen = true;
            _screenshotAt = now + 4;
        }
        else if (_screenshotAt > 0 && now > _screenshotAt && FiringTableExport.IsFinished)
        {
            _screenshotAt = 0;
            string path = Path.Combine(MelonLoader.Utils.MelonEnvironment.UserDataDirectory, "Balistics", "selftest.png");
            ScreenCapture.CaptureScreenshot(path);
            _quitAt = now + 3;
        }
        else if (_quitAt > 0 && now > _quitAt)
        {
            _quitAt = 0;
            Application.Quit();
        }
    }

    private void Run()
    {
        BallisticsMode before = GameState.Mode;
        try
        {
            CheckPatches();
        }
        // The test should report anything that goes wrong and still close the game.
        catch (Exception exception)
        {
            _failures++;
            _log.Error($"SELFTEST threw: {exception}");
        }

        GameState.Mode = before;
        _log.Msg($"SELFTEST finished with {_failures} failures.");
    }

    private void CheckPatches()
    {
        ShellDefinition definition = FindShell("HE");
        GameObject root = new("BalisticsSelfTest");
        // Inactive, so that the game's own Awake and Update methods leave these half-built objects alone.
        root.SetActive(false);

        TurretController turret = root.AddComponent<TurretController>();
        turret.maxBarrelElevation = 60;
        turret.invertCompassBearing = true;
        turret.compassBearingOffset = 0;

        ShellBlueprint blueprint = root.AddComponent<ShellBlueprint>();
        blueprint.shellDefinition = definition;
        blueprint.currentPowderCharge = Charge;

        ArtilleryReloadController reload = root.AddComponent<ArtilleryReloadController>();
        reload.chamberedShell = root;

        GunController gun = root.AddComponent<GunController>();
        gun.artilleryReloadController = reload;
        gun.parentTurret = turret;
        gun.minRange = 0;
        gun.maxRange = Charge * 5;
        gun._MinElevationAngle_k__BackingField = 0;
        gun._CurrentElevation_k__BackingField = Elevation;
        Check("The hidden gun has a shell", gun.ChamberedShellBlueprint != null);

        if (!GameState.TryReadShell(definition, Charge, out Shell shell, out ChargeSpec spec))
        {
            Check("The shell's data can be read", false);
            return;
        }

        Equal("Charge 3 reaches 15 km", spec.MaximumRangeKilometres, 15);
        Equal("Charge 3 game speed", spec.GameSpeedKilometresPerSecond, PowderCharge.Spec(Charge).GameSpeedKilometresPerSecond);
        GameState.UseGuns([gun]);

        GameState.Mode = BallisticsMode.Standard;
        Equal("Standard range is the straight line", gun.MapElevationToRange(Elevation), 7.5);
        gun.NotifyPredictedImpactTime();
        Equal("Standard flight time", gun.PredictedImpactTime, 7.5 / spec.GameSpeedKilometresPerSecond);

        GameState.Mode = BallisticsMode.Arc;
        Impact arc = GameState.Solver.Fly(shell, spec, Elevation, 0, Conditions.Calm);
        Equal("Arc range comes from the solver", gun.MapElevationToRange(Elevation), arc.RangeKilometres);
        // NotifyPredictedImpactTime calls the two patched methods from native code.
        gun.NotifyPredictedImpactTime();
        Equal("Arc flight time reaches the gun", gun.PredictedImpactTime, arc.TimeSeconds);

        Solution solution = GameState.Solver.Solve(shell, spec, Range, 0, Conditions.Calm)!;
        gun.SetDesiredRange(Range);
        Equal("SetDesiredRange uses the arc", gun.DesiredElevationAngle, solution.ElevationDegrees);

        CheckComputer(root, blueprint, solution);
        CheckFull(root, gun, shell, spec);

        _melon.ModEnabled = false;
        Equal("Turned off, the range is the straight line again", gun.MapElevationToRange(Elevation), 7.5);
        _melon.ModEnabled = true;

        GameState.UseGuns([]);
        UnityEngine.Object.Destroy(root);
    }

    private void CheckComputer(GameObject root, ShellBlueprint blueprint, Solution solution)
    {
        ArtilleryComputer computer = root.AddComponent<ArtilleryComputer>();
        computer.shellBlueprint = blueprint;
        computer.rangeDial = Dial("Range", Range);
        computer.powderChargeDial = Dial("Charge", Charge);
        computer.elevationOdometer = new GameObject("Odometer").AddComponent<OdometerDisplay>();
        computer.minElevation = 0;
        computer.maxElevation = 60;

        computer.OnCalculateButtonPressed();
        Equal("The computer gives the arc elevation", computer.lastValidElevation, solution.ElevationDegrees);
        Equal("The computer's limits are put back", computer.maxElevation - computer.minElevation, 60);

        TimeToTargetCalculator calculator = root.AddComponent<TimeToTargetCalculator>();
        calculator.artilleryComputer = computer;
        bool found = calculator.TryComputeTravelTime((float)solution.ElevationDegrees, Charge, out float seconds);
        Check("The flight time display has a value", found);
        Equal("The flight time display matches", seconds, solution.TimeSeconds);

        GameState.Mode = BallisticsMode.Standard;
        computer.OnCalculateButtonPressed();
        Equal("Standard computer is the straight line", computer.lastValidElevation, 12.0 * Range / Charge);
    }

    private void CheckFull(GameObject root, GunController gun, Shell shell, ChargeSpec spec)
    {
        GameState.Mode = BallisticsMode.Full;
        Conditions weather = GameState.Conditions;
        Impact windy = GameState.Solver.Fly(shell, spec, Elevation, 0, weather);
        Equal("Full range allows for the weather", gun.MapElevationToRange(Elevation), windy.RangeKilometres);

        ArtilleryComputer computer = root.GetComponent<ArtilleryComputer>();
        FireMissionCardPrinter printer = root.AddComponent<FireMissionCardPrinter>();
        printer.bearingDial = Dial("Bearing", 90);
        printer.bearingFormat = "0.0";
        printer.bearingSuffix = "°";
        printer.requireBearingUnlockToPrint = false;
        ComputerPatch.PrinterForTest = printer;
        computer.OnCalculateButtonPressed();
        ComputerPatch.PrinterForTest = null;
        Solution solution = GameState.Solver.Solve(shell, spec, Range, 90, weather)!;
        string printed = printer.ResolveBearingForPrint();
        _log.Msg($"SELFTEST info: wind {weather.WindMetresPerSecond} from {weather.WindFromDegrees}, card bearing {printed} for a target at 90.");
        TimeToTargetCalculator calculator = root.GetComponent<TimeToTargetCalculator>();
        calculator.TryComputeTravelTime((float)solution.ElevationDegrees, Charge, out float seconds);
        Equal("The windy flight time matches the solution", seconds, solution.TimeSeconds);
        Check($"The card prints {solution.AimBearingDegrees:0.0}°", printed == $"{solution.AimBearingDegrees:0.0}°" && printed != "90.0°");
    }

    private static DialInteractable Dial(string name, float value)
    {
        GameObject owner = new(name);
        owner.SetActive(false);
        DialInteractable dial = owner.AddComponent<DialInteractable>();
        dial.accumulatedValue = value;
        return dial;
    }

    private static ShellDefinition FindShell(string id)
    {
        foreach (UnityEngine.Object item in Resources.FindObjectsOfTypeAll(Il2CppInterop.Runtime.Il2CppType.Of<ShellDefinition>()))
        {
            ShellDefinition definition = item.Cast<ShellDefinition>();
            if (definition.ShellId == id)
            {
                return definition;
            }
        }

        throw new InvalidOperationException($"The game has not loaded the {id} shell.");
    }

    private void Equal(string what, double actual, double expected)
    {
        Check($"{what}: {actual:0.000}, expected {expected:0.000}", Math.Abs(actual - expected) < 0.01);
    }

    private void Check(string what, bool passed)
    {
        if (!passed)
        {
            _failures++;
        }

        _log.Msg($"SELFTEST {(passed ? "pass" : "FAIL")}: {what}");
    }
}
