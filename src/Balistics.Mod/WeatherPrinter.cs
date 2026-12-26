using Balistics.Core;
using Il2Cpp;
using MelonLoader;
using UnityEngine;

namespace Balistics.Mod;

/// <summary>
/// Has High Command report the wind over its teleprinter. It goes into the first orders of a mission. A message of its
/// own follows if the orders came without it or the wind changes later.
/// </summary>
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
        StartMission(mission);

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

    /// <summary>Call with every message on its way to a printer.</summary>
    public void AddToOrders(Teleprinter printer, ref Il2CppSystem.Collections.Generic.IEnumerable<string> lines)
    {
        if (GameState.Mode != BallisticsMode.Full || !GameState.Active || lines == null || printer != FindPrinter())
        {
            return;
        }

        // The first orders can come before the regular look at which mission this is.
        GameState.Refresh(isUrgent: true);
        StartMission(GameState.Mission);
        if (_mission.Length == 0 || _reported.Length > 0)
        {
            return;
        }

        string line = WeatherReport.WindLine(GameState.Conditions);
        List<string> message = new();
        foreach (string part in new Il2CppSystem.Collections.Generic.List<string>(lines))
        {
            message.Add(part);
        }

        IReadOnlyList<string>? changed = WeatherReport.AddToOrders(message, line);
        if (changed == null)
        {
            return;
        }

        lines = ToGameList(changed);
        _reported = line;
        _log.Msg($"High Command's orders include: {line}");
    }

    private void StartMission(string mission)
    {
        if (mission == _mission)
        {
            return;
        }

        _mission = mission;
        _reported = "";
        _missionStart = Time.unscaledTime;
    }

    private static Il2CppSystem.Collections.Generic.IEnumerable<string> ToGameList(IEnumerable<string> lines)
    {
        Il2CppSystem.Collections.Generic.List<string> list = new();
        foreach (string line in lines)
        {
            list.Add(line);
        }

        return list.Cast<Il2CppSystem.Collections.Generic.IEnumerable<string>>();
    }

    public static Teleprinter FindPrinter() => Teleprinter.GetTeleprinter(Teleprinter.Teleprinters.Primary);

    public static void Print(Teleprinter printer, string line)
    {
        printer.SubmitLines("Balistics", ToGameList(new[] { Letterhead, line }));
        printer.TryStart();
    }
}
