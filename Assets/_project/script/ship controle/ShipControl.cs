using System;
using System.Collections.Generic;
using Sirenix.OdinInspector;
using UnityEngine;

public class ShipControl : MonoBehaviour, IShipTelemetry
{
    [BoxGroup("Ship input controls")]
    [InlineEditor(InlineEditorObjectFieldModes.Foldout)]
    [SerializeField]
    [Required]
    protected MovementControlsBase _movementControls;

    [BoxGroup("Ship input controls")]
    [InlineEditor(InlineEditorObjectFieldModes.Foldout)]
    [SerializeField]
    [Required]
    protected WeaponControlsBase _weaponControls;

    [InlineEditor(InlineEditorObjectFieldModes.Foldout)]
    [SerializeField]
    [Required]
    private ShipDataSo _shipData;

    [BoxGroup("Ship Visuals (New)")]
    [InlineEditor(InlineEditorObjectFieldModes.Foldout)]
    [SerializeField]
    private ShipVisualProfile _visualProfile;

    [BoxGroup("Ship Visuals (New)")]
    [SerializeField]
    private ShipMountRig _mountRig;

    [BoxGroup("Ship Visuals (New)")]
    [SerializeField]
    private GameObject _wingtipTrailPrefab;

    [BoxGroup("Ship components")]
    [SerializeField]
    private Shield _shield;

    [BoxGroup("Ship components")]
    [SerializeField]
    [Required]
    private List<ShipEngine> _engines;

    [BoxGroup("Ship components")]
    [SerializeField]
    private List<Blaster> _blasters;

    [BoxGroup("Ship components")]
    [SerializeField]
    protected List<MissileLauncher> _missileLaunchers;

    [BoxGroup("Ship components")]
    [SerializeField]
    private AnimateCocpitcontroles _cockpitControls;

    private Rigidbody _rigidBody;
    protected DamageHandler _damageHandler;

    private float _missionHealthScale = 1f;
    private float _missionShieldScale = 1f;

    [ShowInInspector]
    [Range(-1f, 1f)]
    private float _pitchAmount, _rollAmount, _yawAmount = 0f;

    private IMovementControls MovementInput => _movementControls;
    private IWeaponControls WeaponInput => _weaponControls;

    // IShipTelemetry implementation
    public event Action<ShipTelemetryData> OnTelemetryUpdate;
    public ShipTelemetryData CurrentTelemetry { get; private set; }
    public ShipVisualProfile VisualProfile => _visualProfile;
    public ShipMountRig MountRig => _mountRig;

    // Cached telemetry components
    private int _currentHull;
    private int _maxHull;
    private int _currentShield;
    private int _maxShield;
    private int _missilesRemaining;
    private int _maxMissiles;
    private int _missileReloads;
    private Transform _lockedTarget;
    private float _closureRate;
    private bool _sensorsJammed;
    private DamageHandler _shieldDamageHandler;
    private RadarScreen _radarScreen;

    public IReadOnlyList<Blaster> Blasters => _blasters;
    public IReadOnlyList<MissileLauncher> MissileLaunchers => _missileLaunchers;
    public RadarScreen RadarScreen => _radarScreen;
    public Shield ShieldComponent => _shield;
    public DamageHandler HullDamageHandler => _damageHandler;

    public float PrimaryProjectileSpeed =>
        _blasters != null && _blasters.Count > 0 && _blasters[0] != null
            ? _blasters[0].ProjectileSpeed
            : (_shipData != null ? Projectile.CalculateSpeed(_shipData.BlasterLaunchForce, 1f) : 200f);

    public Vector3 PrimaryConvergencePoint
    {
        get
        {
            if (_blasters != null && _blasters.Count > 0 && _blasters[0] != null)
            {
                return _blasters[0].GetFixedBorePoint();
            }
            return transform.position + (transform.forward * 350f);
        }
    }

    public bool AutoFireEnabled
    {
        get => _blasters != null && _blasters.Count > 0 && _blasters[0] != null && _blasters[0].AutoFireEnabled;
        set
        {
            if (_blasters == null) return;
            foreach (Blaster blaster in _blasters)
            {
                if (blaster != null) blaster.AutoFireEnabled = value;
            }
        }
    }

