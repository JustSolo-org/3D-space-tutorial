using System;
using UnityEngine;

/// <summary>
/// Interface for ship telemetry data publication. Implement on ShipControl or any ship controller.
/// Consumers (HUD, cameras, audio) subscribe to OnTelemetryUpdate for zero-GC, frame-accurate data.
/// </summary>
public interface IShipTelemetry
{
    /// <summary>
    /// Fired once per LateUpdate with current telemetry snapshot.
    /// Subscribers should cache the struct; it is a readonly value type.
    /// </summary>
    event Action<ShipTelemetryData> OnTelemetryUpdate;

    /// <summary>
    /// Current telemetry snapshot (for late joiners).
    /// </summary>
    ShipTelemetryData CurrentTelemetry { get; }

    /// <summary>
    /// The visual profile assigned to this ship (colors, VFX prefabs, SFX clips).
    /// </summary>
    ShipVisualProfile VisualProfile { get; }

    /// <summary>
    /// The mount rig describing hardpoints, nozzles, and bounds.
    /// </summary>
    ShipMountRig MountRig { get; }
}

/// <summary>
/// Zero-GC telemetry payload. All fields are readonly; pass by value.
/// Designed for Battlefield 6 / Ace Combat 8 grade HUD consumption.
/// </summary>
public readonly struct ShipTelemetryData
{
    /// <summary>World-space velocity vector (m/s).</summary>
    public readonly Vector3 velocity;

    /// <summary>Speed magnitude (m/s).</summary>
    public readonly float speed;

    /// <summary>Speed in MACH (assuming 343 m/s at sea level; space uses arbitrary scale).</summary>
    public readonly float mach;

    /// <summary>Normalized throttle 0..1 (afterburner >1 handled via isBoosting).</summary>
    public readonly float throttle;

    /// <summary>True when afterburner/boost is active.</summary>
    public readonly bool isBoosting;

    /// <summary>Current G-load (magnitude of proper acceleration / 9.81).</summary>
    public readonly float gLoad;

    /// <summary>Euler angles (degrees) for pitch ladder.</summary>
    public readonly float pitch;
    public readonly float roll;
    public readonly float yaw;

    /// <summary>Current hull hitpoints.</summary>
    public readonly int hull;
    public readonly int maxHull;

    /// <summary>Current shield hitpoints.</summary>
    public readonly int shield;
    public readonly int maxShield;

    /// <summary>Capacitor/energy 0..1 (for blaster heat, boost energy, etc.).</summary>
    public readonly float capacitor;

    /// <summary>Engine/weapon heat 0..1.</summary>
    public readonly float heat;

    /// <summary>True if sensors are jammed.</summary>
    public readonly bool jammed;

    /// <summary>Missiles remaining in magazine.</summary>
    public readonly int missiles;
    public readonly int maxMissiles;

    /// <summary>Missile reloads available.</summary>
    public readonly int reloads;

    /// <summary>Currently locked target transform (null if none).</summary>
    public readonly Transform lockedTarget;

    /// <summary>Closure rate to locked target (m/s, negative = closing).</summary>
    public readonly float closureRate;

    /// <summary>World-space forward vector (bore sight).</summary>
    public readonly Vector3 forward;

    /// <summary>World-space up vector.</summary>
    public readonly Vector3 up;

    /// <summary>World-space right vector.</summary>
    public readonly Vector3 right;

    public ShipTelemetryData(
        Vector3 velocity, float speed, float mach, float throttle, bool isBoosting, float gLoad,
        float pitch, float roll, float yaw,
        int hull, int maxHull, int shield, int maxShield,
        float capacitor, float heat, bool jammed,
        int missiles, int maxMissiles, int reloads,
        Transform lockedTarget, float closureRate,
        Vector3 forward, Vector3 up, Vector3 right)
    {
        this.velocity = velocity;
        this.speed = speed;
        this.mach = mach;
        this.throttle = throttle;
        this.isBoosting = isBoosting;
        this.gLoad = gLoad;
        this.pitch = pitch;
        this.roll = roll;
        this.yaw = yaw;
        this.hull = hull;
        this.maxHull = maxHull;
        this.shield = shield;
        this.maxShield = maxShield;
        this.capacitor = capacitor;
        this.heat = heat;
        this.jammed = jammed;
        this.missiles = missiles;
        this.maxMissiles = maxMissiles;
        this.reloads = reloads;
        this.lockedTarget = lockedTarget;
        this.closureRate = closureRate;
        this.forward = forward;
        this.up = up;
        this.right = right;
    }
}