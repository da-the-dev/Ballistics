using Balistics.Core;
using Il2Cpp;
using MelonLoader;
using UnityEngine;

namespace Balistics.Mod;

/// <summary>Has High Command send the wind over its teleprinter, after its first orders.</summary>
internal sealed class WeatherPrinter
{
    private const string Letterhead =
        "<i><b><smallcaps>High Command</smallcaps> to <smallcaps>Iron Nest:</smallcaps></b></i>";

    // Long enough for a restored save to put its old messages back on the paper.
    private const float SettleSeconds = 5;
    // Some missions may start without a message from High Command.
    private const float LongestWaitSeconds = 30;

    private readonly MelonLogger.Instance _log;
    private string _mission = "";
    private string _reported = "";
    private float _missionStart;

    public WeatherPrinter(MelonLogger.Instance log) => _log = log;

    /// <summary>Call about once a second.</summary>
    public void Update(string mission)
    {
        if (mission != _mission)
        {
            _mission = mission;
            _reported = "";
            _missionStart = Time.unscaledTime;
        }

        if (mission.Length == 0 || GameState.Mode != BallisticsMode.Full || !GameState.Active)
        {
            return;
        }

        string line = WeatherReport.WindLine(GameState.Conditions);
        float waited = Time.unscaledTime - _missionStart;
        if (line == _reported || waited < SettleSeconds)
        {
            return;
        }

        Teleprinter printer = FindPrinter();
        if (printer == null || printer._isRunning || printer._pendingJobs.Count > 0)
        {
            return;
        }

        string paper = printer._currentFullRich ?? "";
        if (paper.Length == 0 && waited < LongestWaitSeconds)
        {
            return;
        }

        // A resumed mission has the report on its paper already.
        if (_reported.Length == 0 && paper.Contains(line, StringComparison.Ordinal))
        {
            _reported = line;
            return;
        }

        Print(printer, line);
        _reported = line;
        _log.Msg($"High Command reports: {line}");
    }

    public static Teleprinter FindPrinter() => Teleprinter.GetTeleprinter(Teleprinter.Teleprinters.Primary);

    public static void Print(Teleprinter printer, string line)
    {
        Il2CppSystem.Collections.Generic.List<string> lines = new();
        lines.Add(Letterhead);
        lines.Add(line);
        printer.SubmitLines("Balistics", lines.Cast<Il2CppSystem.Collections.Generic.IEnumerable<string>>());
        printer.TryStart();
    }
}
