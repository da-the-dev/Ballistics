using Il2CppFMOD.Studio;
using Il2CppFMODUnity;
using MelonLoader;
using UnityEngine;

namespace Ballistics.Mod;

/// <summary>Temporary, to find the squeak of the gun's handwheels: logs every sound as it starts and stops.</summary>
internal sealed class SoundList
{
    private const float Every = 0.2f;

    private readonly MelonLogger.Instance _log;
    private readonly Dictionary<string, string> _playing = new();
    private float _next;

    public SoundList(MelonLogger.Instance log) => _log = log;

    public void Update()
    {
        if (Time.unscaledTime < _next)
        {
            return;
        }

        _next = Time.unscaledTime + Every;
        Dictionary<string, string> now = new();
        RuntimeManager.StudioSystem.getBankList(out var banks);
        foreach (Bank bank in banks)
        {
            bank.getEventList(out var events);
            foreach (EventDescription description in events)
            {
                Note(description, now);
            }
        }

        foreach (string gone in _playing.Keys.Where(key => !now.ContainsKey(key)))
        {
            _log.Msg($"SOUND stops {gone}");
        }

        _playing.Clear();
        foreach ((string key, string values) in now)
        {
            _playing[key] = values;
        }
    }

    private void Note(EventDescription description, Dictionary<string, string> now)
    {
        description.getInstanceCount(out int count);
        if (count == 0)
        {
            return;
        }

        description.getInstanceList(out var instances);
        foreach (EventInstance instance in instances)
        {
            instance.getPlaybackState(out PLAYBACK_STATE state);
            if (state == PLAYBACK_STATE.STOPPED)
            {
                continue;
            }

            description.getPath(out string path);
            string key = $"{path} #{instance.handle}";
            instance.getVolume(out float volume);
            string values = $"volume={volume:0.0} {ValuesOf(description, instance)}";
            now[key] = values;
            if (!_playing.TryGetValue(key, out string? before) || before != values)
            {
                _log.Msg($"SOUND {key} state={state} {values}");
            }
        }
    }

    private static string ValuesOf(EventDescription description, EventInstance instance)
    {
        description.getParameterDescriptionCount(out int count);
        List<string> values = new();
        for (int index = 0; index < count; index++)
        {
            description.getParameterDescriptionByIndex(index, out var parameter);
            instance.getParameterByID(parameter.id, out float value);
            values.Add($"{(string)parameter.name}={value:0.0}");
        }

        return string.Join(" ", values);
    }
}
