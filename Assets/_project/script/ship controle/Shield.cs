using System;
using System.Collections;
using UnityEngine;

/// <summary>
/// Energy shield with multi-hit ripple array driven by MaterialPropertyBlock.
/// Compatible with SC_EnergyShield.shader (hex/Voronoi + 8-ripple array).
/// Auto-fits to ShipMountRig.CombinedBounds for ship-agnostic sizing.
/// </summary>
public class Shield : MonoBehaviour, IDamageable
{
    [Header("Shield Configuration")]
    [SerializeField] private int _maxHealth = 5000;
    [SerializeField] private float _regenDelay = 3f;
    [SerializeField] private float _regenRate = 50f; // HP per second
    [SerializeField] [Range(0.05f, 1f)] private float _minRecoveryRatio = 0.2f;

    [Header("Visual (New - SC_EnergyShield Shader)")]
    [Tooltip("Material using SC_EnergyShield.shader. If null, falls back to legacy renderer.material.")]
    [SerializeField] private Material _shieldMaterial;

    [Tooltip("Number of ripple slots (matches shader array size).")]
    [SerializeField] [Range(1, 8)] private int _maxRipples = 8;

    [Header("Legacy Visual (Fallback)")]
    [SerializeField] private Color _flashColor = Color.white;
    [SerializeField] private GameObject _explosionPrefab;

    [Header("VFX (New)")]
    [SerializeField] private GameObject _shieldHitVFX; // Localized ripple VFX
    [SerializeField] private GameObject _shieldBreakVFX; // Full dome shatter

    [Header("Audio (New - Pooled)")]
    [SerializeField] private AudioClip _shieldHitSFX;
    [SerializeField] private AudioClip _shieldBreakSFX;
    [SerializeField] private AudioClip _shieldRechargeSFX;

    // Shader property IDs
    private static readonly int PropHitPositions = Shader.PropertyToID("_HitPositions");
    private static readonly int PropHitTimes = Shader.PropertyToID("_HitTimes");
    private static readonly int PropHitColors = Shader.PropertyToID("_HitColors");
    private static readonly int PropHitRadii = Shader.PropertyToID("_HitRadii");
    private static readonly int PropHitCount = Shader.PropertyToID("_HitCount");
    private static readonly int PropShieldColor = Shader.PropertyToID("_ShieldColor");
    private static readonly int PropFresnelPower = Shader.PropertyToID("_FresnelPower");
    private static readonly int PropHexScale = Shader.PropertyToID("_HexScale");
    private static readonly int PropBreakAmount = Shader.PropertyToID("_BreakAmount");
    private static readonly int PropRechargeProgress = Shader.PropertyToID("_RechargeProgress");
    private static readonly int PropHealthRatio = Shader.PropertyToID("_HealthRatio");

    // Ripple ring buffer
    private Vector4[] _hitPositions = new Vector4[8];
    private float[] _hitTimes = new float[8];
    private Vector4[] _hitColors = new Vector4[8];
    private float[] _hitRadii = new float[8];
    private int _rippleIndex = 0;

    // Components
    private Renderer _renderer;
    private Collider _collider;
    private MaterialPropertyBlock _propBlock;
    private DamageHandler _damageHandler;
    private DamageHandler _hullDamageHandler;
    private Coroutine _regenCoroutine;
    private Coroutine _rechargeVisualCoroutine;
    private bool _isBroken;
    private float _breakStartTime;
    private float _hitVisibleUntil;
    private bool _isRechargingVisual;
    private Color _baseColor;
    private Vector3 _lastHitPosition;
    private int _lastHitDamage;

    // Auto-fit
    private ShipMountRig _mountRig;
    private ShipVisualProfile _visualProfile;

    public int MaxHealth => _maxHealth;
    public int CurrentHealth { get; private set; }
    public bool IsBroken => _isBroken;

    public event Action<int, Vector3> OnShieldHit; // damage, hitPosition
    public event Action OnShieldBroken;
    public event Action OnShieldRecharged;

