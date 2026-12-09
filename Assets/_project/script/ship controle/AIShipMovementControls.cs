using System;
using Sirenix.OdinInspector;
using UnityEngine;

public class AIShipMovementControls : MovementControlsBase
{
    [BoxGroup("AI Ship Controls")] [SerializeField] 
    Transform _target;

    [BoxGroup("AI Ship Controls")] [SerializeField]
    bool _enableYaw = true;

    [BoxGroup("AI Ship Controls")] [SerializeField]
    PIDController _yawPidController;

    [BoxGroup("AI Ship Controls")] [SerializeField]
    bool _enablePitch = true;

    [BoxGroup("AI Ship Controls")] [SerializeField]
    PIDController _pitchPidController;

    [BoxGroup("AI Ship Controls")] [SerializeField] [InlineEditor(InlineEditorObjectFieldModes.Foldout)]
    CollisionAvoidance _collisionAvoidance;

    public override float YawAmount => _yawAmount;
    public override float PitchAmount => _pitchAmount;
    public override float RollAmount => _rollAmount;
    public override float ThrustAmount => _thrustAmount;

    float DistanceToTarget => _target ? Vector3.Distance(_target.position, _transform.position) : 0f;

    public Vector3 _localDirection;
    public float _distanceToTarget;
    public float _pitch, _yaw, _thrust;
    Transform _transform;
    float _desiredThrust = 1f;
    [ShowInInspector] float _yawAmount, _pitchAmount, _rollAmount, _thrustAmount, _horizontalAvoidance, _verticalAvoidance;

    public void SetDesiredThrust(float thrust01)
    {
        _desiredThrust = Mathf.Clamp01(thrust01);
    }

    void Awake()
    {
        _transform = transform;
        if (_collisionAvoidance == null)
        {
            _collisionAvoidance = GetComponentInChildren<CollisionAvoidance>();
            if (_collisionAvoidance == null)
            {
                _collisionAvoidance = transform.root.GetComponentInChildren<CollisionAvoidance>();
            }
        }
    }

    void Start()
    {
        if (_target == null)
        {
            var player = GameObject.FindWithTag("Player");
            if (player != null)
            {
                _target = player.transform;
            }
        }
        if (_collisionAvoidance == null)
        {
            _collisionAvoidance = GetComponentInChildren<CollisionAvoidance>();
            if (_collisionAvoidance == null)
            {
                _collisionAvoidance = transform.root.GetComponentInChildren<CollisionAvoidance>();
            }
        }
    }

    void Update()
    {
        if (!_target) return;

        _distanceToTarget = DistanceToTarget;
        _localDirection = Quaternion.Inverse(_transform.rotation) * (_target.position - _transform.position);
        CheckCollisionAvoidance();
        _yawAmount = GetYawAmount();
        _pitchAmount = GetPitchAmount();
        _rollAmount = GetRollAmount();
        _thrustAmount = GetThrustAmount();
    }

    float GetYawAmount()
    {
        if (!_target || !_enableYaw) return 0f;
        if (!Mathf.Approximately(0f, _horizontalAvoidance)) return _horizontalAvoidance;
        _yaw = Mathf.Atan2(_localDirection.x, _localDirection.z) * Mathf.Rad2Deg;
        if (Mathf.Approximately(0, _yaw)) return 0f;
        return _yawPidController.Update(Time.deltaTime, _yaw, 0f) * -1f;
    }

    float GetPitchAmount()
    {
        if (!_target || !_enablePitch) return 0f;
        if (!Mathf.Approximately(0f, _verticalAvoidance)) return _verticalAvoidance;
        _pitch = Vector3.Angle(Vector3.down, _localDirection) - 90f;
        return _pitchPidController.Update(Time.deltaTime, _pitch, 0f);
    }

    float GetRollAmount()
    {
        if (!_target) return 0f;
        if (!Mathf.Approximately(0f, _verticalAvoidance) || !Mathf.Approximately(0f, _horizontalAvoidance)) return 0f;
        return Math.Abs(_yaw) > 0.25f ? _yawAmount * -1f : 0f;
    }

    float GetThrustAmount()
    {
        float targetThrust = _distanceToTarget > 450f
            ? _desiredThrust
            : (_distanceToTarget > 220f ? Mathf.Min(_desiredThrust, 0.65f) : 0.35f);
        _thrust = Mathf.Lerp(_thrust, targetThrust, Time.deltaTime * 2.5f);
        return _thrust;
    }

    void CheckCollisionAvoidance()
    {
        if (_collisionAvoidance == null) return;
        CheckForHorizontalCollision();
        CheckForVerticalCollision();
    }

    void CheckForVerticalCollision()
    {
        if (Mathf.Approximately(0f, _collisionAvoidance.VerticalAvoidance))
        {
            _verticalAvoidance = 0f;
        }
        else
        {
            _verticalAvoidance = _collisionAvoidance.VerticalAvoidance;
        }
    }

    void CheckForHorizontalCollision()
    {
        if (Mathf.Approximately(0f, _collisionAvoidance.HorizontalAvoidance))
        {
            _horizontalAvoidance = 0f;
        }
        else
        {
            _horizontalAvoidance = _collisionAvoidance.HorizontalAvoidance;
        }
    }

    public void SetTarget(Transform target)
    {
        _target = target;
    }
}
