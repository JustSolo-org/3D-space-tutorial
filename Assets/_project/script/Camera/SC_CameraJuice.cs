using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.VFX;


/// <summary>
/// Camera Juice - Cinemachine Impulse integration, speed-reactive FOV, space dust velocity streaks.
/// </summary>
[DisallowMultipleComponent]
[AddComponentMenu("3D Space Shooter/Camera/Camera Juice")]
public class SC_CameraJuice : MonoBehaviour
{
    [Header("Cinemachine Impulse")]
    public Unity.Cinemachine.CinemachineImpulseSource impulseSource;
    public float muzzleFlashImpulse = 0.1f;
    public float missileLaunchImpulse = 0.3f;
    public float shieldHitImpulse = 0.2f;
    public float explosionImpulse = 1f;

    [Header("Speed-Reactive FOV")]
    public Camera targetCamera;
    public float baseFOV = 75f;
    public float maxFOV = 100f;
    public float fovSpeedFactor = 0.0005f; // FOV increase per m/s
    public float fovSmoothing = 5f;

    [Header("Space Dust Streaks")]
    public VisualEffect dustVFX;
    public ParticleSystem dustParticles;
    public float minSpeedForDust = 25f;
    public float maxDustDensity = 80f;

    [Header("Chromatic Aberration Reactivity")]
    public VolumeProfile volumeProfile;
    public float damageCAIntensity = 0.45f;
    public float boostCAIntensity = 0.25f;
    public float caDecayRate = 3f;

    private float currentCA = 0f;
    private float _damageSpikeTimer = 0f;
    private int _lastHull = -1;
    private int _lastShield = -1;
    private bool _wasBoosting = false;

    private void Awake()
    {
        if (targetCamera == null) targetCamera = GetComponent<Camera>();
        if (impulseSource == null) impulseSource = GetComponent<Unity.Cinemachine.CinemachineImpulseSource>();
    }

    private void LateUpdate()
    {
        if (PlayerShipRegistry.ActiveTelemetry == null) return;

        var telemetry = PlayerShipRegistry.ActiveTelemetry.CurrentTelemetry;

        UpdateFOV(telemetry);
        UpdateDustStreaks(telemetry);
        UpdateChromaticAberration(telemetry);

        if (telemetry.isBoosting && !_wasBoosting && impulseSource != null)
        {
            impulseSource.GenerateImpulse(-transform.forward * (missileLaunchImpulse * 0.6f));
        }
        _wasBoosting = telemetry.isBoosting;
    }

    public void UpdateFOV(ShipTelemetryData telemetry)
    {
        if (targetCamera == null) return;

        float targetFOV = baseFOV + telemetry.speed * fovSpeedFactor;
        targetFOV = Mathf.Clamp(targetFOV, baseFOV, maxFOV);

        targetCamera.fieldOfView = Mathf.Lerp(targetCamera.fieldOfView, targetFOV, Time.deltaTime * fovSmoothing);
    }

    public void UpdateDustStreaks(ShipTelemetryData telemetry)
    {
        float speedFactor = Mathf.InverseLerp(minSpeedForDust, minSpeedForDust * 8f, telemetry.speed);
        if (telemetry.isBoosting) speedFactor = Mathf.Max(speedFactor, 0.75f);

        if (dustVFX != null)
        {
            dustVFX.SetFloat("SpawnRate", Mathf.Lerp(0, maxDustDensity, speedFactor));
            if (telemetry.velocity.sqrMagnitude > 0.01f)
            {
                dustVFX.SetVector3("VelocityDirection", -telemetry.velocity.normalized);
            }
        }

        if (dustParticles != null)
        {
            var emission = dustParticles.emission;
            emission.rateOverTime = Mathf.Lerp(0f, maxDustDensity, speedFactor);
            var main = dustParticles.main;
            main.startSpeed = Mathf.Lerp(8f, 45f, speedFactor);
            if (telemetry.velocity.sqrMagnitude > 0.1f)
            {
                dustParticles.transform.rotation = Quaternion.LookRotation(-telemetry.velocity.normalized);
            }
        }
    }

    public void UpdateChromaticAberration(ShipTelemetryData telemetry)
    {
        if (volumeProfile == null) return;
        if (!volumeProfile.TryGet<ChromaticAberration>(out var ca)) return;

        if (_lastHull >= 0 && (telemetry.hull < _lastHull || telemetry.shield < _lastShield))
        {
            _damageSpikeTimer = 0.25f;
        }
        _lastHull = telemetry.hull;
        _lastShield = telemetry.shield;

        float targetCA = 0.03f;
        if (_damageSpikeTimer > 0f)
        {
            _damageSpikeTimer -= Time.deltaTime;
            targetCA += damageCAIntensity;
        }
        if (telemetry.isBoosting)
        {
            targetCA += boostCAIntensity;
        }

        currentCA = Mathf.Lerp(currentCA, targetCA, Time.deltaTime * caDecayRate);
        ca.intensity.value = currentCA;
    }

    // Impulse triggers (called from weapons/VFX)
    public void TriggerMuzzleFlashImpulse(Vector3 direction)
    {
        if (impulseSource != null)
        {
            impulseSource.GenerateImpulse(direction * muzzleFlashImpulse);
        }
    }

    public void TriggerMissileLaunchImpulse(Vector3 direction)
    {
        if (impulseSource != null)
        {
            impulseSource.GenerateImpulse(direction * missileLaunchImpulse);
        }
    }

    public void TriggerShieldHitImpulse(Vector3 direction)
    {
        if (impulseSource != null)
        {
            impulseSource.GenerateImpulse(direction * shieldHitImpulse);
        }
    }

    public void TriggerExplosionImpulse(Vector3 position, float radius)
    {
        if (impulseSource != null)
        {
            impulseSource.GenerateImpulseAtPositionWithVelocity(position, Vector3.up * explosionImpulse);
        }
    }
}