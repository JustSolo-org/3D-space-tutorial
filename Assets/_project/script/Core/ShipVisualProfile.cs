using UnityEngine;

/// <summary>
/// ScriptableObject defining per-ship visual and audio identity.
/// Assigned via ShipDataSo or directly on ShipControl.
/// All VFX prefabs should be URP-compatible (VFX Graph or Particle System).
/// All AudioClips should be 3D-spatial ready (stereo/mono, not ambisonic).
/// </summary>
[CreateAssetMenu(fileName = "ShipVisualProfile", menuName = "3D Space Shooter/Ship Visual Profile", order = 10)]
public class ShipVisualProfile : ScriptableObject
{
    [Header("Color Identity")]
    [Tooltip("Primary blaster/plasma color (core + sheath).")]
    public Color blasterColor = new Color(0.2f, 0.8f, 1f, 1f);      // Cyan-blue default

    [Tooltip("Missile plume/explosion color.")]
    public Color missileColor = new Color(1f, 0.4f, 0.1f, 1f);       // Orange-red default

    [Tooltip("Engine ion trail color.")]
    public Color engineColor = new Color(0.1f, 0.6f, 1f, 1f);        // Blue default

    [Tooltip("Shield ripple/hit color.")]
    public Color shieldColor = new Color(0f, 0.9f, 1f, 1f);          // Electric cyan default

    [Header("VFX Prefabs (VFX Graph preferred)")]
    [Tooltip("Muzzle flash VFX spawned per shot.")]
    public GameObject blasterMuzzleVFX;

    [Tooltip("Impact VFX when blaster bolt hits shield.")]
    public GameObject blasterImpactShieldVFX;

    [Tooltip("Impact VFX when blaster bolt hits hull.")]
    public GameObject blasterImpactHullVFX;

    [Tooltip("Missile plume VFX (2-stage: eject -> sustain).")]
    public GameObject missilePlumeVFX;

    [Tooltip("Missile detonation VFX.")]
    public GameObject missileExplosionVFX;

    [Tooltip("Engine trail VFX (throttle-driven, includes heat haze).")]
    public GameObject engineTrailVFX;

    [Tooltip("Optional extra VFX for afterburner/boost state.")]
    public GameObject engineBoostVFX;

    [Tooltip("Shield hit ripple VFX (localized at hit point).")]
    public GameObject shieldHitVFX;

    [Tooltip("Shield break VFX (full dome shatter).")]
    public GameObject shieldBreakVFX;

    [Header("SFX Clips (Layered Playback)")]
    [Tooltip("Blaster fire: transient layer (punchy click).")]
    public AudioClip blasterFireTransient;

    [Tooltip("Blaster fire: sub-bass layer (weight).")]
    public AudioClip blasterFireSub;

    [Tooltip("Blaster fire: tail/echo layer (space resonance).")]
    public AudioClip blasterFireTail;

    [Tooltip("Blaster overheat warning.")]
    public AudioClip blasterOverheatSFX;

    [Tooltip("Missile eject clunk (cold gas).")]
    public AudioClip missileEjectSFX;

    [Tooltip("Missile motor ignition roar.")]
    public AudioClip missileIgnitionSFX;

    [Tooltip("Missile sustain thrust loop (3D, pitch-modulated).")]
    public AudioClip missileThrustLoopSFX;

    [Tooltip("Missile detonation: sub layer.")]
    public AudioClip missileExplosionSub;

    [Tooltip("Missile detonation: body layer.")]
    public AudioClip missileExplosionBody;

    [Tooltip("Missile detonation: crackle/debris layer.")]
    public AudioClip missileExplosionCrackle;

    [Tooltip("Engine idle turbine hum (loop).")]
    public AudioClip engineIdleSFX;

    [Tooltip("Engine thrust loop (pitch/volume ∝ throttle).")]
    public AudioClip engineThrustSFX;

    [Tooltip("Afterburner/boost ignition boom.")]
    public AudioClip engineBoostIgnitionSFX;

    [Tooltip("Afterburner/boost sustain roar (layered).")]
    public AudioClip engineBoostSFX;

    [Tooltip("Shield hit zap/crackle (pitch ∝ damage).")]
    public AudioClip shieldHitSFX;

    [Tooltip("Shield break power-down.")]
    public AudioClip shieldBreakSFX;

    [Tooltip("Shield recharge hum sweep.")]
    public AudioClip shieldRechargeSFX;

    [Header("VFX Graph Property Names (for auto-wiring)")]
    [Tooltip("VFX Graph exposed property name for blaster color.")]
    public string blasterColorProperty = "BlasterColor";

    [Tooltip("VFX Graph exposed property name for engine color.")]
    public string engineColorProperty = "EngineColor";

    [Tooltip("VFX Graph exposed property name for missile color.")]
    public string missileColorProperty = "MissileColor";

    [Tooltip("VFX Graph exposed property name for shield color.")]
    public string shieldColorProperty = "ShieldColor";

    [Tooltip("VFX Graph exposed property name for throttle (0..1).")]
    public string throttleProperty = "Throttle";

    [Tooltip("VFX Graph exposed property name for afterburner (0/1).")]
    public string afterburnerProperty = "Afterburner";
}