    private void Awake()
    {
        _renderer = GetComponent<Renderer>();
        _collider = GetComponent<Collider>();
        _propBlock = new MaterialPropertyBlock();

        // Try to get ShipMountRig / ShipVisualProfile from parent
        _mountRig = GetComponentInParent<ShipMountRig>();
        var shipCtrl = GetComponentInParent<ShipControl>();
        if (shipCtrl != null) _visualProfile = shipCtrl.VisualProfile;

        if (_shieldMaterial != null && _renderer != null)
        {
            _renderer.sharedMaterial = _shieldMaterial;
        }

        if (_renderer != null && _renderer.sharedMaterial != null)
        {
            if (_renderer.sharedMaterial.HasProperty(PropShieldColor))
                _baseColor = _renderer.sharedMaterial.GetColor(PropShieldColor);
            else if (_renderer.sharedMaterial.HasProperty("_BaseColor"))
                _baseColor = _renderer.sharedMaterial.GetColor("_BaseColor");
            else
                _baseColor = new Color(0.15f, 0.85f, 1f, 1f);
        }
        CurrentHealth = _maxHealth;

        if (_damageHandler == null)
        {
            _damageHandler = GetComponent<DamageHandler>();
        }
        if (transform.parent != null)
        {
            DamageHandler parentHull = transform.parent.GetComponentInParent<DamageHandler>();
            if (parentHull != _damageHandler)
            {
                _hullDamageHandler = parentHull;
            }
        }
        if (_damageHandler != null)
        {
            if (_damageHandler.MaxHealth <= 0)
            {
                _damageHandler.Init(_maxHealth);
            }
            else
            {
                _maxHealth = _damageHandler.MaxHealth;
                CurrentHealth = _damageHandler.Health;
            }
        }

        // Initialize shader properties
        InitializeShaderProperties();

        // Auto-fit to ship bounds
        StartCoroutine(AutoFitNextFrame());
    }

    private bool EnsureRendererAndPropBlock()
    {
        if (_renderer == null) _renderer = GetComponent<Renderer>();
        if (_propBlock == null) _propBlock = new MaterialPropertyBlock();
        return _renderer != null;
    }

    private void InitializeShaderProperties()
    {
        if (!EnsureRendererAndPropBlock()) return;

        _renderer.GetPropertyBlock(_propBlock);
        _propBlock.SetVectorArray(PropHitPositions, _hitPositions);
        _propBlock.SetFloatArray(PropHitTimes, _hitTimes);
        _propBlock.SetVectorArray(PropHitColors, _hitColors);
        _propBlock.SetFloatArray(PropHitRadii, _hitRadii);
        _propBlock.SetInt(PropHitCount, 0);
        _propBlock.SetColor(PropShieldColor, _baseColor);
        _propBlock.SetFloat(PropBreakAmount, 0f);
        _propBlock.SetFloat(PropRechargeProgress, 0f);
        _propBlock.SetFloat(PropHealthRatio, 1f);
        _renderer.SetPropertyBlock(_propBlock);
        _renderer.enabled = false;
    }

    private IEnumerator AutoFitNextFrame()
    {
        yield return null; // Wait for ShipMountRig to initialize
        AutoFit();
    }

    /// <summary>
    /// Auto-fit shield collider and visual to ShipMountRig.CombinedBounds.
    /// Call after ShipMountRig.AutoDiscover() or when ship model changes.
    /// </summary>
    [ContextMenu("Auto Fit to Ship Bounds")]
    public void AutoFit()
    {
        if (_mountRig == null)
        {
            _mountRig = GetComponentInParent<ShipMountRig>();
        }

        if (_mountRig != null && _mountRig.CombinedBounds.size != Vector3.zero)
        {
            // Scale shield to encompass ship bounds with 15% margin (in local space)
            // CombinedBounds is now in rig's local space
            Bounds b = _mountRig.CombinedBounds;
            Vector3 parentScale = transform.parent != null ? transform.parent.lossyScale : Vector3.one;
            float sx = Mathf.Max(0.001f, Mathf.Abs(parentScale.x));
            float sy = Mathf.Max(0.001f, Mathf.Abs(parentScale.y));
            float sz = Mathf.Max(0.001f, Mathf.Abs(parentScale.z));

            // Ellipsoid encloses box corners at ~sqrt(3), so use generous margins for swept wings/nose
            Vector3 targetWorldSize = new Vector3(
                Mathf.Max(b.size.x * 1.45f, _mountRig.ShipRadius * 1.55f),
                Mathf.Max(b.size.y * 1.65f, _mountRig.ShipRadius * 0.95f),
                Mathf.Max(b.size.z * 1.45f, _mountRig.ShipRadius * 1.55f));

            transform.localScale = new Vector3(
                targetWorldSize.x / sx,
                targetWorldSize.y / sy,
                targetWorldSize.z / sz);

            // Center on bounds center (local position since bounds are in local space)
            transform.localPosition = b.center;

            // Update shader hex scale based on shield size
            if (EnsureRendererAndPropBlock())
            {
                _renderer.GetPropertyBlock(_propBlock);
                _propBlock.SetFloat(PropHexScale, Mathf.Max(2f, _mountRig.ShipRadius * 0.6f));
                _renderer.SetPropertyBlock(_propBlock);
            }
        }
    }

