using System;
using UnityEngine;
using UnityEngine.Events;
using Random = UnityEngine.Random;

public class EnemyShipController : ShipController
{
    [SerializeField] private float _patrolRange = 2000f, _attackRange = 1000f;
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

    private bool ShouldRetreat => _damageHandler != null && _damageHandler.Health < (_damageHandler.MaxHealth * 0.33f);
    private bool ReachedPatrolTarget => _target != null && Vector3.Distance(_target.position, _transform.position) < 0.15f;

    private bool ShouldReposition => Physics.SphereCast(_transform.position, 3f, _transform.forward, out _, 100f, _playerMask);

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
        return _target == null || Vector3.Distance(_target.position, _transform.position) < 100f
            ? EnemyShipState.Attack
            : EnemyShipState.Reposition;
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
                if (_target == null)
                {
                    _target = new GameObject("Patrol Target").transform;
                    _target.position = Random.insideUnitSphere * _patrolRange;
                    if (_aiShipMovementControls != null) _aiShipMovementControls.SetTarget(_target);
                }
                break;
            case EnemyShipState.Attack:
                if (_target != null && PlayerShip != null && _target != PlayerShip.transform)
                {
                    Destroy(_target.gameObject);
                }

                GameObject player = PlayerShip;
                _target = player != null ? player.transform : null;
                if (_aiShipMovementControls != null) _aiShipMovementControls.SetTarget(_target);
                SetWeaponsTarget(_target, _attackRange, _targetMask);
                break;
            case EnemyShipState.Reposition:
                _target = GetRepositionTarget();
                if (_aiShipMovementControls != null) _aiShipMovementControls.SetTarget(_target);
                SetWeaponsTarget(null, 0, 0);
                break;
            case EnemyShipState.Retreat:
                _target = GetRetreatTarget();
                if (_aiShipMovementControls != null) _aiShipMovementControls.SetTarget(_target);
                SetWeaponsTarget(null, 0, 0);
                break;
        }
    }

    private Transform GetRetreatTarget()
    {
        GameObject player = PlayerShip;
        Vector3 direction = player != null ? (player.transform.position - _transform.position) : -_transform.forward;
        Transform target = new GameObject("Retreat target").transform;
        target.position = direction * -5000f;
        return target;
    }

    private Transform GetRepositionTarget()
    {
        Transform target = new GameObject("Reposition Target").transform;
        int rand = Random.Range(1, 5);
        Vector3 right = _transform.right;
        Vector3 up = _transform.up;
        Vector3 direction = rand switch
        {
            1 => right,
            2 => right * -1f,
            3 => up,
            4 => up * -1f,
            _ => _transform.forward * -1f
        };
        target.position = _transform.position + direction * 250f;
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