    private void Awake()
    {
        _rigidBody = GetComponent<Rigidbody>();
        _damageHandler = GetComponent<DamageHandler>();
        if (_shield == null)
        {
            _shield = GetComponentInChildren<Shield>();
        }
        _shieldDamageHandler = _shield != null ? _shield.GetComponent<DamageHandler>() : null;

        if (_engines == null || _engines.Count == 0)
        {
            _engines = new List<ShipEngine>(GetComponentsInChildren<ShipEngine>(true));
        }
        if (_blasters == null || _blasters.Count == 0)
        {
            _blasters = new List<Blaster>(GetComponentsInChildren<Blaster>(true));
        }
        if (_missileLaunchers == null || _missileLaunchers.Count == 0)
        {
            _missileLaunchers = new List<MissileLauncher>(GetComponentsInChildren<MissileLauncher>(true));
        }

        _radarScreen = GetComponentInChildren<RadarScreen>(true);
        if (_radarScreen == null && CompareTag("Player"))
        {
            _radarScreen = FindAnyObjectByType<RadarScreen>();
        }

        // Auto-discover mount rig if not assigned
        if (_mountRig == null)
        {
            _mountRig = GetComponent<ShipMountRig>();
            if (_mountRig == null)
            {
                _mountRig = gameObject.AddComponent<ShipMountRig>();
            }
            _mountRig.AutoDiscover();
        }
        else
        {
            _mountRig.RecalculateBounds();
        }

        ResolveInputControls();
        
        // Subscribe to mobile settings changes for runtime input switching
        MobileControlSettings.SettingsChanged += OnMobileSettingsChanged;
    }

    private void ResolveInputControls()
    {
        bool isPlayer = this is not EnemyShipController && CompareTag("Player");
        bool useMobile = isPlayer && MobileControlSettings.IsMobileInputActive;

        if (useMobile)
        {
            MobileMovementControls mobileMove = ShipInputManager.GetMovementControls(ShipInputManager.InputType.HumanMobile) as MobileMovementControls;
            if (mobileMove != null)
            {
                mobileMove.SetShipTransform(transform);
                _movementControls = mobileMove;
            }
            _weaponControls = ShipInputManager.GetWeaponControls(ShipInputManager.InputType.HumanMobile) as WeaponControlsBase;
        }

        if (_movementControls == null)
        {
            _movementControls = GetComponentInChildren<MovementControlsBase>();
            if (_movementControls == null && isPlayer)
            {
                _movementControls = FindAnyObjectByType<DesktopMovementControls>();
            }
        }
        if (_weaponControls == null)
        {
            _weaponControls = GetComponentInChildren<WeaponControlsBase>();
            if (_weaponControls == null && isPlayer)
            {
                _weaponControls = FindAnyObjectByType<DesktopWeaponControls>();
            }
        }
    }

    public virtual void OnEnable()
    {
        if (_damageHandler == null) _damageHandler = GetComponent<DamageHandler>();
        if (_damageHandler != null)
        {
            int baseHp = _shipData != null ? _shipData.MaxHealth : 5000;
            _damageHandler.Init(Mathf.Max(1, Mathf.RoundToInt(baseHp * _missionHealthScale)));
            _damageHandler.HealthChanged.AddListener(OnHealthChanged);
            _damageHandler.ObjectDestroyed.AddListener(DestroyShip);
        }

        // Initialize hull/shield tracking
        _maxHull = _damageHandler != null ? _damageHandler.MaxHealth : (_shipData != null ? _shipData.MaxHealth : 5000);
        _currentHull = _damageHandler != null ? _damageHandler.Health : _maxHull;

        if (_shield != null)
        {
            var shieldDamageHandler = _shield.GetComponent<DamageHandler>();
            if (shieldDamageHandler != null)
            {
                _maxShield = shieldDamageHandler.MaxHealth;
                _currentShield = shieldDamageHandler.Health;
            }
            else
            {
                _maxShield = _shipData != null ? _shipData.ShieldStrength : 5000;
                _currentShield = _maxShield;
            }
        }

        // Initialize missile counts
        _maxMissiles = 0;
        _missilesRemaining = 0;
        _missileReloads = 0;
        if (_missileLaunchers != null)
        {
            foreach (var launcher in _missileLaunchers)
            {
                if (launcher != null)
                {
                    _maxMissiles += launcher.MissileCapacity;
                    _missilesRemaining += launcher.Missiles;
                    _missileReloads += launcher.Reloads;
                }
            }
        }

        // Register with PlayerShipRegistry if this is the player
        bool isPlayer = this is not EnemyShipController && CompareTag("Player");
        if (isPlayer)
        {
            PlayerShipRegistry.Register(this, _mountRig, _visualProfile);
        }
    }

