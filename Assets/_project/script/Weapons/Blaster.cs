using Sirenix.OdinInspector;
using UnityEngine;

[RequireComponent(typeof(AudioSource))]
public class Blaster : MonoBehaviour
{
    [SerializeField] [Required] private Projectile _projectilePrefab;
    [SerializeField] private Projectile _weakProjectilePrefab;
    [SerializeField] private AudioClip _fireSound;
    [SerializeField] private Transform _muzzle;

    [BoxGroup("Ballistics & Convergence")]
    [SerializeField] private float _convergenceDistance = 350f;
    [BoxGroup("Ballistics & Convergence")]
    [SerializeField] private float _minDynamicConvergence = 80f;
    [BoxGroup("Ballistics & Convergence")]
    [SerializeField] private float _maxDynamicConvergence = 700f;
    [BoxGroup("Ballistics & Convergence")]
    [SerializeField] private bool _autoConvergeOnTarget = true;
    [BoxGroup("Ballistics & Convergence")]
    [SerializeField] private float _muzzleForwardOffset = 1.6f;

    [BoxGroup("Dispersion & Tracers")]
    [SerializeField] [Range(0f, 3f)] private float _baseDispersionDegrees = 0.35f;
    [BoxGroup("Dispersion & Tracers")]
    [SerializeField] [Range(0f, 3f)] private float _heatDispersionBonus = 0.65f;
    [BoxGroup("Dispersion & Tracers")]
    [SerializeField] [Range(1, 10)] private int _tracerInterval = 3;

    [BoxGroup("Barrel Heat & Jam")]
    [SerializeField] [Range(0.01f, 0.25f)] private float _heatPerShot = 0.055f;
    [BoxGroup("Barrel Heat & Jam")]
    [SerializeField] private float _coolRateIdle = 0.34f;
    [BoxGroup("Barrel Heat & Jam")]
    [SerializeField] private float _coolRateFiring = 0.14f;
    [BoxGroup("Barrel Heat & Jam")]
    [SerializeField] [Range(0.1f, 0.8f)] private float _unjamThreshold = 0.35f;
    [BoxGroup("Barrel Heat & Jam")]
    [SerializeField] private Renderer _barrelHeatRenderer;

    [BoxGroup("VFX & Pooling")]
    [SerializeField] private GameObject _muzzleFlashOverride;
    [SerializeField] private bool _usePooling = true;

    [BoxGroup("Assist & Auto-Fire")]
    [SerializeField] private bool _enableGimbalAssist = true;
    [BoxGroup("Assist & Auto-Fire")]
    [SerializeField] [Range(0f, 15f)] private float _gimbalAssistAngle = 9.5f;
    [BoxGroup("Assist & Auto-Fire")]
    [SerializeField] [Range(0f, 15f)] private float _pointerGimbalAngle = 12f;
    [BoxGroup("Assist & Auto-Fire")]
    [SerializeField] private bool _autoFireEnabled;
    [BoxGroup("Assist & Auto-Fire")]
    [SerializeField] [Range(0.5f, 15f)] private float _autoFireAngle = 10f;

    public static bool GlobalAutoFire { get; set; }

    public float CapacitorChargePercentage => _maxCapacitor > 0f ? _capacitor / _maxCapacitor : 1f;
    public float CoolDownPercent => _coolDownTime > 0f ? Mathf.Clamp(_coolDown / _coolDownTime, 0f, 1f) : 0f;
    public float HeatPercent => _heat;
    public bool IsJammed => _isJammed;
    public float ConvergenceDistance => _convergenceDistance;

    public bool AutoFireEnabled
    {
        get => _autoFireEnabled || GlobalAutoFire;
        set => _autoFireEnabled = value;
    }

    public float ProjectileSpeed
    {
        get
        {
            float mass = 1f;
            if (_projectilePrefab != null && _projectilePrefab.TryGetComponent<Rigidbody>(out var rb) && rb.mass > 0f)
            {
                mass = rb.mass;
            }
            return Projectile.CalculateSpeed(_launchForce, mass);
        }
    }

    private float _capacitor, _maxCapacitor = 1000f, _costPerShot = 50f, _rechargeRate = 20f;
    private float _coolDownTime;
    private int _launchForce;
    private int _damage;
    private float _duration;
    private IWeaponControls _weaponInput;
    private float _coolDown;
    private Rigidbody _rigidBody;
    private AudioSource _audioSource;
    private Transform _ownerRoot;
    private Collider[] _ownerColliders;
    private RadarScreen _radarScreen;
    private ShipVisualProfile _visualProfile;
    private SC_CameraJuice _cameraJuice;
    private MobileMovementControls _mobileControls;
    private Camera _cachedMainCam;
    private bool _isPlayerWeapon;
    private float _heat;
    private bool _isJammed;
    private int _shotCounter;
    private float _staggerDelay;
    private bool _wasTriggerHeld;
    private MaterialPropertyBlock _barrelMpb;

