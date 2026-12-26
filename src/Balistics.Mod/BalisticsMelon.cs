using Balistics.Core;
using MelonLoader;
using UnityEngine.InputSystem;

[assembly: MelonInfo(typeof(Balistics.Mod.BalisticsMelon), "Balistics", "1.0.0", "Balistics contributors")]
// The names MelonLoader prints in Latest.log: developer first, then game.
[assembly: MelonGame("Iron Nest", "Iron Nest Heavy Turret Simulator")]
// The patches are applied by hand, after checking for a mod that patches the same methods.
[assembly: HarmonyDontPatchAll]

namespace Balistics.Mod;

/// <summary>MelonLoader creates this class at startup and calls its On... methods.</summary>
public sealed class BalisticsMelon : MelonMod
{
    private const string ConflictingAssembly = "IronNestBallistics";

    private readonly FiringTableWindow _table = new();
    private MelonPreferences_Entry<BallisticsMode>? _mode;
    private MelonPreferences_Entry<bool>? _realFlightTime;
    private MelonPreferences_Entry<double>? _latitude;
    private MelonPreferences_Entry<Key>? _tableKey;
    private bool _patched;
    private bool _isEnabled = true;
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
#pragma warning restore CA1822

    public override void OnInitializeMelon()
    {
        MelonPreferences_Category category = MelonPreferences.CreateCategory("Balistics");
        _mode = category.CreateEntry(
            "Mode", BallisticsMode.Arc, description: "Standard, Arc, or Full (adds wind and Earth rotation).");
        _realFlightTime = category.CreateEntry(
            "RealFlightTime",
            false,
            description: "True gives physical flight times, about twice the game's. Mission timers were not made for them.");
        _latitude = category.CreateEntry(
            "Latitude", 50.0, description: "Degrees north, for Earth rotation in Full mode.");
        _tableKey = category.CreateEntry("FiringTableKey", Key.F7, description: "Shows the firing table.");
        GameState.UsedInRun = category.CreateEntry("UsedSinceRunStart", false, is_hidden: true);

        _mode.OnEntryValueChanged.Subscribe((_, _) => ApplySettings());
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
            LoggerInstance.Error($"Could not patch the game, so ballistics stay Standard. Did it update? {exception}");
            return;
        }

        _patched = true;
        GameState.Log = LoggerInstance;
        ApplySettings();
        FiringTableExport.Start(LoggerInstance);
#if SELFTEST
        _selfTest = new SelfTest.SelfTestRunner(this, _table);
#endif
        LoggerInstance.Msg($"{Info.Name} {Info.Version} started. Mode: {_mode!.Value}. Firing table: {_tableKey!.Value}.");
    }

    public override void OnUpdate()
    {
        if (!_patched)
        {
            return;
        }

        GameState.Refresh();
#if SELFTEST
        _selfTest?.Update();
#endif

        Keyboard keyboard = Keyboard.current;
        if (keyboard != null && _tableKey!.Value != Key.None && keyboard[_tableKey.Value].wasPressedThisFrame)
        {
            _table.IsOpen = !_table.IsOpen;
        }
    }

    public override void OnGUI()
    {
        if (_patched && _table.IsOpen)
        {
            _table.Draw();
        }
    }

    private void ApplySettings()
    {
        if (!_patched)
        {
            return;
        }

        GameState.Mode = _isEnabled ? _mode!.Value : BallisticsMode.Standard;
        GameState.Solver.RealFlightTime = _realFlightTime!.Value;
        GameState.LatitudeDegrees = _latitude!.Value;
        GameState.UpdateGunRanges();
    }
}
