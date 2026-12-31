using Ballistics.Core;
using MelonLoader;
using MelonLoader.Preferences;
using UnityEngine;

[assembly: MelonInfo(typeof(Ballistics.Mod.BallisticsMelon), "Ballistics", "1.10.2", "Ballistics contributors")]
// The names MelonLoader prints in Latest.log: developer first, then game.
[assembly: MelonGame("Iron Nest", "Iron Nest Heavy Turret Simulator")]
// The patches are applied by hand, after checking for a mod that patches the same methods.
[assembly: HarmonyDontPatchAll]

namespace Ballistics.Mod;

/// <summary>MelonLoader creates this class at startup and calls its On... methods.</summary>
public sealed class BallisticsMelon : MelonMod
{
    private const string ConflictingAssembly = "IronNestBallistics";

    private MelonPreferences_Entry<int>? _airEffect;
    private MelonPreferences_Entry<bool>? _realFlightTime;
    private MelonPreferences_Entry<double>? _latitude;
    private readonly HandCard _card = new();
    private NotebookItem? _notebook;
    private CalculatorItem? _calculator;
    private HandBook? _handBook;
    private float? _listSurfacesAt;
    private GuideItem? _guide;
    private WindWheelItem? _wheel;
    private Station? _station;
    private StoryDirector? _director;
    private ReportUnit? _report;
    private string _cardMission = "";
    private OrdersPrinter? _orders;
    private Conditions? _printedWeather;
    private bool _patched;
    private bool _isEnabled = true;
    private (int, bool) _builtTables;
#if SELFTEST
    private SelfTest.SelfTestRunner? _selfTest;
#endif

    /// <summary>ModLoader's on/off switch. It finds this property by name.</summary>
    public bool ModEnabled
    {
        get => _isEnabled;
        set
        {
            _isEnabled = value;
            ApplySettings();
        }
    }

    /// <summary>ModLoader greys out the switch while this is false.</summary>
#pragma warning disable CA1822 // ModLoader looks for an instance property.
    public bool CanToggleNow => !GameState.ShellInFlight;

    /// <summary>Why the switch is greyed out, or empty. ModLoader finds it by name.</summary>
    public string CannotToggleReason => GameState.ShellInFlight ? "A shell is in flight." : "";
#pragma warning restore CA1822

    /// <summary>Why the mod is keeping itself off, or empty. ModLoader finds it by name.</summary>
    public string InactiveReason { get; private set; } = "";

    public override void OnInitializeMelon()
    {
        MelonPreferences_Category category = MelonPreferences.CreateCategory("Ballistics");
        _airEffect = category.CreateEntry(
            "AirEffect",
            Shell.NormalAirEffect,
            display_name: "Wind and drag strength",
            description: "How hard the air pushes shells, from 1 to 5. 3 is normal. At 1, wind hardly moves them; " +
                "5 doubles the drag.",
            validator: new ValueRange<int>(Shell.WeakestAirEffect, Shell.StrongestAirEffect));
        _realFlightTime = category.CreateEntry(
            "RealFlightTime",
            false,
            display_name: "Realistic flight times",
            description: "Long shots stay in the air about twice as long. Missions weren't timed for this.");
        _latitude = category.CreateEntry(
            "Latitude",
            50.0,
            display_name: "Battery latitude",
            description: "Degrees north. It changes how far the Earth's rotation pushes a shell.");
        GameState.UsedInRun = category.CreateEntry("UsedSinceRunStart", false, is_hidden: true);
        GameState.StoryRepaired = category.CreateEntry("StoryComputerRepaired", false, is_hidden: true);

        _airEffect.OnEntryValueChanged.Subscribe((_, _) => ApplySettings());
        _realFlightTime.OnEntryValueChanged.Subscribe((_, _) => ApplySettings());
        _latitude.OnEntryValueChanged.Subscribe((_, _) => ApplySettings());
    }

