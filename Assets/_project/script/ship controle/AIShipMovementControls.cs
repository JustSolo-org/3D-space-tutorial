using System;
using Sirenix.OdinInspector;
using UnityEngine;

/// <summary>
/// AI flight instructor that steers smoothly toward target/intercept vectors in 3D space,
/// blends obstacle avoidance without lockup, and maintains bounded banking with horizon recovery.
/// </summary>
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

    [BoxGroup("AI Ship Controls")] [SerializeField]
    float _maxAngleErrorDegrees = 42f;

    [BoxGroup("AI Ship Controls")] [SerializeField]
    float _angularRateDamping = 0.28f;

    [BoxGroup("AI Ship Controls")] [SerializeField] [InlineEditor(InlineEditorObjectFieldModes.Foldout)]
    CollisionAvoidance _collisionAvoidance;

    public override float YawAmount => _yawAmount;
    public override float PitchAmount => _pitchAmount;
    public override float RollAmount => _rollAmount;
    public override float ThrustAmount => _thrustAmount;

    // IMovementControls - AI doesn't use boost, so these are simple passthroughs
    public override float Throttle => _desiredThrust;
    public override bool IsBoosting => false;
    public override float BoostEnergy => 1f;

    public bool IsAvoidingHard => _collisionAvoidance != null && _collisionAvoidance.IsEmergencyAvoidance;
    public Transform ShipTransform => _shipTransform;

    public Vector3 _localDirection;
    public float _distanceToTarget;
    public float _pitch, _yaw, _thrust;

    private Transform _shipTransform;
    private Rigidbody _shipRigidbody;
    private ShipControl _shipControl;
    private Rigidbody _cachedTargetRb;
    private Transform _cachedTargetTransform;
    private float _desiredThrust = 1f;
    [ShowInInspector] private float _yawAmount, _pitchAmount, _rollAmount, _thrustAmount, _horizontalAvoidance, _verticalAvoidance;

    public void SetDesiredThrust(float thrust01)
    {
        _desiredThrust = Mathf.Clamp01(thrust01);
    }

    public void ResetControlState()
    {
        _yawPidController?.Reset();
        _pitchPidController?.Reset();
    }

    public void SetTarget(Transform target)
    {
        if (_target != target)
        {
            _target = target;
            _cachedTargetTransform = target;
            _cachedTargetRb = target != null ? target.GetComponent<Rigidbody>() : null;
            ResetControlState();
        }
    }

    private void Awake()
    {
        _shipRigidbody = GetComponentInParent<Rigidbody>();
        _shipControl = GetComponentInParent<ShipControl>();
        _shipTransform = _shipControl != null
            ? _shipControl.transform
            : (_shipRigidbody != null ? _shipRigidbody.transform : transform);
        ResolveCollisionAvoidance();
    }

    private void OnEnable()
    {
        ResetControlState();
        _yawAmount = 0f;
        _pitchAmount = 0f;
        _rollAmount = 0f;
    }

    private void Start()
    {
        if (_target == null)
        {
            SetTarget(PlayerShipRegistry.PlayerTransform);
        }
        ResolveCollisionAvoidance();
    }

    private void ResolveCollisionAvoidance()
    {
        if (_collisionAvoidance != null) return;
        _collisionAvoidance = GetComponentInChildren<CollisionAvoidance>(true);
        if (_collisionAvoidance == null && _shipTransform != null)
        {
            _collisionAvoidance = _shipTransform.GetComponentInChildren<CollisionAvoidance>(true);
        }
    }

    private void Update()
    {
        if (_shipTransform == null) _shipTransform = EntityRootUtility.ResolveShipTransform(this, _shipRigidbody);
        if (_target == null)
        {
            _yawAmount = 0f;
            _pitchAmount = 0f;
            _rollAmount = 0f;
            _thrustAmount = 0f;
            return;
        }

        Vector3 aimPoint = ResolveLeadPursuitPoint();
        Vector3 toAim = aimPoint - _shipTransform.position;
        _distanceToTarget = Vector3.Distance(_target.position, _shipTransform.position);
        Vector3 desiredWorldDir = toAim.sqrMagnitude > 0.01f ? toAim.normalized : _shipTransform.forward;

        desiredWorldDir = ApplyCollisionAvoidanceBlend(desiredWorldDir);
        _localDirection = _shipTransform.InverseTransformDirection(desiredWorldDir).normalized;

        // Break dead-astern 180 deg symmetry cleanly so the fighter pulls a smooth loop over the top
        if (_localDirection.z < -0.55f && Mathf.Abs(_localDirection.x) < 0.14f && Mathf.Abs(_localDirection.y) < 0.14f)
        {
            _localDirection = new Vector3(_localDirection.x, 0.35f, _localDirection.z).normalized;
        }

        float forwardZ = Mathf.Max(0.15f, _localDirection.z);
        _yaw = Mathf.Atan2(_localDirection.x, forwardZ) * Mathf.Rad2Deg;
        _pitch = -Mathf.Atan2(_localDirection.y, forwardZ) * Mathf.Rad2Deg;

        float angleScale = Mathf.Max(10f, _maxAngleErrorDegrees);
        float normYaw = Mathf.Clamp(_yaw / angleScale, -1f, 1f);
        float normPitch = Mathf.Clamp(_pitch / angleScale, -1f, 1f);

        Vector3 localAngVel = _shipRigidbody != null
            ? _shipTransform.InverseTransformDirection(_shipRigidbody.angularVelocity)
            : Vector3.zero;

        _yawAmount = _enableYaw && _yawPidController != null
            ? Mathf.Clamp(_yawPidController.UpdateError(Time.deltaTime, normYaw) - (localAngVel.y * _angularRateDamping), -1f, 1f)
            : 0f;

        _pitchAmount = _enablePitch && _pitchPidController != null
            ? Mathf.Clamp(_pitchPidController.UpdateError(Time.deltaTime, normPitch) - (localAngVel.x * _angularRateDamping), -1f, 1f)
            : 0f;

        _rollAmount = ComputeCoordinatedRoll(normYaw, localAngVel.z);
        _thrustAmount = ComputeThrustAmount();
    }

    private Vector3 ResolveLeadPursuitPoint()
    {
        if (_target != _cachedTargetTransform)
        {
            _cachedTargetTransform = _target;
            _cachedTargetRb = _target != null ? _target.GetComponent<Rigidbody>() : null;
        }

        if (_cachedTargetRb == null || _shipControl == null) return _target.position;

        float dist = Vector3.Distance(_target.position, _shipTransform.position);
        if (dist < 45f || dist > 1100f) return _target.position;

        Vector3 shooterVel = _shipRigidbody != null ? _shipRigidbody.linearVelocity : Vector3.zero;
        if (TargetIndicator.TryCalculateInterceptPosition(
                _shipTransform.position,
                shooterVel,
                _target.position,
                _cachedTargetRb.linearVelocity,
                _shipControl.PrimaryProjectileSpeed,
                out Vector3 intercept))
        {
            return Vector3.Lerp(_target.position, intercept, 0.7f);
        }

        return _target.position;
    }

    private Vector3 ApplyCollisionAvoidanceBlend(Vector3 desiredWorldDir)
    {
        if (_collisionAvoidance == null)
        {
            _horizontalAvoidance = 0f;
            _verticalAvoidance = 0f;
            return desiredWorldDir;
        }

        _collisionAvoidance.SetIgnoredTarget(_target);
        _horizontalAvoidance = _collisionAvoidance.HorizontalAvoidanceStrength;
        _verticalAvoidance = _collisionAvoidance.VerticalAvoidanceStrength;

        float avoidMag = Mathf.Max(Mathf.Abs(_horizontalAvoidance), Mathf.Abs(_verticalAvoidance));
        if (avoidMag <= 0.01f) return desiredWorldDir;

        Vector3 avoidDir = (_shipTransform.forward
                            + (_shipTransform.right * (_horizontalAvoidance * 1.35f))
                            + (-_shipTransform.up * (_verticalAvoidance * 1.35f))).normalized;

        float blendWeight = _collisionAvoidance.IsEmergencyAvoidance
            ? Mathf.Lerp(0.7f, 0.95f, avoidMag)
            : Mathf.Clamp(avoidMag * 0.65f, 0f, 0.6f);

        return Vector3.Slerp(desiredWorldDir, avoidDir, blendWeight).normalized;
    }

    private float ComputeCoordinatedRoll(float normYaw, float localRollAngVel)
    {
        // Current bank relative to world up: rollDotRight < 0 when right wing tilts down
        float rollDotRight = Vector3.Dot(Vector3.up, _shipTransform.right);
        float rollDotUp = Vector3.Dot(Vector3.up, _shipTransform.up);

        // If inverted, roll back toward upright horizon cleanly without endlessly spinning
        if (rollDotUp < 0.1f)
        {
            float uprightSign = rollDotRight >= 0f ? -1f : 1f;
            return Mathf.Clamp(uprightSign * 0.75f - (localRollAngVel * 0.35f), -1f, 1f);
        }

        // Gentle bank into turns (when avoiding or lining up), leveling back to 0 when on target
        float desiredRightTilt = IsAvoidingHard ? 0f : -Mathf.Clamp(normYaw * 0.5f, -0.5f, 0.5f);
        float tiltError = desiredRightTilt - rollDotRight;
        return Mathf.Clamp((tiltError * 1.4f) - (localRollAngVel * 0.35f), -1f, 1f);
    }

    private float ComputeThrustAmount()
    {
        // Keep speed up during close passes so fighters overshoot into dogfight turns instead of tail-camping.
        float targetThrust = _distanceToTarget > 320f
            ? _desiredThrust
            : Mathf.Min(_desiredThrust, 0.82f);
        _thrust = Mathf.Lerp(_thrust, targetThrust, Time.deltaTime * 2.5f);
        return _thrust;
    }
}
