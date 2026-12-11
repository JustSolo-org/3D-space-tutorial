using System;
using UnityEngine;
using UnityEngine.Events;
using Random = UnityEngine.Random;

public class EnemyShipController : ShipController
{
    [SerializeField] private float _patrolRange = 2000f, _attackRange = 1150f;
    [SerializeField] private float _minCombatDistance = 225f;
    [SerializeField] private float _repositionExtendDistance = 620f;
    [SerializeField] private LayerMask _targetMask, _playerMask;
    [SerializeField] private float _retreatHealthThreshold = 0.25f;
    [SerializeField] private float _retreatExitHealthThreshold = 0.5f; // Exit retreat when health recovers above this
    [SerializeField] private float _maxRetreatTime = 15f; // Maximum time in retreat state
    [SerializeField] private float _maxAttackPassTime = 6.0f;

    private enum EnemyShipState
    {
        None,
        Patrol,
        Attack,
        Reposition,
        Retreat
    }

    private AIShipMovementControls _aiShipMovementControls;
    private AIShipWeaponControls _aiShipWeaponControls;
    private EnemyShipState _state = EnemyShipState.None;
    private Transform _transform;
    private Transform _target;
    private Transform _waypointTarget;
    private float _breakSide = 1f;
    private float _repositionTimer;
    private float _attackPassTimer;
    private Transform _primaryObjectiveTarget;
    private float _objectiveStandoff = 280f;
    private float _aggroPlayerTimer;
    private int _lastObservedHealth = -1;
    private float _retreatStartTime;
    private bool _hasRetreated;

    // Cached player reference to avoid FindWithTag every frame
    private Transform _cachedPlayerTransform;
    private float _playerCacheTimer;
    private readonly RaycastHit[] _repositionHits = new RaycastHit[8];
    private int _solidObstacleMask = -1;

    public Transform PrimaryObjectiveTarget => _primaryObjectiveTarget;

    public void SetObjectiveTarget(Transform target, float customStandoff = 260f)
    {
        _primaryObjectiveTarget = target;
        if (customStandoff > 10f) _objectiveStandoff = customStandoff;
    }

    private Transform ResolveCombatTarget()
    {
        Transform playerTf = GetPlayerTransform();

        if (_primaryObjectiveTarget != null && _primaryObjectiveTarget.gameObject.activeInHierarchy)
        {
            if (playerTf != null && (_aggroPlayerTimer > 0f || Vector3.Distance(playerTf.position, _transform.position) < 700f))
                return playerTf;
            return _primaryObjectiveTarget;
        }

        return playerTf;
    }

    /// <summary>
    /// Gets player transform with caching to avoid FindWithTag every frame
    /// </summary>
    private Transform GetPlayerTransform()
    {
        if (_playerCacheTimer > 0f)
        {
            _playerCacheTimer -= Time.deltaTime;
            return _cachedPlayerTransform;
        }

        // Refresh cache via PlayerShipRegistry first
        Transform regPlayer = PlayerShipRegistry.PlayerTransform;
        if (regPlayer != null)
        {
            _cachedPlayerTransform = regPlayer;
        }
        else
        {
            GameObject player = GameObject.FindGameObjectWithTag("Player");
            _cachedPlayerTransform = player != null ? player.transform : null;
        }
        _playerCacheTimer = 0.5f; // Cache for 0.5 seconds
        return _cachedPlayerTransform;
    }

    public UnityEvent<EntityId> ShipDestroyed = new UnityEvent<EntityId>();

    public string ShipState => _state.ToString();
    public string TargetName => _target != null ? _target.name : "none";

    public string DistanceToTarget
    {
        get
        {
            if (_target == null || _transform == null) return string.Empty;
            return $"{Vector3.Distance(_target.position, _transform.position):F2}";
        }
    }

    public string HealthLevel => _damageHandler != null ? $"{_damageHandler.Health}/{_damageHandler.MaxHealth}" : "0/0";