    public void Init(int shieldStrength)
    {
        _maxHealth = shieldStrength;
        CurrentHealth = shieldStrength;
        _isBroken = false;
        _hitVisibleUntil = 0f;
        _isRechargingVisual = false;
        if (_collider != null) _collider.enabled = true;
        if (_renderer != null) _renderer.enabled = false;

        if (_damageHandler != null)
        {
            _damageHandler.Init(shieldStrength);
        }

        // Reset shader break/recharge
        if (EnsureRendererAndPropBlock())
        {
            _renderer.GetPropertyBlock(_propBlock);
            _propBlock.SetFloat(PropBreakAmount, 0f);
            _propBlock.SetFloat(PropRechargeProgress, 0f);
            _propBlock.SetFloat(PropHealthRatio, 1f);
            _renderer.SetPropertyBlock(_propBlock);
        }
    }

    private void OnEnable()
    {
        if (_damageHandler != null)
        {
            _damageHandler.HealthChanged.AddListener(OnHealthChanged);
            _damageHandler.ObjectDestroyed.AddListener(DestroyShields);
        }
    }

    private void OnDisable()
    {
        if (_damageHandler != null)
        {
            _damageHandler.HealthChanged.RemoveListener(OnHealthChanged);
            _damageHandler.ObjectDestroyed.RemoveListener(DestroyShields);
        }

        if (_regenCoroutine != null)
        {
            StopCoroutine(_regenCoroutine);
            _regenCoroutine = null;
        }
        if (_rechargeVisualCoroutine != null)
        {
            StopCoroutine(_rechargeVisualCoroutine);
            _rechargeVisualCoroutine = null;
        }
    }

    public void TakeDamage(int damage, Vector3 hitPosition)
    {
        if (_isBroken) return;

        _lastHitPosition = hitPosition;
        _lastHitDamage = damage;

        // Reset regen cooldown timer whenever hit
        if (_regenCoroutine != null)
        {
            StopCoroutine(_regenCoroutine);
            _regenCoroutine = null;
        }

        int shieldBefore = _damageHandler != null ? _damageHandler.Health : CurrentHealth;
        int overflow = Mathf.Max(0, damage - Mathf.Max(0, shieldBefore));

        if (_damageHandler != null)
        {
            _damageHandler.TakeDamage(damage, hitPosition);
            // TriggerRipple is called from OnHealthChanged to avoid double ripple
        }
        else
        {
            CurrentHealth = Mathf.Max(0, CurrentHealth - damage);
            TriggerRipple(hitPosition, damage);

            if (CurrentHealth <= 0)
            {
                BreakShield();
            }
        }

        if (overflow > 0 && _hullDamageHandler != null && _hullDamageHandler.Health > 0)
        {
            _hullDamageHandler.TakeDamage(overflow, hitPosition);
        }
    }