    private static readonly int PropEmissionColor = Shader.PropertyToID("_EmissionColor");

    private bool CanFire
    {
        get
        {
            _coolDown -= Time.deltaTime;
            return _coolDown <= 0f && !_isJammed;
        }
    }

    private void Awake()
    {
        _audioSource = SoundManager.Configure3DAudioSource(GetComponent<AudioSource>());
        _barrelMpb = new MaterialPropertyBlock();
    }

    private void Update()
    {
        _capacitor = Mathf.Min(_maxCapacitor, _capacitor + (_rechargeRate * Time.deltaTime));

        bool triggerHeld = _weaponInput != null && _weaponInput.PrimaryFired;
        bool autoFireTriggered = false;
        Vector3 aimPoint = ResolveAimPoint(out bool hasAssistedTarget, out float angleToIntercept);

        if (_isPlayerWeapon && AutoFireEnabled && hasAssistedTarget && angleToIntercept <= _autoFireAngle)
        {
            autoFireTriggered = true;
        }

        bool wantsFire = triggerHeld || autoFireTriggered;
        if (wantsFire && !_wasTriggerHeld && _staggerDelay > 0f)
        {
            _coolDown = Mathf.Max(_coolDown, _staggerDelay);
        }
        _wasTriggerHeld = wantsFire;

        float coolRate = wantsFire && !_isJammed ? _coolRateFiring : _coolRateIdle;
        _heat = Mathf.Max(0f, _heat - (coolRate * Time.deltaTime));
        if (_isJammed && _heat <= _unjamThreshold)
        {
            _isJammed = false;
        }

        UpdateBarrelHeatGlow();

        if (_weaponInput == null) return;
        if (CanFire && wantsFire)
        {
            FireProjectile(aimPoint);
        }
    }

    public void Init(
        IWeaponControls weaponInput,
        float coolDown,
        int launchForce,
        float duration,
        int damage,
        Rigidbody rigidBody = null,
        float maxCapacitor = 1000f,
        float costPerShot = 50f,
        float rechargeRate = 20f,
        Transform ownerRoot = null,
        ShipVisualProfile visualProfile = null)
    {
        _weaponInput = weaponInput;
        _coolDownTime = coolDown;
        _launchForce = launchForce;
        _duration = duration;
        _damage = damage;
        _rigidBody = rigidBody;
        _capacitor = _maxCapacitor = maxCapacitor;
        _costPerShot = costPerShot;
        _rechargeRate = rechargeRate;
        _visualProfile = visualProfile;

        _ownerRoot = ownerRoot != null ? ownerRoot : EntityRootUtility.ResolveShipTransform(this, rigidBody);
        _isPlayerWeapon = _ownerRoot != null && _ownerRoot.CompareTag("Player");
        _ownerColliders = _ownerRoot != null ? _ownerRoot.GetComponentsInChildren<Collider>(true) : null;
        if (_isPlayerWeapon && _radarScreen == null)
        {
            _radarScreen = ResolveActiveRadarScreen(_ownerRoot);
        }
        else if (!_isPlayerWeapon && _radarScreen == null)
        {
            // AI weapons use their own ship's radar, not player's
            _radarScreen = _ownerRoot != null ? _ownerRoot.GetComponentInChildren<RadarScreen>(true) : null;
            if (_radarScreen != null && !_radarScreen.IsConfigured) _radarScreen = null;
        }
        if (_isPlayerWeapon && _cameraJuice == null)
        {
            _cameraJuice = FindAnyObjectByType<SC_CameraJuice>();
        }
        if (_isPlayerWeapon && _mobileControls == null)
        {
            _mobileControls = FindAnyObjectByType<MobileMovementControls>();
        }
        if (_visualProfile == null && _ownerRoot != null && _ownerRoot.TryGetComponent<ShipControl>(out var sc))
        {
            _visualProfile = sc.VisualProfile;
        }
    }

    private static RadarScreen ResolveActiveRadarScreen(Transform root)
    {
        if (root != null)
        {
            RadarScreen[] local = root.GetComponentsInChildren<RadarScreen>(true);
            for (int i = 0; i < local.Length; i++)
            {
                if (local[i] != null && local[i].IsConfigured) return local[i];
            }
            if (local.Length > 0) return local[0];
        }
        return FindAnyObjectByType<RadarScreen>();
    }