    // Runs after every mod has initialised, so the other ballistics mod is registered if it is installed.
    public override void OnLateInitializeMelon()
    {
        if (RegisteredMelons.Any(melon => melon.MelonAssembly.Assembly.GetName().Name == ConflictingAssembly))
        {
            LoggerInstance.Warning(
                $"{ConflictingAssembly} is loaded and changes the same things, so {Info.Name} stays off. " +
                "Turn one of the two off and restart the game.");
            InactiveReason = "IronNestBallistics is loaded. Turn one of the two off and restart.";
            return;
        }

        try
        {
            foreach (Type patch in Patches.All)
            {
                HarmonyInstance.CreateClassProcessor(patch).Patch();
            }
        }
        // Whatever goes wrong while patching, half a mod would be worse than none.
        catch (Exception exception)
        {
            HarmonyInstance.UnpatchSelf();
            InactiveReason = "The game could not be patched. It may have been updated.";
            LoggerInstance.Error($"Could not patch the game, so it plays as usual. Did it update? {exception}");
            return;
        }

        _patched = true;
        GameState.Log = LoggerInstance;
        _notebook = new NotebookItem(LoggerInstance, _card);
        _handBook = new HandBook(LoggerInstance, _card);
        _calculator = new CalculatorItem(LoggerInstance, _card, _handBook);
        _guide = new GuideItem(LoggerInstance);
        _wheel = new WindWheelItem(LoggerInstance, _card);
        _station = new Station(LoggerInstance);
        _director = new StoryDirector();
        _report = new ReportUnit(LoggerInstance);
        _orders = new OrdersPrinter(LoggerInstance);
        GameState.Orders = _orders;
        ApplySettings();
#if SELFTEST
        _selfTest = new SelfTest.SelfTestRunner(this, _notebook, _calculator, _handBook, _card, _guide, _wheel, _station, _director, _report);
#endif
        LoggerInstance.Msg($"{Info.Name} {Info.Version} started. Air effect: {GameState.AirEffect}.");
    }

    public override void OnLateUpdate()
    {
#if SELFTEST
        // Again after the game has had its turn at the pointer.
        SelfTest.SelfTestRunner.FreeTheMouse();
#endif
        _handBook?.Place(_calculator != null && _calculator.IsHeld, _calculator?.View ?? DeskView.Machine);
    }

    public override void OnUpdate()
    {
        if (!_patched)
        {
            return;
        }

        if (GameState.Refresh())
        {
            _orders!.Update(GameState.Mission);
            _director!.Update(GameState.CurrentStory);
            // The card was for the last mission's targets.
            if (GameState.Mission != _cardMission)
            {
                _cardMission = GameState.Mission;
                _card.Clear();
                ShotLog.Clear();
                _listSurfacesAt = Time.unscaledTime + 10;
            }

            Conditions weather = GameState.Conditions;
            if (weather != _printedWeather)
            {
                _printedWeather = weather;
                _notebook!.Refresh();
            }
        }

        if (_listSurfacesAt != null && Time.unscaledTime >= _listSurfacesAt && GameState.Mission.Length > 0)
        {
            _listSurfacesAt = null;
            SurfaceList.Write(LoggerInstance, "in " + GameState.Mission);
        }

#if SELFTEST
        _selfTest?.Update();
#endif

        bool isAvailable = _isEnabled && GameState.Mission.Length > 0 && !GameState.InMultiplayer;
#if SELFTEST
        isAvailable = true;
#endif
        _notebook!.Update(isAvailable);
        // Before the calculator, which leaves clicks on the book alone.
        _handBook!.Update(isAvailable);
        _calculator!.Update(isAvailable);
        _guide!.Update(isAvailable);
        _wheel!.Update(isAvailable);
        _station!.Update(isAvailable);
        _report!.Update(isAvailable && GameState.Active && GameState.IsSandbox);
    }

    private void ApplySettings()
    {
        if (!_patched)
        {
            return;
        }

        GameState.IsOn = _isEnabled;
        GameState.Solver.RealFlightTime = _realFlightTime!.Value;
        GameState.LatitudeDegrees = _latitude!.Value;
        GameState.AirEffect = _airEffect!.Value;
        GameState.Refresh(isUrgent: true);
        GameState.UpdateGunRanges();
        _notebook!.Refresh();

        (int, bool) wantedTables = (GameState.AirEffect, GameState.Solver.RealFlightTime);
        if (wantedTables != _builtTables)
        {
            _builtTables = wantedTables;
            FiringTablePages.Start(LoggerInstance);
        }
    }
}