    /// <summary>
    /// Trigger a localized ripple at hit position (world space).
    /// Called from TakeDamage, Projectile.OnHit, or external damage sources.
    /// </summary>
    public void TriggerRipple(Vector3 worldHitPosition, int damage)
    {
        Vector3 localPos = transform.InverseTransformPoint(worldHitPosition);
        float radius = Mathf.Lerp(0.35f, 0.95f, damage / 250f); // Normalized mesh-space radius (unit sphere radius = 0.5)

        Color rippleCol = _visualProfile != null ? _visualProfile.shieldColor : new Color(0.2f, 0.95f, 1.3f, 1f);

        int maxRipples = Mathf.Clamp(_maxRipples, 1, _hitPositions.Length);
        _rippleIndex = Mathf.Clamp(_rippleIndex, 0, maxRipples - 1);

        _hitPositions[_rippleIndex] = new Vector4(localPos.x, localPos.y, localPos.z, 1f);
        _hitTimes[_rippleIndex] = Time.time;
        _hitColors[_rippleIndex] = new Vector4(rippleCol.r * 1.5f, rippleCol.g * 1.5f, rippleCol.b * 1.5f, 1f);
        _hitRadii[_rippleIndex] = radius;

        _rippleIndex = (_rippleIndex + 1) % maxRipples;
        _hitVisibleUntil = Time.time + 1.05f;

        float healthRatio = _maxHealth > 0 ? Mathf.Clamp01((float)CurrentHealth / _maxHealth) : 1f;

        if (EnsureRendererAndPropBlock())
        {
            _renderer.enabled = true;
            _renderer.GetPropertyBlock(_propBlock);
            _propBlock.SetVectorArray(PropHitPositions, _hitPositions);
            _propBlock.SetFloatArray(PropHitTimes, _hitTimes);
            _propBlock.SetVectorArray(PropHitColors, _hitColors);
            _propBlock.SetFloatArray(PropHitRadii, _hitRadii);
            _propBlock.SetInt(PropHitCount, Mathf.Min(maxRipples, GetActiveRippleCount()));
            _propBlock.SetFloat(PropHealthRatio, healthRatio);
            _renderer.SetPropertyBlock(_propBlock);
        }

        GameObject hitVfx = _shieldHitVFX != null ? _shieldHitVFX : (_visualProfile != null ? _visualProfile.shieldHitVFX : null);
        if (hitVfx != null)
        {
            Vector3 normal = (worldHitPosition - transform.position).normalized;
            if (normal.sqrMagnitude < 0.01f) normal = -transform.forward;
            VfxPoolManager.Instance.SpawnTimed("ShieldHit", hitVfx, worldHitPosition, Quaternion.LookRotation(normal), 1.1f);
        }

        AudioClip hitSfx = _shieldHitSFX != null ? _shieldHitSFX : (_visualProfile != null ? _visualProfile.shieldHitSFX : null);
        if (hitSfx != null)
        {
            float pitch = Mathf.Lerp(1.18f, 0.85f, damage / 250f);
            AudioPoolManager.Instance.PlayOneShot(worldHitPosition, hitSfx, 0.8f, pitch, 0.08f, 0.08f);
        }

        OnShieldHit?.Invoke(damage, worldHitPosition);
    }

    private int GetActiveRippleCount()
    {
        float cutoff = Time.time - 2f;
        int maxRipples = Mathf.Clamp(_maxRipples, 1, _hitTimes.Length);
        int count = 0;
        for (int i = 0; i < maxRipples; i++)
        {
            if (_hitTimes[i] > cutoff) count++;
        }
        return count;
    }

    private void OnHealthChanged()
    {
        if (_damageHandler == null) return;

        int prevHealth = CurrentHealth;
        CurrentHealth = _damageHandler.Health;
        if (EnsureRendererAndPropBlock())
        {
            _renderer.GetPropertyBlock(_propBlock);
            _propBlock.SetFloat(PropHealthRatio, _maxHealth > 0 ? Mathf.Clamp01((float)CurrentHealth / _maxHealth) : 1f);
            _renderer.SetPropertyBlock(_propBlock);
        }

        // Trigger ripple only on damage (health decreased), not on regeneration
        if (CurrentHealth < prevHealth && !_isBroken && CurrentHealth > 0)
        {
            TriggerRipple(_lastHitPosition, _lastHitDamage);
        }

        int minRecoveryHealth = Mathf.Clamp(Mathf.CeilToInt(_maxHealth * _minRecoveryRatio), 1, Mathf.Max(1, _maxHealth));
        if (_isBroken && CurrentHealth >= minRecoveryHealth)
        {
            _isBroken = false;
            if (_collider != null) _collider.enabled = true;
            if (_rechargeVisualCoroutine != null) StopCoroutine(_rechargeVisualCoroutine);
            _rechargeVisualCoroutine = StartCoroutine(RechargeVisual());
        }
    }

