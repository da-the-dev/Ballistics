using Il2Cpp;
using Il2CppFMODUnity;
using UnityEngine;

namespace Ballistics.Mod;

/// <summary>
/// The squeak of the gun's handwheels. It is a loop whose loudness the game sets from the wheel's speed, so we set the
/// same value from our crank's.
/// </summary>
internal sealed class CrankSound
{
    private const string Loop = "Rotation Cogwheel loop";
    // The crank stops between the cursor's movements, which mustn't cut the sound up.
    private const float SecondsToFallSilent = 0.15f;

    private readonly StudioEventEmitter _emitter;
    private readonly string _parameter;
    private readonly float _still;
    private readonly float _turning;
    private float _lastTurned;
    private bool _isPlaying;

    private CrankSound(StudioEventEmitter emitter, string parameter, float still, float turning)
    {
        _emitter = emitter;
        _parameter = parameter;
        _still = still;
        _turning = turning;
    }

    /// <summary>Returns null if the game's wheels, or what sets their sound, aren't there.</summary>
    public static CrankSound? Find(Transform parent)
    {
        foreach (UnityEngine.Object found in Resources.FindObjectsOfTypeAll(Il2CppInterop.Runtime.Il2CppType.Of<FMODParameterSetter>()))
        {
            FMODParameterSetter setter = found.Cast<FMODParameterSetter>();
            if (setter.targetEmitters == null)
            {
                continue;
            }

            foreach (StudioEventEmitter original in setter.targetEmitters)
            {
                if (original == null || !original.gameObject.name.StartsWith(Loop, StringComparison.Ordinal))
                {
                    continue;
                }

                StudioEventEmitter copy = Shapes.Child("Sound", parent).gameObject.AddComponent<StudioEventEmitter>();
                copy.EventReference = original.EventReference;
                GameState.Log?.Msg(
                    $"The crank squeaks like the gun's wheels: {setter.parameterName} " +
                    $"{setter.fmodParamMin} to {setter.fmodParamMax}.");
                return new CrankSound(copy, setter.parameterName, setter.fmodParamMin, setter.fmodParamMax);
            }
        }

        return null;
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

            _emitter.SetParameter(_parameter, Mathf.Lerp(_still, _turning, Mathf.Clamp01(speed)));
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
