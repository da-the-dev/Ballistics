using Il2CppFMOD.Studio;
using Il2CppFMODUnity;
using UnityEngine;

namespace Ballistics.Mod;

/// <summary>
/// The squeak of the gun's range and bearing wheels: a loop that is told how fast its wheel turns.
/// </summary>
internal sealed class CrankSound
{
    // The wheels' own sound object, and the setting the game gives it, from 0 to 1.
    private const string Wheel = "sfx_valve_rotate";
    private const string Speed = "Speed";
    // A crank just moving still has to be heard.
    private const float Slow = 0.3f;
    private const float Fast = 1;
    // The crank stops between the cursor's movements, which mustn't cut the sound up.
    private const float SecondsToFallSilent = 0.15f;

    private readonly Transform _place;
    private EventInstance _sound;
    private float _lastTurned;
    private bool _isPlaying;

    private readonly Il2CppFMOD.GUID _event;

    private CrankSound(Il2CppFMOD.GUID sound, Transform place)
    {
        _event = sound;
        _place = place;
    }

    /// <summary>Returns null if the game's wheels aren't there.</summary>
    /// <param name="place">Where the sound comes from.</param>
    public static CrankSound? Find(Transform place)
    {
        foreach (UnityEngine.Object found in Resources.FindObjectsOfTypeAll(Il2CppInterop.Runtime.Il2CppType.Of<StudioEventEmitter>()))
        {
            StudioEventEmitter emitter = found.Cast<StudioEventEmitter>();
            if (emitter.gameObject.name == Wheel)
            {
                return new CrankSound(emitter.EventReference.Guid, place);
            }
        }

        return null;
    }

    /// <summary>The speed the sound has been given, or 0 while it is silent.</summary>
    public float Heard
    {
        get
        {
            if (!_isPlaying)
            {
                return 0;
            }

            _sound.getParameterByName(Speed, out float speed);
            return speed;
        }
    }

    /// <summary>Call every frame.</summary>
    /// <param name="speed">How fast the crank is going, from 0 to 1.</param>
    public void Update(float speed)
    {
        if (speed > 0)
        {
            _lastTurned = Time.unscaledTime;
            if (!_isPlaying)
            {
                // A change of scene can take the sound away with it.
                if (!_sound.isValid())
                {
                    _sound = RuntimeManager.CreateInstance(_event);
                }

                _sound.set3DAttributes(RuntimeUtils.To3DAttributes(_place.position));
                _sound.start();
                _isPlaying = true;
            }

            _sound.set3DAttributes(RuntimeUtils.To3DAttributes(_place.position));
            _sound.setParameterByName(Speed, Mathf.Lerp(Slow, Fast, Mathf.Clamp01(speed)));
        }
        else if (_isPlaying && Time.unscaledTime - _lastTurned > SecondsToFallSilent)
        {
            Stop();
        }
    }

    public void Stop()
    {
        if (_isPlaying)
        {
            _sound.stop(Il2CppFMOD.Studio.STOP_MODE.ALLOWFADEOUT);
            _isPlaying = false;
        }
    }
}
