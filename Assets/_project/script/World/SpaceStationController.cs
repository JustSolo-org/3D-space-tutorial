using System;
using UnityEngine;

/// <summary>
/// Full 3D physical Space Station controller.
/// Handles rotating habitation ring, Shield + Hull damage, optional defense turrets, and mission integration.
/// </summary>
public class SpaceStationController : MonoBehaviour
{
    [Header("Identity & Vitals")]
    [SerializeField] private string _displayName = "ORBITAL HUB ALPHA";
    [SerializeField] private int _maxHull = 18000;
    [SerializeField] private int _maxShield = 12000;

    [Header("References")]
    [SerializeField] private Transform _rotatingRing;
    [SerializeField] private float _ringSpinSpeed = 4.5f;
    [SerializeField] private DamageHandler _hullDamage;
    [SerializeField] private Shield _shield;
    [SerializeField] private Transform[] _turretMuzzles = Array.Empty<Transform>();
    [SerializeField] private GameObject _turretProjectilePrefab;

    [Header("Defense Turrets")]
    [SerializeField] private float _defenseRange = 950f;
    [SerializeField] private float _fireCooldown = 1.35f;
    [SerializeField] private int _turretDamage = 95;
    [SerializeField] private float _turretProjectileSpeed = 320f;
    [SerializeField] private LayerMask _enemyLayerMask = 1 << 9;

    private readonly Collider[] _scanBuffer = new Collider[32];
    private float _fireTimer;
    private int _muzzleIdx;
    private Collider[] _ownColliders;
    private bool _defenseActive;
    
    // Cache shield's DamageHandler for direct health reads (avoids stale values)
    private DamageHandler _shieldDamageHandler;

    public string DisplayName => _displayName;
    public int HullHealth => _hullDamage != null ? _hullDamage.Health : 0;
    public int HullMaxHealth => _hullDamage != null ? Mathf.Max(1, _hullDamage.MaxHealth) : _maxHull;
    
    /// <summary>
    /// Reads shield health directly from DamageHandler for up-to-date values
    /// </summary>
    public int ShieldHealth
    {
        get
        {
            if (_shield == null || !_shield.gameObject.activeInHierarchy) return 0;
            // Try cached DamageHandler first
            if (_shieldDamageHandler != null) return _shieldDamageHandler.Health;
            // Fallback to shield component
            return _shield.CurrentHealth;
        }
    }
    
    public int ShieldMaxHealth
    {
        get
        {
            if (_shield == null) return _maxShield;
            if (_shieldDamageHandler != null) return Mathf.Max(1, _shieldDamageHandler.MaxHealth);
            return Mathf.Max(1, _shield.MaxHealth);
        }
    }
    
    public float HullPercent => Mathf.Clamp01((float)HullHealth / HullMaxHealth);
    public float ShieldPercent => Mathf.Clamp01((float)ShieldHealth / ShieldMaxHealth);
    public bool IsDestroyed { get; private set; }

    public event Action OnStationDestroyed;

    private void Awake()
    {
        if (_hullDamage == null) _hullDamage = GetComponent<DamageHandler>();
        if (_shield == null) _shield = GetComponentInChildren<Shield>(true);
        
        // Cache shield's DamageHandler for direct health reads
        if (_shield != null)
        {
            _shieldDamageHandler = _shield.GetComponent<DamageHandler>();
        }
        
        _ownColliders = GetComponentsInChildren<Collider>(true);
    }

    private void OnEnable()
    {
        if (_hullDamage != null)
        {
            _hullDamage.ObjectDestroyed.AddListener(HandleHullDestroyed);
        }
    }

    private void OnDisable()
    {
        if (_hullDamage != null)
        {
            _hullDamage.ObjectDestroyed.RemoveListener(HandleHullDestroyed);
        }
    }

    public void ResetForMission(bool enableActiveDefense)
    {
        IsDestroyed = false;
        _defenseActive = enableActiveDefense;
        _fireTimer = 1.0f;

        gameObject.SetActive(true);

        if (_hullDamage != null)
        {
            _hullDamage.Init(_maxHull);
        }

        if (_shield != null)
        {
            _shield.gameObject.SetActive(true);
            _shield.Init(_maxShield);
            // Refresh cache after init
            _shieldDamageHandler = _shield.GetComponent<DamageHandler>();
        }
    }

    public void SetDefenseActive(bool active)
    {
        _defenseActive = active;
    }

    private void Update()
    {
        if (_rotatingRing != null)
        {
            _rotatingRing.Rotate(Vector3.up, _ringSpinSpeed * Time.deltaTime, Space.Self);
        }

        if (!_defenseActive || IsDestroyed) return;
        UpdateDefenseTurrets();
    }

    private void UpdateDefenseTurrets()
    {
        if (_turretMuzzles == null || _turretMuzzles.Length == 0 || _turretProjectilePrefab == null) return;

        _fireTimer -= Time.deltaTime;
        if (_fireTimer > 0f) return;

        Transform target = FindNearestHostile();
        if (target == null)
        {
            _fireTimer = 0.4f;
            return;
        }

        Transform muzzle = _turretMuzzles[_muzzleIdx % _turretMuzzles.Length];
        _muzzleIdx++;
        if (muzzle == null) return;

        Vector3 aimDir = (target.position - muzzle.position).normalized;
        muzzle.rotation = Quaternion.LookRotation(aimDir);

        GameObject projObj = VfxPoolManager.Instance.Get(
            "StationTurretBolt",
            _turretProjectilePrefab,
            muzzle.position + aimDir * 4f,
            Quaternion.LookRotation(aimDir));

        if (projObj != null && projObj.TryGetComponent<Projectile>(out var proj))
        {
            int force = Mathf.RoundToInt(_turretProjectileSpeed / Projectile.ReferenceFixedDelta);
            proj.Init(force, _turretDamage, 3.2f, Vector3.zero, Vector3.zero, gameObject, false, true, _ownColliders, "StationTurretBolt", null);
        }

        _fireTimer = _fireCooldown;
    }

    private Transform FindNearestHostile()
    {
        int hits = Physics.OverlapSphereNonAlloc(transform.position, _defenseRange, _scanBuffer, _enemyLayerMask);
        float bestDist = _defenseRange * _defenseRange;
        Transform best = null;
        for (int i = 0; i < hits; i++)
        {
            var col = _scanBuffer[i];
            if (col == null) continue;
            var root = EntityRootUtility.ResolveEntityRoot(col.transform);
            if (root == null || root == transform || !root.gameObject.activeInHierarchy) continue;
            float d2 = (root.position - transform.position).sqrMagnitude;
            if (d2 < bestDist)
            {
                bestDist = d2;
                best = root;
            }
        }
        return best;
    }

    private void HandleHullDestroyed()
    {
        if (IsDestroyed) return;
        IsDestroyed = true;
        OnStationDestroyed?.Invoke();
    }
}
