using System.Collections.Generic;
using Sirenix.OdinInspector;
using UnityEngine;

public class ShipControl : MonoBehaviour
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
        ResolveInputControls();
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
    }

    private void DestroyShip()
    {
        gameObject.SetActive(false);
    }

    private void OnHealthChanged()
    {
    }

    private void Start()
    {
        ResolveInputControls();

        if (_engines != null && MovementInput != null)
        {
            float totalThrust = _shipData != null ? _shipData.ThrustForce : 7500f;
            float force = totalThrust / _engines.Count;
            foreach (ShipEngine engine in _engines)
            {
                if (engine != null)
                {
                    engine.init(MovementInput, _rigidBody, force);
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
                    blaster.Init(WeaponInput, _shipData.BlasterCooldown, _shipData.BlasterLaunchForce, _shipData.BlasterProjectileDuration, _shipData.BlasterDamage, _rigidBody, ownerRoot: transform);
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
                    launcher.Init(WeaponInput, transform);
                }
            }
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
}

public class ShipController : ShipControl
{
}