    public void SetFiringStagger(int barrelIndex, int totalBarrels)
    {
        if (totalBarrels <= 1)
        {
            _staggerDelay = 0f;
            return;
        }

        _staggerDelay = (barrelIndex / (float)totalBarrels) * _coolDownTime;
        _shotCounter = barrelIndex;
    }

    public Vector3 GetCurrentConvergencePoint()
    {
        Transform ship = _ownerRoot != null ? _ownerRoot : EntityRootUtility.ResolveShipTransform(this, _rigidBody);
        float dist = _convergenceDistance;
        if (_isPlayerWeapon && _autoConvergeOnTarget && _radarScreen != null)
        {
            Transform target = _radarScreen.LockedOnTarget != null ? _radarScreen.LockedOnTarget : _radarScreen.LockCandidate;
            if (target != null)
            {
                float targetDist = Vector3.Distance(ship.position, target.position);
                if (Vector3.Angle(ship.forward, target.position - ship.position) <= _gimbalAssistAngle * 3f)
                {
                    dist = Mathf.Clamp(targetDist, _minDynamicConvergence, _maxDynamicConvergence);
                }
            }
        }

        Vector3 aimDir = ship.forward;
        if (_isPlayerWeapon && _enableGimbalAssist && _mobileControls != null && _mobileControls.isActiveAndEnabled && MobileControlSettings.IsMobileInputActive)
        {
            if (_cachedMainCam == null) _cachedMainCam = Camera.main;
            if (_cachedMainCam != null)
            {
                Ray aimRay = _cachedMainCam.ScreenPointToRay(_mobileControls.AimScreenPosition);
                Vector3 clampedDir = Vector3.RotateTowards(ship.forward, aimRay.direction, _pointerGimbalAngle * Mathf.Deg2Rad, 0f);
                if (clampedDir.sqrMagnitude > 0.001f) aimDir = clampedDir.normalized;
            }
        }

        return ship.position + (aimDir * dist);
    }

    public Vector3 GetFixedBorePoint()
    {
        Transform ship = _ownerRoot != null ? _ownerRoot : EntityRootUtility.ResolveShipTransform(this, _rigidBody);
        return ship.position + (ship.forward * _convergenceDistance);
    }

    private Vector3 ResolveAimPoint(out bool hasAssistedTarget, out float angleToIntercept)
    {
        hasAssistedTarget = false;
        angleToIntercept = float.MaxValue;

        Transform ship = _ownerRoot != null ? _ownerRoot : EntityRootUtility.ResolveShipTransform(this, _rigidBody);
        Vector3 convergencePoint = GetCurrentConvergencePoint();

        if (!_isPlayerWeapon)
        {
            return ResolveAIAimPoint(ship, convergencePoint);
        }

        if (_radarScreen == null)
        {
            return convergencePoint;
        }

        // Prefer locked/candidate target, or fall back to closest hostile near the aim ray
        Transform target = _radarScreen.LockedOnTarget != null ? _radarScreen.LockedOnTarget : _radarScreen.LockCandidate;
        if (target == null || !target.gameObject.activeInHierarchy || IsFriendlyTarget(target))
        {
            target = FindClosestHostileInCone(ship, (convergencePoint - ship.position).normalized, _gimbalAssistAngle * 1.6f);
        }
        if (target == null || !target.gameObject.activeInHierarchy || IsFriendlyTarget(target))
        {
            return convergencePoint;
        }

        Vector3 shooterVel = _rigidBody != null ? _rigidBody.linearVelocity : Vector3.zero;
        Rigidbody targetRb = target.GetComponent<Rigidbody>();
        Vector3 targetVel = targetRb != null ? targetRb.linearVelocity : Vector3.zero;

        if (!TargetIndicator.TryCalculateInterceptPosition(
                ship.position,
                shooterVel,
                target.position,
                targetVel,
                ProjectileSpeed,
                out Vector3 interceptPos))
        {
            interceptPos = target.position;
        }

        Vector3 toIntercept = interceptPos - ship.position;
        if (toIntercept.sqrMagnitude < 0.01f)
        {
            return convergencePoint;
        }

        Vector3 aimForward = (convergencePoint - ship.position).normalized;
        if (aimForward.sqrMagnitude < 0.001f) aimForward = ship.forward;
        angleToIntercept = Vector3.Angle(aimForward, toIntercept);
        hasAssistedTarget = true;

        if (_enableGimbalAssist && angleToIntercept <= _gimbalAssistAngle)
        {
            return interceptPos;
        }

        return convergencePoint;
    }

