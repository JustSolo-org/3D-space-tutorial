using System;
using UnityEngine;

/// <summary>
/// Singleton registry for the active player ship.
/// Provides event-driven binding — no FindWithTag in LateUpdate.
/// Swaps are instantaneous; HUD/camera/audio subscribe to OnShipSwapped.
/// </summary>
public static class PlayerShipRegistry
{
    private static IShipTelemetry s_activeTelemetry;
    private static ShipMountRig s_activeRig;
    private static ShipVisualProfile s_activeProfile;

    /// <summary>Currently active telemetry provider (null if no player ship).</summary>
    public static IShipTelemetry ActiveTelemetry => s_activeTelemetry;

    /// <summary>Mount rig of the active ship (null if none).</summary>
    public static ShipMountRig ActiveRig => s_activeRig;

    /// <summary>Visual profile of the active ship (null if none).</summary>
    public static ShipVisualProfile ActiveProfile => s_activeProfile;

    /// <summary>True when a player ship is registered.</summary>
    public static bool HasActiveShip => s_activeTelemetry != null;

    /// <summary>
    /// Transform of the active player ship (null if none).
    /// Preferred over FindWithTag("Player") for performance.
    /// </summary>
    public static Transform PlayerTransform => s_activeTelemetry is MonoBehaviour mb ? mb.transform : null;

    /// <summary>
    /// Rigidbody of the active player ship (null if none).
    /// </summary>
    public static Rigidbody PlayerRigidbody
    {
        get
        {
            if (s_activeTelemetry is MonoBehaviour mb)
            {
                return mb.GetComponent<Rigidbody>();
            }
            return null;
        }
    }

    /// <summary>
    /// Fired when the active ship changes (including first registration and unregistration).
    /// New telemetry/rig/profile are already set when this fires.
    /// </summary>
    public static event Action OnShipSwapped;

    /// <summary>
    /// Fired when a new player ship is registered (including first registration).
    /// </summary>
    public static event Action<ShipControl> OnPlayerRegistered;

    /// <summary>
    /// Register a new active player ship. Call from ShipControl.OnEnable or similar.
    /// </summary>
    public static void Register(IShipTelemetry telemetry, ShipMountRig rig, ShipVisualProfile profile)
    {
        if (telemetry == null) throw new ArgumentNullException(nameof(telemetry));

        bool wasDifferent = s_activeTelemetry != telemetry;

        s_activeTelemetry = telemetry;
        s_activeRig = rig;
        s_activeProfile = profile;

        if (wasDifferent)
        {
            OnShipSwapped?.Invoke();
        }

        // Notify mission manager and other systems
        if (telemetry is ShipControl shipControl)
        {
            OnPlayerRegistered?.Invoke(shipControl);
        }
    }

    /// <summary>
    /// Unregister the active ship (call from OnDisable/OnDestroy).
    /// Only unregisters if the provided telemetry matches the current active one.
    /// </summary>
    public static void Unregister(IShipTelemetry telemetry)
    {
        if (s_activeTelemetry == telemetry)
        {
            s_activeTelemetry = null;
            s_activeRig = null;
            s_activeProfile = null;
            OnShipSwapped?.Invoke();
        }
    }

    /// <summary>
    /// Force-clear the registry (editor/playmode transition safety).
    /// </summary>
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    internal static void Clear()
    {
        s_activeTelemetry = null;
        s_activeRig = null;
        s_activeProfile = null;
        OnShipSwapped = null;
        OnPlayerRegistered = null;
    }
}