    private bool InAttackRange
    {
        get
        {
            if (_aggroPlayerTimer > 0f) return true;
            if (_primaryObjectiveTarget != null && _primaryObjectiveTarget.gameObject.activeInHierarchy &&
                Vector3.Distance(_primaryObjectiveTarget.position, _transform.position) <= _attackRange)
            {
                return true;
            }
            Transform playerTf = GetPlayerTransform();
            return playerTf != null && Vector3.Distance(playerTf.position, _transform.position) <= _attackRange;
        }
    }

    private bool ShouldRetreat => !_hasRetreated && _damageHandler != null && _damageHandler.Health < (_damageHandler.MaxHealth * _retreatHealthThreshold);
    
    private bool ShouldExitRetreat => _damageHandler != null && (_damageHandler.Health >= (_damageHandler.MaxHealth * _retreatExitHealthThreshold) || Time.time - _retreatStartTime > _maxRetreatTime);
    
    private bool ReachedPatrolTarget => _target != null && Vector3.Distance(_target.position, _transform.position) < 80f;

    private bool ShouldReposition
    {
        get
        {
            Transform activeTarget = ResolveCombatTarget();
            float minDist = (activeTarget != null && activeTarget == _primaryObjectiveTarget)
                ? _objectiveStandoff
                : _minCombatDistance;
            if (activeTarget != null && Vector3.Distance(activeTarget.position, _transform.position) < minDist)
            {
                return true;
            }
            // Check solid obstacles only (ignore projectiles, shields, and active combat target beyond standoff)
            if (_solidObstacleMask == -1)
            {
                _solidObstacleMask = LayerMask.GetMask("Asteroid", "Default", "Enemy") | _playerMask;
            }
            Vector3 probeOrigin = _transform.position + (_transform.forward * 6f);
            int hitCount = Physics.SphereCastNonAlloc(
                probeOrigin,
                3.2f,
                _transform.forward,
                _repositionHits,
                42f,
                _solidObstacleMask,
                QueryTriggerInteraction.Ignore);
            for (int i = 0; i < hitCount; i++)
            {
                Collider hitCollider = _repositionHits[i].collider;
                if (hitCollider == null) continue;
                Transform hitRoot = EntityRootUtility.ResolveEntityRoot(hitCollider.transform);
                if (hitRoot != _transform && hitRoot != activeTarget)
                {
                    return true;
                }
            }
            return false;
        }
    }

    public float VectorDifference
    {
        get
        {
            Transform playerTf = GetPlayerTransform();
            return playerTf != null ? (playerTf.forward - _transform.forward).magnitude : 0f;
        }
    }

    public override void OnEnable()
    {
        _transform = transform;
        _breakSide = Random.value > 0.5f ? 1f : -1f;
        _aggroPlayerTimer = 0f;
        _aiShipMovementControls = _movementControls as AIShipMovementControls;
        _aiShipWeaponControls = _weaponControls as AIShipWeaponControls;
        base.OnEnable();
        if (_damageHandler != null)
        {
            _lastObservedHealth = _damageHandler.Health;
            _damageHandler.HealthChanged.AddListener(OnEnemyDamaged);
        }
        _hasRetreated = false;
        SetState(EnemyShipState.Patrol);
    }

    protected override void OnDisable()
    {
        if (_damageHandler != null)
        {
            _damageHandler.HealthChanged.RemoveListener(OnEnemyDamaged);
        }
        base.OnDisable();
        ShipDestroyed?.Invoke(gameObject.GetEntityId());
    }

    private void OnEnemyDamaged()
    {
        if (_damageHandler == null) return;
        if (_damageHandler.Health < _lastObservedHealth)
        {
            _aggroPlayerTimer = 8f;
        }
        _lastObservedHealth = _damageHandler.Health;
    }