    private Vector3 ResolveAIAimPoint(Transform ship, Vector3 convergencePoint)
    {
        if (!(_weaponInput is AIShipWeaponControls aiWeapon) || aiWeapon.CurrentTarget == null || !aiWeapon.CurrentTarget.gameObject.activeInHierarchy)
        {
            return convergencePoint;
        }

        Transform target = aiWeapon.CurrentTarget;
        Vector3 shooterVel = _rigidBody != null ? _rigidBody.linearVelocity : Vector3.zero;
        Rigidbody targetRb = target.GetComponent<Rigidbody>();
        Vector3 targetVel = targetRb != null ? targetRb.linearVelocity : Vector3.zero;

        if (!TargetIndicator.TryCalculateInterceptPosition(
                ship.position,
                shooterVel,
                target.position,
                targetVel,
                ProjectileSpeed,
                out Vector3 interceptPos))
        {
            interceptPos = target.position;
        }

        Vector3 toIntercept = interceptPos - ship.position;
        if (toIntercept.sqrMagnitude < 1f) return convergencePoint;

        // Keep AI muzzle gimbal strictly inside a tight forward nose cone (never sideways/backwards)
        const float maxAiGimbalDeg = 7.5f;
        Vector3 clampedDir = Vector3.RotateTowards(ship.forward, toIntercept.normalized, maxAiGimbalDeg * Mathf.Deg2Rad, 0f);
        float targetDist = Mathf.Clamp(toIntercept.magnitude, _minDynamicConvergence, _maxDynamicConvergence);
        return ship.position + (clampedDir.normalized * targetDist);
    }

    private Transform FindClosestHostileInCone(Transform ship, Vector3 aimDir, float maxAngleDeg)
    {
        if (_radarScreen == null || _radarScreen.TargetsInRangeList == null) return null;
        Transform best = null;
        float bestAngle = maxAngleDeg;
        var list = _radarScreen.TargetsInRangeList;
        for (int i = 0; i < list.Count; i++)
        {
            Transform t = list[i];
            if (t == null || !t.gameObject.activeInHierarchy || IsFriendlyTarget(t)) continue;
            Vector3 dir = t.position - ship.position;
            if (dir.sqrMagnitude < 1f) continue;
            float ang = Vector3.Angle(aimDir, dir);
            if (ang < bestAngle)
            {
                bestAngle = ang;
                best = t;
            }
        }
        return best;
    }

    private void FireProjectile(Vector3 aimPoint)
    {
        Transform ship = _ownerRoot != null ? _ownerRoot : EntityRootUtility.ResolveShipTransform(this, _rigidBody);
        Transform muzzle = _muzzle != null ? _muzzle : transform;

        Vector3 aimDirection = (aimPoint - muzzle.position);
        if (aimDirection.sqrMagnitude < 0.001f)
        {
            aimDirection = ship.forward;
        }
        aimDirection.Normalize();

        float spread = _baseDispersionDegrees + (_heat * _heatDispersionBonus);
        Quaternion baseRotation = Quaternion.LookRotation(aimDirection, ship.up);
        if (spread > 0.001f)
        {
            baseRotation *= Quaternion.Euler(Random.Range(-spread, spread), Random.Range(-spread, spread), 0f);
        }

        Vector3 fireDirection = baseRotation * Vector3.forward;
        Vector3 spawnPosition = muzzle.position + (fireDirection * _muzzleForwardOffset);

        PlayFireAudio(muzzle.position);
        SpawnMuzzleEffects(muzzle.position, baseRotation, fireDirection);

        float jitter = Random.Range(0.94f, 1.06f);
        _coolDown = _coolDownTime * jitter;

        _heat = Mathf.Min(1f, _heat + _heatPerShot);
        if (_heat >= 1f)
        {
            _isJammed = true;
            if (_visualProfile != null && _visualProfile.blasterOverheatSFX != null)
            {
                AudioPoolManager.Instance.PlayOneShot(muzzle.position, _visualProfile.blasterOverheatSFX, 0.9f, 1f, 0.02f, 0.02f);
            }
        }

        bool fullCharge = _capacitor >= _costPerShot;
        _capacitor = Mathf.Max(_capacitor - _costPerShot, 0f);

        _shotCounter++;
        bool isTracer = (_shotCounter % Mathf.Max(1, _tracerInterval)) == 0;

        Projectile prefab = (fullCharge || _weakProjectilePrefab == null) ? _projectilePrefab : _weakProjectilePrefab;
        if (prefab == null) return;

        string poolKey = null;
        Projectile projectile;
        if (_usePooling)
        {
            poolKey = $"Proj_{prefab.name}";
            GameObject pooledGo = VfxPoolManager.Instance.Get(poolKey, prefab.gameObject, spawnPosition, baseRotation);
            pooledGo.SetActive(false);
            projectile = pooledGo.GetComponent<Projectile>();
        }
        else
        {
            projectile = Instantiate(prefab, spawnPosition, baseRotation);
            projectile.gameObject.SetActive(false);
        }

        if (projectile == null) return;

        Vector3 shipVelocity = _rigidBody != null ? _rigidBody.linearVelocity : Vector3.zero;
        int shotDamage = fullCharge ? _damage : Mathf.Max(1, (int)(_damage * 0.1f));
        GameObject ownerGo = ship != null ? ship.gameObject : null;
        projectile.Init(_launchForce, shotDamage, _duration, shipVelocity, Vector3.zero, ownerGo, _isPlayerWeapon, isTracer, _ownerColliders, poolKey, _visualProfile);
        projectile.gameObject.SetActive(true);
    }

