using Ballistics.Core;
using Il2Cpp;
using MelonLoader;
using UnityEngine;

namespace Ballistics.Mod;

/// <summary>
/// Has High Command report the mod's news over its teleprinter: the wind, and what the story has to say. It goes into
/// the first orders of a mission. A message of its own follows if the orders came without it or the news changes later.
/// </summary>
internal sealed class OrdersPrinter
{
    private const string Letterhead =
        "<i><b><smallcaps>High Command</smallcaps> to <smallcaps>Iron Nest:</smallcaps></b></i>";

    // Long enough for a restored save to put its old messages back on the paper.
    private const float SettleSeconds = 5;
    // Some missions may start without a message from High Command.
    private const float LongestWaitSeconds = 30;

    private readonly MelonLogger.Instance _log;
    private readonly HashSet<string> _reported = new();
    private string _mission = "";
    private float _missionStart;

    public OrdersPrinter(MelonLogger.Instance log) => _log = log;

    /// <summary>Call about once a second.</summary>
    public void Update(string mission)
    {
        StartMission(mission);

        if (mission.Length == 0 || !GameState.Active)
        {
            return;
        }

        List<string> news = Unreported();
        float waited = Time.unscaledTime - _missionStart;
        if (news.Count == 0 || waited < SettleSeconds)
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

        // A resumed mission has its report on the paper already.
        if (_reported.Count == 0)
        {
            foreach (string line in news.Where(line => paper.Contains(line, StringComparison.Ordinal)).ToList())
            {
                news.Remove(line);
                _reported.Add(line);
            }
        }

        if (news.Count == 0)
        {
            return;
        }

        Print(printer, news);
        Remember(news, "High Command reports");
    }

    /// <summary>Call with every message on its way to a printer.</summary>
    public void AddToOrders(Teleprinter printer, ref Il2CppSystem.Collections.Generic.IEnumerable<string> lines)
    {
        if (!GameState.Active || lines == null || printer != FindPrinter())
        {
            return;
        }

        // The first orders can come before the regular look at which mission this is.
        GameState.Refresh(isUrgent: true);
        StartMission(GameState.Mission);
        if (_mission.Length == 0 || _reported.Count > 0)
        {
            return;
        }

        List<string> news = Unreported();
        List<string> message = new();
        foreach (string part in new Il2CppSystem.Collections.Generic.List<string>(lines))
        {
            message.Add(part);
        }

        IReadOnlyList<string>? changed = WeatherReport.AddToOrders(message, news);
        if (changed == null)
        {
            return;
        }

        lines = ToGameList(changed);
        Remember(news, "High Command's orders include");
    }

    private List<string> Unreported()
    {
        List<string> news = new();
        if (GameState.CurrentStory != null)
        {
            news.AddRange(GameState.CurrentStory.Orders);
        }

        if (GameState.Mode == BallisticsMode.Full)
        {
            news.Add(WeatherReport.WindLine(GameState.Conditions));
        }

        news.RemoveAll(_reported.Contains);
        return news;
    }

    private void Remember(List<string> news, string how)
    {
        _reported.UnionWith(news);
        _log.Msg($"{how}: {string.Join(" / ", news)}");
    }

    private void StartMission(string mission)
    {
        if (mission == _mission)
        {
            return;
        }

        _mission = mission;
        _reported.Clear();
        _missionStart = Time.unscaledTime;
    }

    public static Il2CppSystem.Collections.Generic.IEnumerable<string> ToGameList(IEnumerable<string> lines)
    {
        Il2CppSystem.Collections.Generic.List<string> list = new();
        foreach (string line in lines)
        {
            list.Add(line);
        }

        return list.Cast<Il2CppSystem.Collections.Generic.IEnumerable<string>>();
    }

    public static Teleprinter FindPrinter() => Teleprinter.GetTeleprinter(Teleprinter.Teleprinters.Primary);

    public static void Print(Teleprinter printer, IEnumerable<string> news)
    {
        printer.SubmitLines("Ballistics", ToGameList(news.Prepend(Letterhead)));
        printer.TryStart();
    }
}
