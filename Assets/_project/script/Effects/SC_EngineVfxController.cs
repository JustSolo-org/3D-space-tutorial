using UnityEngine;

/// <summary>
/// Drives a multi-layered Star Citizen style thruster rig:
/// - SC_EnginePlume cone shader (throttle + boost Mach diamonds)
/// - SC_EngineHeatHaze distortion cone
/// - Ion particle emitter + TrailRenderer ribbon
/// - Nozzle core glow quad + dynamic aft bounce PointLight
/// </summary>
public class SC_EngineVfxController : MonoBehaviour
{
    [Header("Shader Renderers")]
    [SerializeField] private Renderer _plumeRenderer;
    [SerializeField] private Renderer _heatHazeRenderer;
    [SerializeField] private Renderer _nozzleGlowRenderer;

    [Header("Particles & Ribbon")]
    [SerializeField] private ParticleSystem _ionParticles;
    [SerializeField] private ParticleSystem _bubbleTrailParticles;
    [SerializeField] private TrailRenderer _trailRibbon;
    [SerializeField] private Light _aftPointLight;

    [Header("3D Bubble Boost Tuning")]
    [SerializeField] private bool _useOrangeLowPolyFlame = true;
    [SerializeField] private bool _plumeLengthAlongZ = true;
    [SerializeField] private bool _enableBubbleMeshParticles = false;
    [SerializeField] private float _bubbleCruiseRate = 14f;
    [SerializeField] private float _bubbleBoostRate = 52f;
    [SerializeField] private int _bubbleIgnitionBurstCount = 16;
    [SerializeField] private float _plumeBoostLengthMultiplier = 1.55f;
    [SerializeField] private float _plumeBoostWidthMultiplier = 1.18f;

    [Header("Tuning")]
    [SerializeField] private float _baseLightIntensity = 4.5f;
    [SerializeField] private float _boostLightMultiplier = 2.4f;
    [SerializeField] private float _baseLightRange = 14f;
    [SerializeField] private float _baseEmissionRate = 35f;
    [SerializeField] private float _boostEmissionMultiplier = 2.8f;

    private MaterialPropertyBlock _plumeMpb;
    private MaterialPropertyBlock _hazeMpb;
    private MaterialPropertyBlock _glowMpb;

    private float _smoothedThrottle;
    private float _smoothedBoost;
    private bool _wasBoosting;
    private float _boostPulseTimer;
    private Vector3 _basePlumeScale = Vector3.one;
    private Color _engineColor = new Color(0.2f, 0.72f, 1f, 1f);

    private static readonly int PropThrottle = Shader.PropertyToID("_Throttle");
    private static readonly int PropAfterburner = Shader.PropertyToID("_Afterburner");
    private static readonly int PropCoreColor = Shader.PropertyToID("_CoreColor");
    private static readonly int PropOuterColor = Shader.PropertyToID("_OuterColor");
    private static readonly int PropBoostColor = Shader.PropertyToID("_BoostColor");
    private static readonly int PropIntensity = Shader.PropertyToID("_Intensity");
    private static readonly int PropBaseColor = Shader.PropertyToID("_BaseColor");
    private static readonly int PropColor = Shader.PropertyToID("_Color");

    private float _baseTrailWidth = 0.25f;

    private void Awake()
    {
        _plumeMpb = new MaterialPropertyBlock();
        _hazeMpb = new MaterialPropertyBlock();
        _glowMpb = new MaterialPropertyBlock();

        if (_trailRibbon != null)
        {
            _baseTrailWidth = _trailRibbon.widthMultiplier;
        }
        if (_plumeRenderer != null)
        {
            _basePlumeScale = _plumeRenderer.transform.localScale;
        }
    }

    private void OnEnable()
    {
        if (_trailRibbon != null)
        {
            _trailRibbon.Clear();
        }
    }

    public void SetEngineColor(Color color)
    {
        _engineColor = color;
    }

