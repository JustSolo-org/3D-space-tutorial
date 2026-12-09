using UnityEngine;

/// <summary>
/// Drives the 3D aerodynamic boost shockwave / slipstream bubble envelope around the fighter.
/// Expands with a burst pulse on boost ignition and fades smoothly when boost ends.
/// </summary>
public class SC_BoostSlipstreamController : MonoBehaviour
{
    [SerializeField] private Renderer[] _shellRenderers;
    [SerializeField] private float _fadeInSpeed = 10f;
    [SerializeField] private float _fadeOutSpeed = 5f;
    [SerializeField] private float _ignitionBurstScale = 1.12f;

    private MaterialPropertyBlock _mpb;
    private IMovementControls _movementControls;
    private ShipEngine[] _engines;
    private float _boostAmount;
    private float _burstTimer;
    private bool _wasBoosting;
    private Vector3 _baseScale = Vector3.one;

    private static readonly int PropBoostAmount = Shader.PropertyToID("_BoostAmount");

    private void Awake()
    {
        _mpb = new MaterialPropertyBlock();
        _baseScale = transform.localScale;
        if (_shellRenderers == null || _shellRenderers.Length == 0)
        {
            _shellRenderers = GetComponentsInChildren<Renderer>(true);
        }
        _engines = transform.parent != null
            ? transform.parent.GetComponentsInChildren<ShipEngine>(true)
            : new ShipEngine[0];

        ApplyBoostVisual(0f);
    }

    private void OnEnable()
    {
        MobileControlSettings.SettingsChanged += HandleControlsChanged;
    }

    private void OnDisable()
    {
        MobileControlSettings.SettingsChanged -= HandleControlsChanged;
    }

    private void HandleControlsChanged()
    {
        _movementControls = null;
        ResolveMovementControls();
    }

    private void Start()
    {
        ResolveMovementControls();
    }

    private void ResolveMovementControls()
    {
        if (_movementControls != null) return;
        if (MobileControlSettings.IsMobileInputActive)
        {
            _movementControls = FindAnyObjectByType<MobileMovementControls>();
        }
        if (_movementControls == null)
        {
            _movementControls = FindAnyObjectByType<DesktopMovementControls>();
        }
    }

    private void Update()
    {
        if (_movementControls == null) ResolveMovementControls();

        bool isBoosting = _movementControls != null && _movementControls.IsBoosting;
        if (!isBoosting && _engines != null)
        {
            for (int i = 0; i < _engines.Length; i++)
            {
                if (_engines[i] != null && _engines[i].IsManualBoosting)
                {
                    isBoosting = true;
                    break;
                }
            }
        }

        if (isBoosting && !_wasBoosting)
        {
            _burstTimer = 0.28f;
        }
        _wasBoosting = isBoosting;

        float dt = Mathf.Max(Time.deltaTime, 0.0001f);
        float target = isBoosting ? 1f : 0f;
        float speed = isBoosting ? _fadeInSpeed : _fadeOutSpeed;
        _boostAmount = Mathf.MoveTowards(_boostAmount, target, dt * speed);

        if (_burstTimer > 0f)
        {
            _burstTimer = Mathf.Max(0f, _burstTimer - dt);
        }

        float burstPunch = (_burstTimer / 0.28f);
        float scaleMul = Mathf.Lerp(0.88f, 1.0f, _boostAmount) * (1f + burstPunch * (_ignitionBurstScale - 1f));
        transform.localScale = _baseScale * scaleMul;

        ApplyBoostVisual(_boostAmount);
    }

    private void ApplyBoostVisual(float amount)
    {
        if (_shellRenderers == null) return;
        if (_mpb == null) _mpb = new MaterialPropertyBlock();
        bool visible = amount > 0.01f;
        for (int i = 0; i < _shellRenderers.Length; i++)
        {
            Renderer r = _shellRenderers[i];
            if (r == null) continue;
            if (r.enabled != visible) r.enabled = visible;
            if (!visible) continue;

            r.GetPropertyBlock(_mpb);
            _mpb.SetFloat(PropBoostAmount, amount);
            r.SetPropertyBlock(_mpb);
        }
    }
}
