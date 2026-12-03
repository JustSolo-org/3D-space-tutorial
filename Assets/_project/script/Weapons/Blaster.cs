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

    [BoxGroup("Assist & Auto-Fire")]
    [SerializeField] private bool _enableGimbalAssist = true;
    [BoxGroup("Assist & Auto-Fire")]
    [SerializeField] [Range(0f, 8f)] private float _gimbalAssistAngle = 3.2f;
    [BoxGroup("Assist & Auto-Fire")]
    [SerializeField] private bool _autoFireEnabled;
    [BoxGroup("Assist & Auto-Fire")]
    [SerializeField] [Range(0.5f, 10f)] private float _autoFireAngle = 4f;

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
    private bool _isPlayerWeapon;
    private float _heat;
    private bool _isJammed;
    private int _shotCounter;
    private float _staggerDelay;
    private bool _wasTriggerHeld;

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
        Transform ownerRoot = null)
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

        _ownerRoot = ownerRoot != null ? ownerRoot : (rigidBody != null ? rigidBody.transform : transform.root);
        _isPlayerWeapon = _ownerRoot != null && _ownerRoot.CompareTag("Player");
        _ownerColliders = _ownerRoot != null ? _ownerRoot.GetComponentsInChildren<Collider>(true) : null;
        if (_isPlayerWeapon && _radarScreen == null)
        {
            _radarScreen = ResolveActiveRadarScreen(_ownerRoot);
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

    /// <summary>
    /// Staggers multi-barrel fire so dual cannons alternate naturally rather than firing identically.
    /// </summary>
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
        Transform ship = _ownerRoot != null ? _ownerRoot : transform.root;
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

        return ship.position + (ship.forward * dist);
    }

    /// <summary>
    /// Fixed-distance ship bore point used by the 3rd-person HUD bore pipper so it never jumps when target distance changes.
    /// </summary>
    public Vector3 GetFixedBorePoint()
    {
        Transform ship = _ownerRoot != null ? _ownerRoot : transform.root;
        return ship.position + (ship.forward * _convergenceDistance);
    }

    private Vector3 ResolveAimPoint(out bool hasAssistedTarget, out float angleToIntercept)
    {
        hasAssistedTarget = false;
        angleToIntercept = float.MaxValue;

        Transform ship = _ownerRoot != null ? _ownerRoot : transform.root;
        Vector3 convergencePoint = GetCurrentConvergencePoint();

        if (!_isPlayerWeapon || _radarScreen == null)
        {
            return convergencePoint;
        }

        Transform target = _radarScreen.LockedOnTarget != null ? _radarScreen.LockedOnTarget : _radarScreen.LockCandidate;
        if (target == null || !target.gameObject.activeInHierarchy)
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

        angleToIntercept = Vector3.Angle(ship.forward, toIntercept);
        hasAssistedTarget = true;

        if (_enableGimbalAssist && angleToIntercept <= _gimbalAssistAngle)
        {
            return interceptPos;
        }

        return convergencePoint;
    }

    private void FireProjectile(Vector3 aimPoint)
    {
        Transform ship = _ownerRoot != null ? _ownerRoot : transform.root;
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

        if (_fireSound != null && _audioSource != null)
        {
            _audioSource.pitch = Random.Range(0.94f, 1.06f);
            _audioSource.PlayOneShot(_fireSound);
        }

        float jitter = Random.Range(0.94f, 1.06f);
        _coolDown = _coolDownTime * jitter;

        _heat = Mathf.Min(1f, _heat + _heatPerShot);
        if (_heat >= 1f)
        {
            _isJammed = true;
        }

        bool fullCharge = _capacitor >= _costPerShot;
        _capacitor = Mathf.Max(_capacitor - _costPerShot, 0f);

        _shotCounter++;
        bool isTracer = (_shotCounter % Mathf.Max(1, _tracerInterval)) == 0;

        Projectile prefab = (fullCharge || _weakProjectilePrefab == null) ? _projectilePrefab : _weakProjectilePrefab;
        if (prefab == null) return;

        Projectile projectile = Instantiate(prefab, spawnPosition, baseRotation);
        projectile.gameObject.SetActive(false);

        Vector3 shipVelocity = _rigidBody != null ? _rigidBody.linearVelocity : Vector3.zero;
        int shotDamage = fullCharge ? _damage : Mathf.Max(1, (int)(_damage * 0.1f));
        GameObject ownerGo = ship != null ? ship.gameObject : null;
        projectile.Init(_launchForce, shotDamage, _duration, shipVelocity, Vector3.zero, ownerGo, _isPlayerWeapon, isTracer, _ownerColliders);
        projectile.gameObject.SetActive(true);
    }
}