using Il2CppFMOD.Studio;
using Il2CppFMODUnity;
using UnityEngine;

namespace Ballistics.Mod;

/// <summary>
/// The squeak of the gun's handwheels: a loop that is silent until it is told how fast its wheel turns.
/// </summary>
internal sealed class CrankSound
{
    private const string Loop = "event:/Old/Others/SFX_Rotation_CogWheel_Loop";
    private const string Speed = "Rotation_Motor_RPM";
    // The sound takes 0 to 4. These are a crank just moving and one going round as fast as ours does.
    private const float Slow = 0.8f;
    private const float Fast = 2.5f;
    // The crank stops between the cursor's movements, which mustn't cut the sound up.
    private const float SecondsToFallSilent = 0.15f;

    private readonly Transform _place;
    private EventInstance _sound;
    private float _lastTurned;
    private bool _isPlaying;

    /// <param name="place">Where the sound comes from.</param>
    public CrankSound(Transform place) => _place = place;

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
                    _sound = RuntimeManager.CreateInstance(Loop);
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