    public void ApplyMissionScaling(float healthScale, float shieldScale, bool isBoss)
    {
        _missionHealthScale = Mathf.Max(0.2f, healthScale);
        _missionShieldScale = Mathf.Max(0.2f, shieldScale);
        if (isBoss)
        {
            transform.localScale *= 1.35f;
        }
        if (_damageHandler != null)
        {
            int baseHp = _shipData != null ? _shipData.MaxHealth : 5000;
            _damageHandler.Init(Mathf.Max(1, Mathf.RoundToInt(baseHp * _missionHealthScale)));
        }
        if (_shield != null)
        {
            int baseShield = _shipData != null ? _shipData.ShieldStrength : 5000;
            _shield.Init(Mathf.Max(1, Mathf.RoundToInt(baseShield * _missionShieldScale)));
        }
    }

    protected virtual void OnDisable()
    {
        if (_damageHandler != null)
        {
            _damageHandler.HealthChanged.RemoveListener(OnHealthChanged);
            _damageHandler.ObjectDestroyed.RemoveListener(DestroyShip);
        }

        // Unsubscribe from mobile settings changes
        MobileControlSettings.SettingsChanged -= OnMobileSettingsChanged;

        // Unregister from PlayerShipRegistry
        bool isPlayer = this is not EnemyShipController && CompareTag("Player");
        if (isPlayer)
        {
            PlayerShipRegistry.Unregister(this);
        }
    }

    /// <summary>
    /// Called when mobile control settings change at runtime (e.g., switching between touch/gyro/desktop)
    /// </summary>
    private void OnMobileSettingsChanged()
    {
        // Only re-resolve for player ships, not AI
        if (this is EnemyShipController) return;
        if (!CompareTag("Player")) return;
        
        ResolveInputControls();
        
        // Re-initialize blasters with new weapon input if needed
        if (_blasters != null && WeaponInput != null && _shipData != null)
        {
            foreach (Blaster blaster in _blasters)
            {
                if (blaster != null)
                {
                    blaster.Init(WeaponInput, _shipData.BlasterCooldown, _shipData.BlasterLaunchForce, 
                        _shipData.BlasterProjectileDuration, _shipData.BlasterDamage, _rigidBody, 
                        ownerRoot: transform, visualProfile: _visualProfile);
                }
            }
        }
        
        // Re-initialize missile launchers with new weapon input
        if (_missileLaunchers != null && WeaponInput != null)
        {
            foreach (MissileLauncher launcher in _missileLaunchers)
            {
                if (launcher != null)
                {
                    launcher.Init(WeaponInput, transform, _visualProfile, _radarScreen);
                }
            }
        }
        
        // Re-initialize engines with new movement input
        if (_engines != null && MovementInput != null && _shipData != null)
        {
            float totalThrust = _shipData.ThrustForce;
            float force = totalThrust / Mathf.Max(1, _engines.Count);
            foreach (ShipEngine engine in _engines)
            {
                if (engine != null)
                {
                    engine.Init(MovementInput, _rigidBody, force, _visualProfile);
                }
            }
        }
        
        // Update cockpit controls
        if (_cockpitControls != null && MovementInput != null)
        {
            _cockpitControls.Init(MovementInput);
        }
        
        // Update auto-fire setting for mobile
        bool isMobilePlayer = MobileControlSettings.IsMobileInputActive;
        if (_blasters != null)
        {
            foreach (Blaster blaster in _blasters)
            {
                if (blaster != null && isMobilePlayer)
                {
                    blaster.AutoFireEnabled = MobileControlSettings.AutoFire;
                }
            }
        }
    }

    private void DestroyShip()
    {
        gameObject.SetActive(false);
    }

