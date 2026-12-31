using Il2Cpp;
using Il2CppInterop.Runtime;
using MelonLoader;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.InputSystem;

namespace Ballistics.Mod;

/// <summary>
/// A station for working by hand, beside the artillery computer: stand there and press E, and the view holds on the
/// firing tables, the calculator and the guide. It is a copy of the computer's own station with its camera turned on
/// our things.
/// </summary>
internal sealed class Station
{
    private const string ConsoleName = "Artillery Computer Console";

    // Where the view is from and what it looks at, and the floor you stand on to use it. The computer's own station
    // ends just to the left, and only the multiplayer card desk would be in the way on the right.
    private static readonly Vector3 CameraPlace = new(-2.66f, 0.04f, -15.90f);
    private static readonly Vector3 CameraTarget = new(-3.62f, -0.17f, -15.90f);
    private static readonly Vector3 StandingPlace = new(-3.14f, -1.06f, -15.66f);
    private static readonly Vector3 StandingSize = new(0.9f, 2.2f, 0.95f);

    private readonly MelonLogger.Instance _log;
    private readonly HandBook _book;
    private BoxCollider? _floor;
    private GameObject? _station;
    private float _nextBuild;
    private bool _hasWarned;

    public Station(MelonLogger.Instance log, HandBook book)
    {
        _log = log;
        _book = book;
    }

    /// <summary>The station's trigger, or null before it is built.</summary>
    public CameraZoneTrigger? Trigger => _station == null ? null : _station.GetComponentInChildren<CameraZoneTrigger>(true);

    public static Vector3 ViewFrom => CameraPlace;

    public static Vector3 ViewAt => CameraTarget;

    /// <summary>Call every frame.</summary>
    /// <param name="isAvailable">True while a mission runs.</param>
    public void Update(bool isAvailable)
    {
        // A scene change can destroy it, and then it equals null again.
        if (_station == null)
        {
            if (isAvailable && Time.unscaledTime >= _nextBuild)
            {
                _nextBuild = Time.unscaledTime + 2;
                Build();
            }

            return;
        }

        if (_station.activeSelf != isAvailable)
        {
            _station.SetActive(isAvailable);
        }

        WaitForTheBook(isAvailable);
    }

    // With the book left on the map the station can't be entered, and pressing E there says why.
    private void WaitForTheBook(bool isAvailable)
    {
        if (_floor == null)
        {
            return;
        }

        _floor.enabled = !_book.IsSetDown;
        Keyboard keyboard = Keyboard.current;
        Camera camera = Camera.main;
        if (!isAvailable || !_book.IsSetDown || keyboard == null || camera == null || !keyboard.eKey.wasPressedThisFrame)
        {
            return;
        }

        Vector3 away = camera.transform.position - StandingPlace;
        if (Math.Abs(away.x) <= StandingSize.x / 2 && Math.Abs(away.z) <= StandingSize.z / 2)
        {
            _book.MissIt();
        }
    }

    private void Build()
    {
        CameraZoneTrigger? computer = FindComputerStation();
        if (computer == null || computer.zoneCamera == null)
        {
            if (!_hasWarned)
            {
                _hasWarned = true;
                _log.Warning("The computer's station was not found, so there is none for working by hand.");
            }

            return;
        }

        // Built switched off, so that the copy doesn't start up while it still points at the computer's camera.
        GameObject station = new("Ballistics station");
        station.SetActive(false);
        station.transform.SetParent(computer.transform.parent, false);

        GameObject camera = UnityEngine.Object.Instantiate(computer.zoneCamera, station.transform, false);
        // The game eases into and out of a camera of this name, and cuts to any other.
        camera.name = "Zone Camera";
        camera.transform.position = CameraPlace;
        camera.transform.rotation = Quaternion.LookRotation(CameraTarget - CameraPlace, Vector3.up);

        GameObject zone = UnityEngine.Object.Instantiate(computer.gameObject, station.transform, false);
        zone.name = "Ballistics station zone";
        zone.transform.position = StandingPlace;
        zone.transform.rotation = Quaternion.identity;
        zone.transform.localScale = Vector3.one;
        BoxCollider floor = zone.GetComponent<BoxCollider>();
        // The story switches the computer's off while the computer is under canvas, and this is a copy of it.
        floor.enabled = true;
        _floor = floor;
        floor.center = Vector3.zero;
        floor.size = StandingSize;
        MeshRenderer marker = zone.GetComponent<MeshRenderer>();
        if (marker != null)
        {
            marker.enabled = false;
        }

        CameraZoneTrigger trigger = zone.GetComponent<CameraZoneTrigger>();
        trigger.zoneCamera = camera;
        // What the computer's station switches on and off is the computer's business.
        trigger.onConsoleActivated = new UnityEvent();
        trigger.onConsoleDeactivated = new UnityEvent();

        station.SetActive(true);
        _station = station;
        _log.Msg("A station for working by hand is to the right of the artillery computer. Press E there.");
    }

    private static CameraZoneTrigger? FindComputerStation()
    {
        foreach (UnityEngine.Object found in Resources.FindObjectsOfTypeAll(Il2CppType.Of<CameraZoneTrigger>()))
        {
            CameraZoneTrigger trigger = found.Cast<CameraZoneTrigger>();
            Transform parent = trigger.transform.parent;
            if (trigger.gameObject.scene.IsValid() && parent != null && parent.name == ConsoleName)
            {
                return trigger;
            }
        }

        return null;
    }
}