    private void PlayFireAudio(Vector3 pos)
    {
        bool playedLayered = false;
        if (_visualProfile != null)
        {
            if (_visualProfile.blasterFireTransient != null)
            {
                AudioPoolManager.Instance.PlayOneShot(pos, _visualProfile.blasterFireTransient, 0.72f, 1f, 0.06f, 0.06f);
                playedLayered = true;
            }
            if (_visualProfile.blasterFireSub != null)
            {
                AudioPoolManager.Instance.PlayOneShot(pos, _visualProfile.blasterFireSub, 0.55f, 1f, 0.05f, 0.05f);
                playedLayered = true;
            }
            if (_visualProfile.blasterFireTail != null)
            {
                AudioPoolManager.Instance.PlayOneShot(pos, _visualProfile.blasterFireTail, 0.4f, 1f, 0.04f, 0.05f);
            }
        }

        if (!playedLayered && _fireSound != null && _audioSource != null && _audioSource.isActiveAndEnabled)
        {
            _audioSource.pitch = Random.Range(0.94f, 1.06f);
            _audioSource.PlayOneShot(_fireSound);
        }
    }

    private void SpawnMuzzleEffects(Vector3 muzzlePos, Quaternion rot, Vector3 dir)
    {
        GameObject muzzleVfx = _muzzleFlashOverride != null
            ? _muzzleFlashOverride
            : (_visualProfile != null ? _visualProfile.blasterMuzzleVFX : null);

        if (muzzleVfx != null)
        {
            VfxPoolManager.Instance.SpawnTimed($"Muzzle_{muzzleVfx.name}", muzzleVfx, muzzlePos, rot, 0.35f, _muzzle);
        }

        Color flashCol = _visualProfile != null
            ? _visualProfile.blasterColor
            : (_isPlayerWeapon ? new Color(0.25f, 0.85f, 1f, 1f) : new Color(1f, 0.38f, 0.1f, 1f));
        DynamicCombatLighting.Instance.MuzzleFlash(muzzlePos, flashCol, _isPlayerWeapon ? 1.15f : 0.75f);

        if (_isPlayerWeapon && _cameraJuice != null)
        {
            _cameraJuice.TriggerMuzzleFlashImpulse(-dir);
        }
    }

    private void UpdateBarrelHeatGlow()
    {
        if (_barrelHeatRenderer == null) return;
        if (_barrelMpb == null) _barrelMpb = new MaterialPropertyBlock();
        _barrelHeatRenderer.GetPropertyBlock(_barrelMpb);
        Color glow = Color.Lerp(Color.black, new Color(3.2f, 0.55f, 0.1f, 1f), _heat * _heat);
        _barrelMpb.SetColor(PropEmissionColor, glow);
        _barrelHeatRenderer.SetPropertyBlock(_barrelMpb);
    }

    private bool IsFriendlyTarget(Transform target)
    {
        if (target == null) return true;
        int playerLayer = LayerMask.NameToLayer("Player");
        int playerShieldLayer = LayerMask.NameToLayer("PlayerShield");
        int enemyLayer = LayerMask.NameToLayer("Enemy");
        int enemyShieldLayer = LayerMask.NameToLayer("EnemyShield");
        int layer = target.gameObject.layer;
        // Player weapon: don't target player/friendly layers
        if (_isPlayerWeapon)
            return layer == playerLayer || layer == playerShieldLayer;
        // AI weapon: don't target enemy layers
        return layer == enemyLayer || layer == enemyShieldLayer;
    }
}