    public void SetThrust(float throttle, bool isBoosting, Color? overrideColor = null)
    {
        if (overrideColor.HasValue)
        {
            _engineColor = overrideColor.Value;
        }

        if (_plumeMpb == null) _plumeMpb = new MaterialPropertyBlock();
        if (_hazeMpb == null) _hazeMpb = new MaterialPropertyBlock();
        if (_glowMpb == null) _glowMpb = new MaterialPropertyBlock();

        float targetThrottle = Mathf.Clamp01(throttle);
        bool boostEngaged = isBoosting && targetThrottle > 0.05f;
        float targetBoost = boostEngaged ? 1f : 0f;

        if (boostEngaged && !_wasBoosting)
        {
            _boostPulseTimer = 0.25f;
            if (_enableBubbleMeshParticles && _bubbleTrailParticles != null)
            {
                _bubbleTrailParticles.Emit(_bubbleIgnitionBurstCount);
            }
        }
        _wasBoosting = boostEngaged;

        float dt = Mathf.Max(Time.deltaTime, 0.0001f);
        _smoothedThrottle = Mathf.Lerp(_smoothedThrottle, targetThrottle, dt * 10f);
        _smoothedBoost = Mathf.Lerp(_smoothedBoost, targetBoost, dt * 8f);
        if (_boostPulseTimer > 0f) _boostPulseTimer = Mathf.Max(0f, _boostPulseTimer - dt);

        // 1. Plume mesh + animated boost stretch/flicker + shader properties
        if (_plumeRenderer != null)
        {
            bool visible = _smoothedThrottle > 0.02f || _smoothedBoost > 0.02f;
            _plumeRenderer.enabled = visible;
            if (visible)
            {
                float pulse = 1f + Mathf.Sin(Time.time * 38f) * (0.06f + 0.09f * _smoothedBoost);
                float ignitionPunch = 1f + (_boostPulseTimer / 0.25f) * 0.28f;
                float wMul = Mathf.Lerp(0.72f, 1f, _smoothedThrottle) * Mathf.Lerp(1f, _plumeBoostWidthMultiplier, _smoothedBoost) * ignitionPunch;
                float lMul = Mathf.Lerp(0.50f, 1f, _smoothedThrottle) * Mathf.Lerp(1f, _plumeBoostLengthMultiplier, _smoothedBoost) * pulse;
                _plumeRenderer.transform.localScale = _plumeLengthAlongZ
                    ? new Vector3(_basePlumeScale.x * wMul, _basePlumeScale.y * wMul, _basePlumeScale.z * lMul)
                    : new Vector3(_basePlumeScale.x * wMul, _basePlumeScale.y * lMul, _basePlumeScale.z * wMul);

                _plumeRenderer.GetPropertyBlock(_plumeMpb);
                _plumeMpb.SetFloat(PropThrottle, _smoothedThrottle);
                _plumeMpb.SetFloat(PropAfterburner, _smoothedBoost);
                if (_useOrangeLowPolyFlame)
                {
                    _plumeMpb.SetColor(PropCoreColor, new Color(3.0f, 1.85f, 0.55f, 1f));
                    _plumeMpb.SetColor(PropOuterColor, new Color(2.3f, 0.24f, 0.02f, 1f));
                    _plumeMpb.SetColor(PropBoostColor, new Color(3.6f, 0.52f, 0.06f, 1f));
                }
                else
                {
                    _plumeMpb.SetColor(PropCoreColor, Color.Lerp(_engineColor * 2.2f, new Color(2.4f, 3.0f, 4.0f, 1f), 0.55f + 0.35f * _smoothedBoost));
                    _plumeMpb.SetColor(PropOuterColor, _engineColor * 2.2f);
                    _plumeMpb.SetColor(PropBoostColor, Color.Lerp(_engineColor, new Color(0.55f, 0.95f, 1f, 1f), 0.5f) * 3.6f);
                }
                _plumeRenderer.SetPropertyBlock(_plumeMpb);
            }
        }

        // 2. Heat haze distortion shell
        if (_heatHazeRenderer != null)
        {
            float hazeStrength = (_smoothedThrottle * 0.6f + _smoothedBoost * 0.9f);
            _heatHazeRenderer.enabled = hazeStrength > 0.05f;
            if (_heatHazeRenderer.enabled)
            {
                _heatHazeRenderer.GetPropertyBlock(_hazeMpb);
                _hazeMpb.SetFloat(PropIntensity, hazeStrength);
                _heatHazeRenderer.SetPropertyBlock(_hazeMpb);
            }
        }

        // 3. Nozzle core glow sprite/quad
        if (_nozzleGlowRenderer != null)
        {
            float glowScale = Mathf.Lerp(0.35f, 1.0f, _smoothedThrottle) + _smoothedBoost * 0.45f;
            _nozzleGlowRenderer.transform.localScale = Vector3.one * glowScale;
            _nozzleGlowRenderer.GetPropertyBlock(_glowMpb);
            Color hdrGlow = _engineColor * (1.2f + _smoothedThrottle * 1.8f + _smoothedBoost * 2.4f);
            hdrGlow.a = Mathf.Clamp01(0.25f + _smoothedThrottle * 0.65f + _smoothedBoost * 0.35f);
            _glowMpb.SetColor(PropBaseColor, hdrGlow);
            _glowMpb.SetColor(PropColor, hdrGlow);
            _nozzleGlowRenderer.SetPropertyBlock(_glowMpb);
        }

        // 4. Ion particles
        if (_ionParticles != null)
        {
            var emission = _ionParticles.emission;
            float rate = _baseEmissionRate * _smoothedThrottle * (1f + _smoothedBoost * _boostEmissionMultiplier);
            emission.rateOverTime = rate;
            var main = _ionParticles.main;
            main.startSpeed = Mathf.Lerp(4f, 18f, _smoothedThrottle) * (1f + _smoothedBoost * 0.8f);
            main.startColor = Color.Lerp(_engineColor, Color.white, 0.35f + _smoothedBoost * 0.45f);
        }

        // 4b. Optional 3D icosphere bubble particles (disabled when using slipstream shockwave shell)
        if (_bubbleTrailParticles != null)
        {
            var bEmission = _bubbleTrailParticles.emission;
            float bRate = (_enableBubbleMeshParticles && _smoothedThrottle > 0.05f)
                ? Mathf.Lerp(_bubbleCruiseRate * _smoothedThrottle, _bubbleBoostRate, _smoothedBoost)
                : 0f;
            bEmission.rateOverTime = bRate;

            var bMain = _bubbleTrailParticles.main;
            bMain.startSpeed = Mathf.Lerp(6f, 14f, _smoothedThrottle) * (1f + _smoothedBoost * 0.85f);
            bMain.startSize = new ParticleSystem.MinMaxCurve(
                Mathf.Lerp(0.24f, 0.42f, _smoothedThrottle) * (1f + _smoothedBoost * 0.55f),
                Mathf.Lerp(0.45f, 0.72f, _smoothedThrottle) * (1f + _smoothedBoost * 0.65f));
            bMain.startColor = Color.Lerp(_engineColor * 1.4f, new Color(0.75f, 0.98f, 1.3f, 1f), 0.3f + _smoothedBoost * 0.55f);
        }

        // 5. Trail ribbon
        if (_trailRibbon != null)
        {
            _trailRibbon.emitting = _smoothedThrottle > 0.08f;
            _trailRibbon.widthMultiplier = _baseTrailWidth * (0.5f + 0.6f * _smoothedThrottle + 0.7f * _smoothedBoost);
            Color c = _engineColor * (1.2f + _smoothedBoost * 1.4f);
            c.a = Mathf.Clamp01(0.25f + _smoothedThrottle * 0.5f + _smoothedBoost * 0.25f);
            _trailRibbon.startColor = c;
            Color endC = _engineColor * 0.4f;
            endC.a = 0f;
            _trailRibbon.endColor = endC;
        }

        // 6. Dynamic aft bounce light
        if (_aftPointLight != null)
        {
            float intensity = _baseLightIntensity * _smoothedThrottle * (1f + _smoothedBoost * (_boostLightMultiplier - 1f));
            _aftPointLight.enabled = intensity > 0.08f;
            _aftPointLight.intensity = intensity;
            _aftPointLight.range = _baseLightRange * (0.6f + 0.4f * _smoothedThrottle + 0.35f * _smoothedBoost);
            _aftPointLight.color = Color.Lerp(_engineColor, Color.white, 0.25f + _smoothedBoost * 0.25f);
        }
    }
}