    private void OnDestroy()
    {
        if (_waypointTarget != null)
        {
            Destroy(_waypointTarget.gameObject);
        }
    }

    public override void Update()
    {
        if (_aggroPlayerTimer > 0f) _aggroPlayerTimer -= Time.deltaTime;

        if (_state == EnemyShipState.Attack)
        {
            _attackPassTimer -= Time.deltaTime;
            Transform desired = ResolveCombatTarget();
            if (desired != null && desired != _target)
            {
                _target = desired;
                if (_aiShipMovementControls != null) _aiShipMovementControls.SetTarget(_target);
                SetWeaponsTarget(_target, _attackRange, _targetMask);
            }
        }

        EnemyShipState state = GetNextState();
        SetState(state);
        base.Update();
    }

    private EnemyShipState GetNextState()
    {
        return _state switch
        {
            EnemyShipState.Patrol => Patrol(),
            EnemyShipState.Attack => Attack(),
            EnemyShipState.Reposition => Reposition(),
            EnemyShipState.Retreat => Retreat(),
            _ => EnemyShipState.None
        };
    }

    private EnemyShipState Retreat()
    {
        // Exit retreat if health recovered above threshold or max retreat time exceeded
        if (ShouldExitRetreat)
        {
            if (_damageHandler != null && _damageHandler.Health >= (_damageHandler.MaxHealth * _retreatExitHealthThreshold))
            {
                _hasRetreated = false;
            }
            return EnemyShipState.Patrol; // Return to patrol to reassess; commit to fight if still low HP
        }
        return EnemyShipState.Retreat;
    }

    private EnemyShipState Patrol()
    {
        if (ShouldRetreat) return EnemyShipState.Retreat;
        if (InAttackRange) return EnemyShipState.Attack;
        if (_target != null && ReachedPatrolTarget)
        {
            _target.position = Random.insideUnitSphere * _patrolRange;
        }

        return EnemyShipState.Patrol;
    }

    private EnemyShipState Attack()
    {
        if (ShouldRetreat) return EnemyShipState.Retreat;
        if (_attackPassTimer <= 0f) return EnemyShipState.Reposition;
        return ShouldReposition ? EnemyShipState.Reposition : EnemyShipState.Attack;
    }

    private EnemyShipState Reposition()
    {
        if (ShouldRetreat) return EnemyShipState.Retreat;
        _repositionTimer -= Time.deltaTime;
        Transform activeTarget = ResolveCombatTarget();
        float distToTarget = activeTarget != null ? Vector3.Distance(activeTarget.position, _transform.position) : 999f;
        bool reachedWaypoint = _target == null || Vector3.Distance(_target.position, _transform.position) < 120f;
        bool hasSafeSeparation = distToTarget >= _minCombatDistance * 1.45f;

        if (_repositionTimer <= 0f || (reachedWaypoint && hasSafeSeparation && distToTarget >= _repositionExtendDistance * 0.72f))
        {
            return EnemyShipState.Attack;
        }
        return EnemyShipState.Reposition;
    }

