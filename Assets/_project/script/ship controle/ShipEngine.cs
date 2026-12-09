using UnityEngine;
using UnityEngine.VFX;

/// <summary>
/// Ship engine with continuous throttle (0..1) and afterburner/boost support.
/// Drives SC_EngineVfxController (prefab plume/Mach diamonds/heat-haze/trail/light),
/// optional VFX Graph, and layered 3D pooled audio.
/// </summary>
public class ShipEngine : MonoBehaviour
{
    [Header("Legacy Fallback")]
    [SerializeField] private GameObject _thruster;

    [Header("Prefab VFX Controller (Recommended)")]
    [SerializeField] private SC_EngineVfxController _vfxController;

    [Header("VFX Graph (Optional)")]
    [SerializeField] private VisualEffect _engineTrailVFX;
    [SerializeField] private VisualEffect _engineBoostVFX;

    [Header("VFX Property Names")]
    [SerializeField] private string _throttleProperty = "Throttle";
    [SerializeField] private string _afterburnerProperty = "Afterburner";
    [SerializeField] private string _engineColorProperty = "EngineColor";

    [Header("Audio (Optional Overrides)")]
    [SerializeField] private AudioClip _engineIdleClip;
    [SerializeField] private AudioClip _engineThrustClip;
    [SerializeField] private AudioClip _engineBoostIgnitionClip;
    [SerializeField] private AudioClip _engineBoostClip;

    [Header("Lighting")]
    [SerializeField] private Light _engineLight;

    private IMovementControls _shipMovementControls;
    private Rigidbody _rigidbody;
    private ShipVisualProfile _visualProfile;
    private float _thrustForce;
    private bool _prevBoosting;
    private float _boostVolume;
    private bool _isQuitting;
    private bool _useManualThrust;
    private float _manualThrottle;
    private bool _manualBoost;

    private bool _initialized;

    public bool IsManualBoosting => _useManualThrust && _manualBoost;

    public void SetManualThrust(float throttle, bool isBoosting = false)
    {
        _useManualThrust = true;
        _manualThrottle = Mathf.Clamp01(throttle);
        _manualBoost = isBoosting;
    }

    private AudioSource _idleSource;
    private AudioSource _thrustSource;
    private AudioSource _boostSource;
    private Light _dynamicLight;

    private int _throttlePropId;
    private int _afterburnerPropId;
    private int _colorPropId;

    private bool ThrusterEnable => !Mathf.Approximately(0f, _shipMovementControls?.ThrustAmount ?? 0f);

    public void Init(IMovementControls movementControls, Rigidbody rb, float thrustForce, ShipVisualProfile visualProfile = null)
    {
        _initialized = true;
        _rigidbody = rb;
        _thrustForce = thrustForce;
        _shipMovementControls = movementControls;
        _visualProfile = visualProfile;

        if (_engineTrailVFX != null)
        {
            _throttlePropId = Shader.PropertyToID(_throttleProperty);
            _afterburnerPropId = Shader.PropertyToID(_afterburnerProperty);
            _colorPropId = Shader.PropertyToID(_engineColorProperty);
        }

        if (_thruster != null)
        {
            _thruster.SetActive(false);
        }

        EnsureVfxController();
        SetupAudio();

        if (_engineLight != null)
        {
            _dynamicLight = _engineLight;
            _dynamicLight.enabled = false;
        }
    }

    private void EnsureVfxController()
    {
        if (_vfxController == null)
        {
            _vfxController = GetComponentInChildren<SC_EngineVfxController>(true);
        }

        if (_vfxController == null && _visualProfile != null && _visualProfile.engineTrailVFX != null)
        {
            GameObject vfxObj = Instantiate(_visualProfile.engineTrailVFX, transform);
            vfxObj.transform.localPosition = Vector3.zero;
            vfxObj.transform.localRotation = Quaternion.identity;
            _vfxController = vfxObj.GetComponentInChildren<SC_EngineVfxController>(true);
            if (_engineTrailVFX == null)
            {
                _engineTrailVFX = vfxObj.GetComponentInChildren<VisualEffect>(true);
                if (_engineTrailVFX != null)
                {
                    _throttlePropId = Shader.PropertyToID(_throttleProperty);
                    _afterburnerPropId = Shader.PropertyToID(_afterburnerProperty);
                    _colorPropId = Shader.PropertyToID(_engineColorProperty);
                }
            }
        }

        if (_vfxController != null && _visualProfile != null)
        {
            _vfxController.SetEngineColor(_visualProfile.engineColor);
        }
    }

    private void SetupAudio()
    {
        if (!Application.isPlaying) return;

        AudioClip idleClip = _engineIdleClip != null ? _engineIdleClip : (_visualProfile != null ? _visualProfile.engineIdleSFX : null);
        AudioClip thrustClip = _engineThrustClip != null ? _engineThrustClip : (_visualProfile != null ? _visualProfile.engineThrustSFX : null);
        AudioClip boostClip = _engineBoostClip != null ? _engineBoostClip : (_visualProfile != null ? _visualProfile.engineBoostSFX : null);
        if (_engineBoostIgnitionClip == null && _visualProfile != null)
        {
            _engineBoostIgnitionClip = _visualProfile.engineBoostIgnitionSFX;
        }

        if (idleClip != null && _idleSource == null)
        {
            _idleSource = AudioPoolManager.Instance.PlayLoop(transform.position, idleClip, 0.25f, 1f);
            if (_idleSource != null) _idleSource.transform.SetParent(transform, false);
        }

        if (thrustClip != null && _thrustSource == null)
        {
            _thrustSource = AudioPoolManager.Instance.PlayLoop(transform.position, thrustClip, 0f, 0.85f);
            if (_thrustSource != null) _thrustSource.transform.SetParent(transform, false);
        }

        if (boostClip != null && _boostSource == null)
        {
            _boostSource = AudioPoolManager.Instance.PlayLoop(transform.position, boostClip, 0f, 1f);
            if (_boostSource != null) _boostSource.transform.SetParent(transform, false);
        }
    }

