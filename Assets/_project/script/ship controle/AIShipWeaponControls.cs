using UnityEngine;

/// <summary>
/// Controls AI primary/secondary firing gates using predicted intercept alignment,
/// angular-rate stability checks, and obstacle-avoidance suppression so AI ships
/// fire accurate bursts on target rather than spraying during turns.
/// </summary>
public class AIShipWeaponControls : WeaponControlsBase
{
    public override bool PrimaryFired => _firePrimary;
    public override bool SecondaryFired => _fireSecondary;
    public Transform CurrentTarget => _target;

    [SerializeField] private float _primaryMaxAngleDeg = 10.5f;
    [SerializeField] private float _secondaryMaxAngleDeg = 14f;
    [SerializeField] private float _maxFiringAngularSpeed = 1.85f;
    [SerializeField] private float _burstDuration = 1.6f;
    [SerializeField] private float _burstPauseDuration = 0.9f;
    [SerializeField] private float _missionStartGraceSeconds = 5.5f;
    [SerializeField] private float _spawnWeaponsHoldSeconds = 2.0f;

    private bool _firePrimary, _fireSecondary;
    private float _burstTimer, _burstCooldownTimer, _spawnHoldTimer;
    private Transform _shipTransform, _target;
    private Rigidbody _shipRigidbody, _cachedTargetRb;
    private ShipControl _shipControl;
    private AIShipMovementControls _aiMovement;
    private float _attackRange;
    private int _layerMask;

    private void Awake()
    {
        _shipRigidbody = GetComponentInParent<Rigidbody>();
        _shipControl = GetComponentInParent<ShipControl>();
        _shipTransform = _shipControl != null
            ? _shipControl.transform
            : (_shipRigidbody != null ? _shipRigidbody.transform : transform);
        _aiMovement = _shipTransform.GetComponentInChildren<AIShipMovementControls>(true);
    }

    private void OnEnable()
    {
        _spawnHoldTimer = _spawnWeaponsHoldSeconds;
        _burstTimer = 0f;
        _burstCooldownTimer = 0f;
        _firePrimary = false;
        _fireSecondary = false;
    }

    private void Update()
    {
        if (_shipTransform == null) _shipTransform = EntityRootUtility.ResolveShipTransform(this, _shipRigidbody);
        if (_spawnHoldTimer > 0f) _spawnHoldTimer -= Time.deltaTime;
        if (_burstCooldownTimer > 0f) _burstCooldownTimer -= Time.deltaTime;

        bool wantsPrimary = CanFirePrimary();
        if (wantsPrimary)
        {
            if (_burstCooldownTimer > 0f)
            {
                wantsPrimary = false;
            }
            else
            {
                _burstTimer += Time.deltaTime;
                if (_burstTimer >= _burstDuration)
                {
                    _burstTimer = 0f;
                    _burstCooldownTimer = _burstPauseDuration;
                    wantsPrimary = false;
                }
            }
        }
        else
        {
            _burstTimer = Mathf.Max(0f, _burstTimer - Time.deltaTime * 1.5f);
        }

        _firePrimary = wantsPrimary;
        _fireSecondary = CanFireSecondary();
    }

    private bool IsStableToFire()
    {
        if (GameManager.Instance != null && (GameManager.Instance.IsInStartMenu || GameManager.Instance.IsPaused)) return false;
        if (MissionManager.Instance != null && MissionManager.Instance.IsMissionActive &&
            MissionManager.Instance.ElapsedSeconds < _missionStartGraceSeconds)
        {
            return false;
        }
        if (_spawnHoldTimer > 0f) return false;
        if (_target == null || !_target.gameObject.activeInHierarchy) return false;
        if (_aiMovement != null && _aiMovement.IsAvoidingHard) return false;
        if (_shipRigidbody != null && _shipRigidbody.angularVelocity.magnitude > _maxFiringAngularSpeed) return false;
        return true;
    }

    private Vector3 ResolveInterceptPosition()
    {
        if (_target == null) return Vector3.zero;
        if (_cachedTargetRb == null || _cachedTargetRb.transform != _target)
        {
            _cachedTargetRb = _target.GetComponent<Rigidbody>();
        }

        Vector3 shooterVel = _shipRigidbody != null ? _shipRigidbody.linearVelocity : Vector3.zero;
        Vector3 targetVel = _cachedTargetRb != null ? _cachedTargetRb.linearVelocity : Vector3.zero;
        float speed = _shipControl != null ? _shipControl.PrimaryProjectileSpeed : 220f;

        if (TargetIndicator.TryCalculateInterceptPosition(
                _shipTransform.position,
                shooterVel,
                _target.position,
                targetVel,
                speed,
                out Vector3 intercept))
        {
            return intercept;
        }
        return _target.position;
    }

    private bool CanFirePrimary()
    {
        if (!IsStableToFire()) return false;

        Vector3 interceptPos = ResolveInterceptPosition();
        Vector3 toIntercept = interceptPos - _shipTransform.position;
        float maxGunRange = Mathf.Max(380f, _attackRange * 0.90f);
        if (toIntercept.sqrMagnitude > maxGunRange * maxGunRange || toIntercept.sqrMagnitude < 1f) return false;

        float angle = Vector3.Angle(_shipTransform.forward, toIntercept);
        if (angle <= _primaryMaxAngleDeg) return true;

        // Raycast fallback along true ship nose: fire only if boresight intersects a valid target
        if (Physics.Raycast(_shipTransform.position, _shipTransform.forward, out RaycastHit hit, maxGunRange, _layerMask, QueryTriggerInteraction.Ignore))
        {
            Transform hitRoot = EntityRootUtility.ResolveEntityRoot(hit.collider.transform);
            if (hitRoot != _shipTransform && (hitRoot == _target || IsValidTarget(hitRoot))) return true;
        }
        return false;
    }

    private bool CanFireSecondary()
    {
        if (!IsStableToFire()) return false;

        Vector3 toTarget = _target.position - _shipTransform.position;
        float sqrDist = toTarget.sqrMagnitude;
        if (sqrDist > _attackRange * _attackRange || sqrDist < 110f * 110f) return false;

        if (Vector3.Angle(_shipTransform.forward, toTarget) <= _secondaryMaxAngleDeg) return true;

        if (Physics.SphereCast(_shipTransform.position, 3.5f, _shipTransform.forward, out RaycastHit hit, _attackRange, _layerMask, QueryTriggerInteraction.Ignore))
        {
            Transform hitRoot = EntityRootUtility.ResolveEntityRoot(hit.collider.transform);
            if (hitRoot != _shipTransform && (hitRoot == _target || IsValidTarget(hitRoot))) return true;
        }
        return false;
    }

    private bool IsValidTarget(Transform hitTarget)
    {
        if (hitTarget == null) return false;
        // Never fire blindly at non-target world structures (e.g. SpaceStation on Layer Player)
        return hitTarget == _target || hitTarget.CompareTag("Player");
    }

    public void SetTarget(Transform target, float attackRange, int targetMask)
    {
        _target = target;
        _cachedTargetRb = target != null ? target.GetComponent<Rigidbody>() : null;
        _attackRange = attackRange;
        _layerMask = targetMask;
    }
}