    private void SetState(EnemyShipState state)
    {
        if (_state == state) return;
        _state = state;
        _aiShipMovementControls?.ResetControlState();
        switch (state)
        {
            case EnemyShipState.Patrol:
                _target = EnsureWaypoint("AI_PatrolTarget");
                _target.position = Random.insideUnitSphere * _patrolRange;
                if (_aiShipMovementControls != null)
                {
                    _aiShipMovementControls.SetDesiredThrust(0.75f);
                    _aiShipMovementControls.SetTarget(_target);
                }
                SetWeaponsTarget(null, 0, 0);
                break;
            case EnemyShipState.Attack:
                _attackPassTimer = _maxAttackPassTime;
                _target = ResolveCombatTarget();
                if (_aiShipMovementControls != null)
                {
                    _aiShipMovementControls.SetDesiredThrust(0.92f);
                    _aiShipMovementControls.SetTarget(_target);
                }
                SetWeaponsTarget(_target, _attackRange, _targetMask);
                break;
            case EnemyShipState.Reposition:
                _repositionTimer = 4.6f;
                // Alternate/flip break side so successive passes cross player's forward arc.
                if (Random.value < 0.65f) _breakSide *= -1f;
                _target = GetRepositionTarget();
                if (_aiShipMovementControls != null)
                {
                    _aiShipMovementControls.SetDesiredThrust(1f);
                    _aiShipMovementControls.SetTarget(_target);
                }
                SetWeaponsTarget(null, 0, 0);
                break;
            case EnemyShipState.Retreat:
                if (!_hasRetreated)
                {
                    _retreatStartTime = Time.time;
                    _hasRetreated = true;
                }
                _target = GetRetreatTarget();
                if (_aiShipMovementControls != null)
                {
                    _aiShipMovementControls.SetDesiredThrust(1f);
                    _aiShipMovementControls.SetTarget(_target);
                }
                SetWeaponsTarget(null, 0, 0);
                break;
        }
    }

    private Transform EnsureWaypoint(string waypointName)
    {
        if (_waypointTarget == null)
        {
            _waypointTarget = new GameObject(waypointName).transform;
        }
        else
        {
            _waypointTarget.name = waypointName;
        }
        return _waypointTarget;
    }

    private Transform GetRetreatTarget()
    {
        Transform playerTf = GetPlayerTransform();
        Vector3 awayDir = playerTf != null
            ? (_transform.position - playerTf.position).normalized
            : -_transform.forward;
        if (awayDir.sqrMagnitude < 0.01f) awayDir = -_transform.forward;
        Transform target = EnsureWaypoint("AI_RetreatTarget");
        target.position = _transform.position + (awayDir * 3000f);
        return target;
    }

    private Transform GetRepositionTarget()
    {
        Transform combatTarget = ResolveCombatTarget();
        Transform target = EnsureWaypoint("AI_RepositionTarget");

        if (combatTarget != null && combatTarget != _primaryObjectiveTarget)
        {
            // Sweep out ahead & off the player's flank so enemies don't camp behind player's 6 o'clock
            // and instead curve across the forward arc for real dogfight turns.
            Vector3 flankRight = Vector3.Cross(Vector3.up, combatTarget.forward).sqrMagnitude > 0.01f
                ? Vector3.Cross(Vector3.up, combatTarget.forward).normalized
                : combatTarget.right;
            Vector3 sweepDir = (combatTarget.forward * 0.55f + flankRight * (_breakSide * 0.82f) + Vector3.up * 0.14f).normalized;
            float extendDist = Mathf.Max(_repositionExtendDistance, 520f);
            target.position = combatTarget.position + (sweepDir * extendDist);
            return target;
        }

        Vector3 awayDir = combatTarget != null
            ? (_transform.position - combatTarget.position).normalized
            : _transform.forward;
        if (awayDir.sqrMagnitude < 0.01f) awayDir = _transform.forward;

        float objExtendDist = combatTarget != null && combatTarget == _primaryObjectiveTarget
            ? Mathf.Max(_repositionExtendDistance, _objectiveStandoff + 260f)
            : _repositionExtendDistance;
        Vector3 breakDir = (awayDir + (_transform.right * (_breakSide * 0.75f)) + (Vector3.up * 0.2f)).normalized;
        target.position = (combatTarget != null ? combatTarget.position : _transform.position) + (breakDir * objExtendDist);
        return target;
    }

    private void SetWeaponsTarget(Transform target, float attackRange, int targetMask)
    {
        if (_missileLaunchers != null)
        {
            foreach (MissileLauncher launcher in _missileLaunchers)
            {
                if (launcher != null) launcher.SetTarget(target);
            }
        }

        if (_aiShipWeaponControls != null)
        {
            _aiShipWeaponControls.SetTarget(target, attackRange, targetMask);
        }
    }
}