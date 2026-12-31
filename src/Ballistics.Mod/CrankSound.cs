using Il2CppFMODUnity;
using UnityEngine;

namespace Ballistics.Mod;

/// <summary>
/// The squeak of the gun's handwheels: a loop that is silent until it is told how fast its wheel turns.
/// </summary>
internal sealed class CrankSound
{
    private const string Loop = "Rotation Cogwheel loop";
    private const string Speed = "Rotation_Motor_RPM";
    // The sound takes 0 to 4. These are a crank just moving and one going round as fast as ours does.
    private const float Slow = 0.8f;
    private const float Fast = 2.5f;
    // The crank stops between the cursor's movements, which mustn't cut the sound up.
    private const float SecondsToFallSilent = 0.15f;

    private readonly StudioEventEmitter _emitter;
    private float _lastTurned;
    private bool _isPlaying;

    private CrankSound(StudioEventEmitter emitter) => _emitter = emitter;

    /// <summary>Returns null if the game's wheels aren't there.</summary>
    public static CrankSound? Find(Transform parent)
    {
        StudioEventEmitter? copy = CalculatorItem.CopySound(Loop, parent);
        return copy == null ? null : new CrankSound(copy);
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
                _emitter.Play();
                _isPlaying = true;
            }

            _emitter.SetParameter(Speed, Mathf.Lerp(Slow, Fast, Mathf.Clamp01(speed)));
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
            _emitter.Stop();
            _isPlaying = false;
        }
    }
}
