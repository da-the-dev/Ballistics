using MelonLoader;

[assembly: MelonInfo(typeof(Balistics.Mod.BalisticsMelon), "Balistics", "0.1.0", "Balistics contributors")]
// The names MelonLoader prints in Latest.log: developer first, then game.
[assembly: MelonGame("Iron Nest", "Iron Nest Heavy Turret Simulator")]

namespace Balistics.Mod;

/// <summary>MelonLoader creates this class at startup and calls its On... methods.</summary>
public sealed class BalisticsMelon : MelonMod
{
    public override void OnInitializeMelon()
    {
        LoggerInstance.Msg($"{Info.Name} {Info.Version} started.");
    }
}