    private void BreakShield()
    {
        if (_isBroken) return;
        _isBroken = true;
        _breakStartTime = Time.time;
        _hitVisibleUntil = Time.time + 1.6f;

        // Disable collider so incoming hits now damage hull directly until recharge restores shield
        if (_collider != null) _collider.enabled = false;

        if (EnsureRendererAndPropBlock())
        {
            _renderer.enabled = true;
            _renderer.GetPropertyBlock(_propBlock);
            _propBlock.SetFloat(PropBreakAmount, 1f);
            _propBlock.SetFloat(PropHealthRatio, 0f);
            _renderer.SetPropertyBlock(_propBlock);
        }

        GameObject breakVfx = _shieldBreakVFX != null ? _shieldBreakVFX : (_visualProfile != null ? _visualProfile.shieldBreakVFX : null);
        if (breakVfx != null)
        {
            VfxPoolManager.Instance.SpawnTimed("ShieldBreak", breakVfx, transform.position, transform.rotation, 2.5f);
        }

        AudioClip breakSfx = _shieldBreakSFX != null ? _shieldBreakSFX : (_visualProfile != null ? _visualProfile.shieldBreakSFX : null);
        if (breakSfx != null)
        {
            AudioPoolManager.Instance.PlayOneShot(transform.position, breakSfx, 1f, 0.9f, 0.05f, 0.05f);
        }

        OnShieldBroken?.Invoke();

        if (_regenCoroutine == null)
        {
            _regenCoroutine = StartCoroutine(RegenerateShield());
        }
    }

    private IEnumerator FlashAndFade()
    {
        yield return null;
    }

    private IEnumerator RechargeVisual()
    {
        _isRechargingVisual = true;
        if (_renderer != null) _renderer.enabled = true;
        float elapsed = 0f;
        float duration = 1.8f;

        AudioClip rechargeSfx = _shieldRechargeSFX != null ? _shieldRechargeSFX : (_visualProfile != null ? _visualProfile.shieldRechargeSFX : null);
        if (rechargeSfx != null)
        {
            AudioPoolManager.Instance.Play(transform.position, rechargeSfx, 0.55f, 1f, 0f, 0f, false, 1f);
        }

        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            float progress = elapsed / duration;

            if (EnsureRendererAndPropBlock())
            {
                _renderer.GetPropertyBlock(_propBlock);
                _propBlock.SetFloat(PropRechargeProgress, progress);
                _propBlock.SetFloat(PropBreakAmount, 1f - progress);
                _renderer.SetPropertyBlock(_propBlock);
            }

            yield return null;
        }

        if (EnsureRendererAndPropBlock())
        {
            _renderer.GetPropertyBlock(_propBlock);
            _propBlock.SetFloat(PropRechargeProgress, 0f);
            _propBlock.SetFloat(PropBreakAmount, 0f);
            _renderer.SetPropertyBlock(_propBlock);
            if (Time.time >= _hitVisibleUntil) _renderer.enabled = false;
        }

        _isRechargingVisual = false;
        _rechargeVisualCoroutine = null;
        OnShieldRecharged?.Invoke();
    }

    private void DestroyShields()
    {
        BreakShield();
    }

    private void Update()
    {
        if (_renderer != null && _renderer.enabled && !_isRechargingVisual && Time.time >= _hitVisibleUntil)
        {
            _renderer.enabled = false;
        }

        // Passive recharge when below max and regen timer isn't running
        // Only start regen if not broken (broken shield regens via BreakShield coroutine)
        if (!_isBroken && CurrentHealth < _maxHealth && _regenCoroutine == null)
        {
            _regenCoroutine = StartCoroutine(RegenerateShield());
        }
    }

    private IEnumerator RegenerateShield()
    {
        yield return new WaitForSeconds(_regenDelay);

        float accum = 0f;
        while (CurrentHealth < _maxHealth)
        {
            accum += _regenRate * Time.deltaTime;
            int step = Mathf.FloorToInt(accum);
            if (step > 0)
            {
                accum -= step;
                CurrentHealth = Mathf.Min(_maxHealth, CurrentHealth + step);

                if (_damageHandler != null)
                {
                    _damageHandler.SetHealthSilent(CurrentHealth, _maxHealth);
                }

                int minRecoveryHealth = Mathf.Clamp(Mathf.CeilToInt(_maxHealth * _minRecoveryRatio), 1, Mathf.Max(1, _maxHealth));
                if (_isBroken && CurrentHealth >= minRecoveryHealth)
                {
                    _isBroken = false;
                    if (_collider != null) _collider.enabled = true;
                    if (_renderer != null) _renderer.enabled = true;
                    if (_rechargeVisualCoroutine != null) StopCoroutine(_rechargeVisualCoroutine);
                    _rechargeVisualCoroutine = StartCoroutine(RechargeVisual());
                }
            }

            yield return null;
        }

        _regenCoroutine = null;
    }

#if UNITY_EDITOR
    private void OnValidate()
    {
        if (_renderer == null) _renderer = GetComponent<Renderer>();
    }
#endif
}