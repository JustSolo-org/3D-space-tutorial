using System;
using UnityEngine;
using UnityEngine.Events;
using Random = UnityEngine.Random;

public class EnemyShipController : ShipController
{
    [SerializeField] private float _patrolRange = 2000f, _attackRange = 1000f;
    [SerializeField] private float _minCombatDistance = 230f;
    [SerializeField] private float _repositionExtendDistance = 460f;
    [SerializeField] private LayerMask _targetMask, _playerMask;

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
    private Transform _waypointTarget;
    private float _breakSide = 1f;
    private float _repositionTimer;

    private GameObject PlayerShip => GameObject.FindGameObjectWithTag("Player");
    private Transform _target;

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
            GameObject player = PlayerShip;
            return player != null && Vector3.Distance(player.transform.position, _transform.position) <= _attackRange;
        }
    }

    private bool ShouldRetreat => _damageHandler != null && _damageHandler.Health < (_damageHandler.MaxHealth * 0.25f);
    private bool ReachedPatrolTarget => _target != null && Vector3.Distance(_target.position, _transform.position) < 80f;

    private bool ShouldReposition
    {
        get
        {
            GameObject player = PlayerShip;
            if (player != null && Vector3.Distance(player.transform.position, _transform.position) < _minCombatDistance)
            {
                return true;
            }
            return Physics.SphereCast(_transform.position, 4f, _transform.forward, out _, 130f, _playerMask);
        }
    }

    public float VectorDifference
    {
        get
        {
            GameObject player = PlayerShip;
            return player != null ? (player.transform.forward - _transform.forward).magnitude : 0f;
        }
    }

    public override void OnEnable()
    {
        _transform = transform;
        _breakSide = Random.value > 0.5f ? 1f : -1f;
        _aiShipMovementControls = _movementControls as AIShipMovementControls;
        _aiShipWeaponControls = _weaponControls as AIShipWeaponControls;
        base.OnEnable();
        SetState(EnemyShipState.Patrol);
    }

    protected override void OnDisable()
    {
        base.OnDisable();
        ShipDestroyed?.Invoke(gameObject.GetEntityId());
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
        return ShouldReposition ? EnemyShipState.Reposition : EnemyShipState.Attack;
    }

    private EnemyShipState Reposition()
    {
        if (ShouldRetreat) return EnemyShipState.Retreat;
        _repositionTimer -= Time.deltaTime;
        GameObject player = PlayerShip;
        float distToPlayer = player != null ? Vector3.Distance(player.transform.position, _transform.position) : 999f;
        bool reachedWaypoint = _target == null || Vector3.Distance(_target.position, _transform.position) < 110f;

        if (_repositionTimer <= 0f || (reachedWaypoint && distToPlayer >= _repositionExtendDistance * 0.85f))
        {
            return EnemyShipState.Attack;
        }
        return EnemyShipState.Reposition;
    }

    private EnemyShipState Retreat()
    {
        return EnemyShipState.Retreat;
    }

    private void SetState(EnemyShipState state)
    {
        if (_state == state) return;
        _state = state;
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
                GameObject player = PlayerShip;
                _target = player != null ? player.transform : null;
                if (_aiShipMovementControls != null)
                {
                    _aiShipMovementControls.SetDesiredThrust(0.9f);
                    _aiShipMovementControls.SetTarget(_target);
                }
                SetWeaponsTarget(_target, _attackRange, _targetMask);
                break;
            case EnemyShipState.Reposition:
                _repositionTimer = 4.5f;
                _target = GetRepositionTarget();
                if (_aiShipMovementControls != null)
                {
                    _aiShipMovementControls.SetDesiredThrust(1f);
                    _aiShipMovementControls.SetTarget(_target);
                }
                SetWeaponsTarget(null, 0, 0);
                break;
            case EnemyShipState.Retreat:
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
        GameObject player = PlayerShip;
        Vector3 awayDir = player != null
            ? (_transform.position - player.transform.position).normalized
            : -_transform.forward;
        if (awayDir.sqrMagnitude < 0.01f) awayDir = -_transform.forward;
        Transform target = EnsureWaypoint("AI_RetreatTarget");
        target.position = _transform.position + (awayDir * 3000f);
        return target;
    }

    private Transform GetRepositionTarget()
    {
        GameObject player = PlayerShip;
        Vector3 awayDir = player != null
            ? (_transform.position - player.transform.position).normalized
            : _transform.forward;
        if (awayDir.sqrMagnitude < 0.01f) awayDir = _transform.forward;

        // Smooth break-turn: extend away from the player with a consistent lateral offset so the fighter
        // opens up ~460m of firing distance instead of snapping in random 90-degree directions.
        Vector3 breakDir = (awayDir + (_transform.right * (_breakSide * 0.65f)) + (Vector3.up * 0.2f)).normalized;
        Transform target = EnsureWaypoint("AI_RepositionTarget");
        target.position = _transform.position + (breakDir * _repositionExtendDistance);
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
            _aiShipWeaponControls.SetTarget(_target, attackRange, targetMask);
        }
    }
}