    private void OnHealthChanged()
    {
        if (_damageHandler != null)
        {
            _currentHull = _damageHandler.Health;
            _maxHull = _damageHandler.MaxHealth;
        }
    }

    private void Start()
    {
        ResolveInputControls();

        if (_engines != null && MovementInput != null)
        {
            float totalThrust = _shipData != null ? _shipData.ThrustForce : 7500f;
            float force = totalThrust / Mathf.Max(1, _engines.Count);
            foreach (ShipEngine engine in _engines)
            {
                if (engine != null)
                {
                    engine.Init(MovementInput, _rigidBody, force, _visualProfile);
                }
            }
        }

        if (_blasters != null && _shipData != null && WeaponInput != null)
        {
            bool isMobilePlayer = this is not EnemyShipController && CompareTag("Player") &&
                                  MobileControlSettings.IsMobileInputActive;
            int activeCount = 0;
            for (int i = 0; i < _blasters.Count; i++)
            {
                if (_blasters[i] != null) activeCount++;
            }

            int barrelIndex = 0;
            foreach (Blaster blaster in _blasters)
            {
                if (blaster != null)
                {
                    blaster.Init(WeaponInput, _shipData.BlasterCooldown, _shipData.BlasterLaunchForce, _shipData.BlasterProjectileDuration, _shipData.BlasterDamage, _rigidBody, ownerRoot: transform, visualProfile: _visualProfile);
                    blaster.SetFiringStagger(barrelIndex++, activeCount);
                    if (isMobilePlayer)
                    {
                        blaster.AutoFireEnabled = MobileControlSettings.AutoFire;
                    }
                }
            }
        }

        if (_missileLaunchers != null && WeaponInput != null)
        {
            foreach (MissileLauncher launcher in _missileLaunchers)
            {
                if (launcher != null)
                {
                    launcher.Init(WeaponInput, transform, _visualProfile, _radarScreen);
                }
            }
        }

        if (_mountRig != null && _mountRig.WingtipTrails != null && _mountRig.WingtipTrails.Count > 0)
        {
            var wingtips = GetComponent<SC_WingtipTrailController>();
            if (wingtips == null) wingtips = gameObject.AddComponent<SC_WingtipTrailController>();
            Color? wingCol = _visualProfile != null ? _visualProfile.engineColor : (Color?)null;
            wingtips.Initialize(_mountRig, _rigidBody, _wingtipTrailPrefab, wingCol);
        }

        if (_cockpitControls != null && MovementInput != null)
        {
            _cockpitControls.Init(MovementInput);
        }

        if (_shield != null)
        {
            int baseShield = _shipData != null ? _shipData.ShieldStrength : 5000;
            _shield.Init(Mathf.Max(1, Mathf.RoundToInt(baseShield * _missionShieldScale)));
        }
    }

    public virtual void Update()
    {
        if (MovementInput == null) return;
        _rollAmount = MovementInput.RollAmount;
        _yawAmount = MovementInput.YawAmount;
        _pitchAmount = MovementInput.PitchAmount;
    }

    private void LateUpdate()
    {
        if (GameManager.IsGameplayBlocked) return;
        PublishTelemetry();
    }

    private void FixedUpdate()
    {
        float pitchForce = _shipData != null ? _shipData.PitchForce : 6000f;
        float rollForce = _shipData != null ? _shipData.RollForce : 1000f;
        float yawForce = _shipData != null ? _shipData.YawForce : 2000f;

        if (!Mathf.Approximately(0f, _pitchAmount))
        {
            _rigidBody.AddTorque(transform.right * (pitchForce * _pitchAmount * Time.fixedDeltaTime));
        }

        if (!Mathf.Approximately(0f, _rollAmount))
        {
            _rigidBody.AddTorque(transform.forward * (rollForce * _rollAmount * Time.fixedDeltaTime));
        }

        if (!Mathf.Approximately(0f, _yawAmount))
        {
            _rigidBody.AddTorque(transform.up * (yawForce * _yawAmount * Time.fixedDeltaTime));
        }
    }