    private void Update()
    {
        float throttle = _useManualThrust ? _manualThrottle : (_shipMovementControls?.Throttle ?? 0f);
        bool isBoosting = _useManualThrust
            ? _manualBoost
            : (_shipMovementControls?.IsBoosting ?? false);

        float visualThrottle = isBoosting ? Mathf.Max(throttle, 1f) : throttle;

        UpdateVFX(visualThrottle, isBoosting);
        UpdateAudio(visualThrottle, isBoosting);
        UpdateLighting(visualThrottle, isBoosting);

        _prevBoosting = isBoosting;
    }

    private void FixedUpdate()
    {
        float thrustAmount = _shipMovementControls?.ThrustAmount ?? 0f;
        if (Mathf.Approximately(0f, thrustAmount) || _rigidbody == null) return;

        _rigidbody.AddForce(transform.forward * (_thrustForce * thrustAmount * Time.fixedDeltaTime));
    }

    private void UpdateVFX(float throttle, bool isBoosting)
    {
        if (_vfxController != null)
        {
            Color? overrideCol = _visualProfile != null ? _visualProfile.engineColor : (Color?)null;
            _vfxController.SetThrust(throttle, isBoosting, overrideCol);
        }
        else if (_thruster != null && _engineTrailVFX == null)
        {
            _thruster.SetActive(ThrusterEnable);
        }

        if (_engineTrailVFX != null)
        {
            _engineTrailVFX.SetFloat(_throttlePropId, throttle);
            _engineTrailVFX.SetFloat(_afterburnerPropId, isBoosting ? 1f : 0f);
            if (_visualProfile != null)
            {
                _engineTrailVFX.SetVector4(_colorPropId, _visualProfile.engineColor);
            }
        }

        if (_engineBoostVFX != null)
        {
            if (isBoosting && !_prevBoosting) _engineBoostVFX.Play();
            else if (!isBoosting && _prevBoosting) _engineBoostVFX.Stop();
        }
    }

    private void UpdateAudio(float throttle, bool isBoosting)
    {
        if (_idleSource != null)
        {
            float idleVol = Mathf.Lerp(0.35f, 0.05f, throttle);
            AudioPoolManager.Instance.ModulateLoop(_idleSource, Mathf.Lerp(0.95f, 1.15f, throttle), idleVol);
        }

        if (_thrustSource != null)
        {
            float pitch = Mathf.Lerp(0.8f, 1.38f, throttle) + (isBoosting ? 0.15f : 0f);
            float volume = Mathf.Lerp(0.05f, 0.65f, throttle);
            AudioPoolManager.Instance.ModulateLoop(_thrustSource, pitch, volume);
        }

        if (isBoosting && !_prevBoosting && _engineBoostIgnitionClip != null)
        {
            AudioPoolManager.Instance.PlayOneShot(transform.position, _engineBoostIgnitionClip, 0.85f, 1f, 0.05f, 0.05f);
        }

        if (_boostSource != null)
        {
            _boostVolume = Mathf.MoveTowards(_boostVolume, isBoosting ? 0.85f : 0f, Time.deltaTime * (isBoosting ? 5f : 2.5f));
            AudioPoolManager.Instance.ModulateLoop(_boostSource, Mathf.Lerp(0.95f, 1.25f, throttle), _boostVolume);
        }
    }

    private void UpdateLighting(float throttle, bool isBoosting)
    {
        if (_dynamicLight == null) return;

        float intensity = Mathf.Lerp(0f, 5f, throttle);
        if (isBoosting) intensity *= 2.2f;

        _dynamicLight.enabled = intensity > 0.1f;
        _dynamicLight.intensity = intensity;
        _dynamicLight.range = Mathf.Lerp(5f, 22f, throttle);
    }

    private void OnEnable()
    {
        if (_initialized) SetupAudio();
    }

    private void OnDisable()
    {
        ReleasePooledAudio();
    }

    private void OnApplicationQuit()
    {
        _isQuitting = true;
    }

    private void OnDestroy()
    {
        if (_isQuitting || !Application.isPlaying) return;

        ReleasePooledAudio();

        if (DynamicCombatLighting.HasInstance && _dynamicLight != null)
        {
            DynamicCombatLighting.Instance.ReturnLight(_dynamicLight);
        }
    }

    private void ReleasePooledAudio()
    {
        if (_isQuitting || !Application.isPlaying) return;
        if (AudioPoolManager.HasInstance)
        {
            AudioPoolManager audioMgr = AudioPoolManager.Instance;
            if (_idleSource != null) { audioMgr.StopLoop(_idleSource, 0.1f); _idleSource = null; }
            if (_thrustSource != null) { audioMgr.StopLoop(_thrustSource, 0.1f); _thrustSource = null; }
            if (_boostSource != null) { audioMgr.StopLoop(_boostSource, 0.1f); _boostSource = null; }
        }
        else
        {
            _idleSource = null;
            _thrustSource = null;
            _boostSource = null;
        }
    }
}