    private void PublishTelemetry()
    {
        // Update shield health from cached damage handler if available
        if (_shield != null)
        {
            if (_shieldDamageHandler == null)
            {
                _shieldDamageHandler = _shield.GetComponent<DamageHandler>();
            }
            if (_shieldDamageHandler != null)
            {
                _currentShield = _shieldDamageHandler.Health;
                _maxShield = _shieldDamageHandler.MaxHealth;
            }
        }

        // Update missile counts
        _missilesRemaining = 0;
        _missileReloads = 0;
        if (_missileLaunchers != null)
        {
            foreach (var launcher in _missileLaunchers)
            {
                if (launcher != null)
                {
                    _missilesRemaining += launcher.Missiles;
                    _missileReloads += launcher.Reloads;
                }
            }
        }

        if (_radarScreen != null)
        {
            _lockedTarget = _radarScreen.LockedOnTarget != null ? _radarScreen.LockedOnTarget : _radarScreen.LockCandidate;
        }

        // Compute closure rate to locked target
        _closureRate = 0f;
        if (_lockedTarget != null)
        {
            Vector3 toTarget = _lockedTarget.position - transform.position;
            float distance = toTarget.magnitude;
            if (distance > 0.01f)
            {
                Vector3 relativeVelocity = _rigidBody ? _rigidBody.linearVelocity - (_lockedTarget.GetComponent<Rigidbody>()?.linearVelocity ?? Vector3.zero) : Vector3.zero;
                _closureRate = Vector3.Dot(relativeVelocity, toTarget.normalized);
            }
        }

        // Get throttle/boost from movement input
        float throttle = 0f;
        bool isBoosting = false;
        float boostEnergy = 0f;
        if (MovementInput != null)
        {
            throttle = MovementInput.Throttle;
            isBoosting = MovementInput.IsBoosting;
            boostEnergy = MovementInput.BoostEnergy;
        }

        // Compute G-load (approximate from angular velocity)
        float gLoad = 0f;
        if (_rigidBody != null)
        {
            float angularSpeed = _rigidBody.angularVelocity.magnitude * Mathf.Rad2Deg;
            float centripetalAccel = _rigidBody.linearVelocity.magnitude * angularSpeed * Mathf.Deg2Rad;
            gLoad = centripetalAccel / 9.81f;
        }

        // Compute pitch/roll/yaw in degrees
        Vector3 euler = transform.eulerAngles;
        float pitch = NormalizeAngle(euler.x);
        float roll = NormalizeAngle(euler.z);
        float yaw = euler.y;

        // Capacitor/heat from blasters
        float capacitor = 1f;
        float heat = 0f;
        if (_blasters != null && _blasters.Count > 0)
        {
            float totalHeat = 0f;
            float totalCap = 0f;
            int count = 0;
            foreach (var b in _blasters)
            {
                if (b != null)
                {
                    totalHeat += b.HeatPercent;
                    totalCap += b.CapacitorChargePercentage;
                    count++;
                }
            }
            if (count > 0)
            {
                heat = totalHeat / count;
                capacitor = totalCap / count;
            }
        }

        CurrentTelemetry = new ShipTelemetryData(
            velocity: _rigidBody ? _rigidBody.linearVelocity : Vector3.zero,
            speed: _rigidBody ? _rigidBody.linearVelocity.magnitude : 0f,
            mach: _rigidBody ? _rigidBody.linearVelocity.magnitude / 343f : 0f,
            throttle: throttle,
            isBoosting: isBoosting,
            gLoad: gLoad,
            pitch: pitch,
            roll: roll,
            yaw: yaw,
            hull: _currentHull,
            maxHull: _maxHull,
            shield: _currentShield,
            maxShield: _maxShield,
            capacitor: capacitor,
            heat: heat,
            jammed: _sensorsJammed,
            missiles: _missilesRemaining,
            maxMissiles: _maxMissiles,
            reloads: _missileReloads,
            lockedTarget: _lockedTarget,
            closureRate: _closureRate,
            forward: transform.forward,
            up: transform.up,
            right: transform.right
        );

        OnTelemetryUpdate?.Invoke(CurrentTelemetry);
    }

    private static float NormalizeAngle(float angle)
    {
        if (angle > 180f) angle -= 360f;
        return angle;
    }

    // Public API for external systems (targeting, etc.)
    public void SetLockedTarget(Transform target) => _lockedTarget = target;
    public void SetSensorsJammed(bool jammed) => _sensorsJammed = jammed;
}

public class ShipController : ShipControl
{
}