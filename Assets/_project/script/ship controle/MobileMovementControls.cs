using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// War Thunder-inspired Pointer Aim + PID Instructor for HumanMobile (Touch & Gyro with touch override).
/// </summary>
public class MobileMovementControls : MovementControlsBase
{
    [Header("Instructor PID")]
    [SerializeField] private PIDController _pitchPid = new PIDController();
    [SerializeField] private PIDController _yawPid = new PIDController();
    [SerializeField] private float _maxAngleErrorDegrees = 32f;
    [SerializeField] [Range(0f, 1.5f)] private float _autoBankStrength = 1.0f;

    [Header("Virtual Pointer Aim")]
    [SerializeField] [Range(0.2f, 0.85f)] private float _maxAimOffset = 0.72f;
    [SerializeField] private float _aimReturnSpeed = 3.5f;
    [SerializeField] private float _aimSmoothing = 12f;
    [SerializeField] private float _rollSmoothing = 7f;

    [Header("WEP Boost")]
    [SerializeField] private float _wepMultiplier = 1.45f;
    [SerializeField] private float _wepDrainRate = 0.25f;
    [SerializeField] private float _wepRegenRate = 0.18f;

    private Transform _shipTransform;
    private Camera _mainCamera;
    private Vector2 _touchStickInput;
    private Vector2 _aimOffset;
    private Vector2 _smoothedAimOffset;
    private float _manualRollInput;
    private float _smoothedRoll;
    private float _throttle = 0.45f;
    private bool _wepRequested;
    private float _wepEnergy = 1f;
    private bool _wepOverheated;

    private float _pitchOutput;
    private float _yawOutput;
    private float _rollOutput;

    private Quaternion _gyroReference = Quaternion.identity;
    private bool _gyroCalibrated;
    private bool _gyroInitialized;
    private bool _wasCockpitActive;

    public Vector2 AimNormalized => _smoothedAimOffset;
    public Vector2 AimScreenPosition
    {
        get
        {
            float halfW = Screen.width * 0.5f;
            float halfH = Screen.height * 0.5f;
            return new Vector2(halfW + (_smoothedAimOffset.x * halfW), halfH + (_smoothedAimOffset.y * halfH));
        }
    }

    public override float Throttle => _throttle;
    public float WepEnergy => _wepEnergy;
    public bool IsWepActive => _wepRequested && !_wepOverheated && _wepEnergy > 0.01f;
    public bool IsGyroActive => MobileControlSettings.Mode == MobileControlSettings.SteeringMode.Gyro;

    // IMovementControls interface (Boost/Afterburner aliases for WEP)
    public override float BoostEnergy => _wepEnergy;
    public override bool IsBoosting => IsWepActive;

    public override float YawAmount => _yawOutput;
    public override float PitchAmount => _pitchOutput;
    public override float RollAmount => _rollOutput;
    public override float ThrustAmount => IsWepActive ? Mathf.Max(_throttle, 1f) * _wepMultiplier : _throttle;

    public void SetShipTransform(Transform shipTransform)
    {
        _shipTransform = shipTransform;
    }

    public void SetTouchStick(Vector2 stickInput)
    {
        _touchStickInput = Vector2.ClampMagnitude(stickInput, 1f);
    }

    public void SetManualRoll(float rollInput)
    {
        _manualRollInput = Mathf.Clamp(rollInput, -1f, 1f);
    }

    public void SetThrottle(float normalizedThrottle)
    {
        _throttle = Mathf.Clamp01(normalizedThrottle);
    }

    public void SetWepRequested(bool active)
    {
        _wepRequested = active;
    }

    public void RecenterGyro()
    {
        if (AttitudeSensor.current != null)
        {
            _gyroReference = AttitudeSensor.current.attitude.ReadValue();
            _gyroCalibrated = true;
        }
        else
        {
            _gyroCalibrated = false;
        }
        _aimOffset = Vector2.zero;
    }

    private void OnEnable()
    {
        MobileControlSettings.SettingsChanged += OnMobileSettingsChanged;
        EnableGyroDevices(IsGyroActive);
        _pitchPid.Reset();
        _yawPid.Reset();
    }

    private void OnDisable()
    {
        MobileControlSettings.SettingsChanged -= OnMobileSettingsChanged;
        EnableGyroDevices(false);
    }

    private void OnMobileSettingsChanged()
    {
        EnableGyroDevices(IsGyroActive);
        if (!IsGyroActive) _gyroCalibrated = false;
    }

    private void Update()
    {
        ResolveShip();
        if (_mainCamera == null) _mainCamera = Camera.main;

        UpdateWep();
        UpdateAimCursor();
        UpdateInstructor();
    }

    private void ResolveShip()
    {
        if (_shipTransform != null && _shipTransform.gameObject.activeInHierarchy) return;
        _shipTransform = PlayerShipRegistry.PlayerTransform;
    }

    private void UpdateWep()
    {
        if (_wepRequested && !_wepOverheated)
        {
            _wepEnergy = Mathf.Max(0f, _wepEnergy - (_wepDrainRate * Time.deltaTime));
            if (_wepEnergy <= 0f)
            {
                _wepOverheated = true;
            }
        }
        else
        {
            _wepEnergy = Mathf.Min(1f, _wepEnergy + (_wepRegenRate * Time.deltaTime));
            if (_wepOverheated && _wepEnergy >= 0.35f)
            {
                _wepOverheated = false;
            }
        }
    }

    private void UpdateAimCursor()
    {
        float zoomScale = CameraManager.Instance != null && CameraManager.Instance.IsZoomed ? 0.55f : 1f;
        float pitchSign = MobileControlSettings.InvertPitch ? -1f : 1f;
        bool touchActive = _touchStickInput.sqrMagnitude > 0.0025f;

        if (touchActive)
        {
            float mag = _touchStickInput.magnitude;
            float curvedMag = Mathf.Pow(mag, 1.45f);
            Vector2 curvedInput = mag > 0.0001f ? (_touchStickInput / mag) * curvedMag : Vector2.zero;

            float sens = MobileControlSettings.TouchSensitivity * zoomScale;
            Vector2 targetOffset = new Vector2(
                curvedInput.x * _maxAimOffset * sens,
                curvedInput.y * pitchSign * _maxAimOffset * sens);
            _aimOffset = Vector2.ClampMagnitude(targetOffset, _maxAimOffset);
        }
        else if (IsGyroActive && TryReadGyroOffset(zoomScale, pitchSign, out Vector2 gyroOffset))
        {
            _aimOffset = Vector2.ClampMagnitude(gyroOffset, _maxAimOffset);
        }
        else
        {
            _aimOffset = Vector2.Lerp(_aimOffset, Vector2.zero, _aimReturnSpeed * Time.deltaTime);
        }

        _smoothedAimOffset = Vector2.Lerp(_smoothedAimOffset, _aimOffset, _aimSmoothing * Time.deltaTime);
    }

    private bool TryReadGyroOffset(float zoomScale, float pitchSign, out Vector2 offset)
    {
        offset = Vector2.zero;
        EnableGyroDevices(true);

        float deadzone = MobileControlSettings.GyroDeadzone;
        float sens = MobileControlSettings.GyroSensitivity * zoomScale;

        if (AttitudeSensor.current != null && AttitudeSensor.current.enabled)
        {
            Quaternion current = AttitudeSensor.current.attitude.ReadValue();
            if (!_gyroCalibrated)
            {
                _gyroReference = current;
                _gyroCalibrated = true;
            }

            Quaternion delta = Quaternion.Inverse(_gyroReference) * current;
            Vector3 euler = delta.eulerAngles;
            float deltaPitch = NormalizeSignedAngle(euler.x) / 35f;
            float deltaYaw = NormalizeSignedAngle(euler.y) / 35f;

            float x = ApplyDeadzone(deltaYaw, deadzone) * sens * _maxAimOffset;
            float y = ApplyDeadzone(-deltaPitch * pitchSign, deadzone) * sens * _maxAimOffset;
            offset = new Vector2(x, y);
            return true;
        }

        if (UnityEngine.InputSystem.Gyroscope.current != null && UnityEngine.InputSystem.Gyroscope.current.enabled)
        {
            Vector3 angularVel = UnityEngine.InputSystem.Gyroscope.current.angularVelocity.ReadValue();
            float yawRate = ApplyDeadzone(-angularVel.y, deadzone);
            float pitchRate = ApplyDeadzone(angularVel.x * pitchSign, deadzone);
            offset = _aimOffset + new Vector2(yawRate, pitchRate) * (sens * Time.deltaTime);
            return true;
        }

        return false;
    }

    private void UpdateInstructor()
    {
        if (_shipTransform == null)
        {
            _pitchOutput = 0f;
            _yawOutput = 0f;
            _rollOutput = 0f;
            return;
        }

        bool isCockpit = CameraManager.Instance != null && CameraManager.Instance.IsCockpitCameraActive;
        if (isCockpit != _wasCockpitActive)
        {
            _wasCockpitActive = isCockpit;
            _pitchPid.Reset();
            _yawPid.Reset();
        }

        // CockpitCamera is rigid-mounted and pitched ~11 deg down toward the dashboard, so projecting
        // ScreenCenter through the cockpit camera would constantly command a nose-down pitch loop.
        // In Cockpit Mode (FPV), derive desiredForward directly from the ship's forward bore instead.
        Vector3 desiredForward;
        if (!isCockpit && _mainCamera != null)
        {
            Ray aimRay = _mainCamera.ScreenPointToRay(AimScreenPosition);
            desiredForward = aimRay.direction;
        }
        else
        {
            float halfFovRad = (_mainCamera != null ? _mainCamera.fieldOfView : 60f) * 0.5f * Mathf.Deg2Rad;
            float tanHalfV = Mathf.Tan(halfFovRad);
            float aspect = _mainCamera != null
                ? _mainCamera.aspect
                : (Screen.height > 0 ? (float)Screen.width / Screen.height : 16f / 9f);

            desiredForward = (_shipTransform.forward +
                              (_shipTransform.right * (_smoothedAimOffset.x * tanHalfV * aspect)) +
                              (_shipTransform.up * (_smoothedAimOffset.y * tanHalfV))).normalized;
        }

        Vector3 localDir = _shipTransform.InverseTransformDirection(desiredForward);
        float forwardZ = Mathf.Max(0.05f, localDir.z);

        float yawErrorDeg = Mathf.Atan2(localDir.x, forwardZ) * Mathf.Rad2Deg;
        float pitchErrorDeg = -Mathf.Atan2(localDir.y, forwardZ) * Mathf.Rad2Deg;

        float normYawError = Mathf.Clamp(yawErrorDeg / Mathf.Max(5f, _maxAngleErrorDegrees), -1f, 1f);
        float normPitchError = Mathf.Clamp(pitchErrorDeg / Mathf.Max(5f, _maxAngleErrorDegrees), -1f, 1f);

        _yawOutput = _yawPid.UpdateError(Time.deltaTime, normYawError);
        _pitchOutput = _pitchPid.UpdateError(Time.deltaTime, normPitchError);

        // Auto-bank wings into turns unless manual roll override is pressed.
        float targetRoll = Mathf.Abs(_manualRollInput) > 0.05f
            ? _manualRollInput
            : Mathf.Clamp(-_yawOutput * _autoBankStrength, -1f, 1f);

        _smoothedRoll = Mathf.Lerp(_smoothedRoll, targetRoll, _rollSmoothing * Time.deltaTime);
        _rollOutput = _smoothedRoll;
    }

    private void EnableGyroDevices(bool enable)
    {
        if (enable && !_gyroInitialized)
        {
            if (AttitudeSensor.current != null && !AttitudeSensor.current.enabled)
            {
                InputSystem.EnableDevice(AttitudeSensor.current);
            }
            if (UnityEngine.InputSystem.Gyroscope.current != null && !UnityEngine.InputSystem.Gyroscope.current.enabled)
            {
                InputSystem.EnableDevice(UnityEngine.InputSystem.Gyroscope.current);
            }
            _gyroInitialized = true;
        }
        else if (!enable && _gyroInitialized)
        {
            if (AttitudeSensor.current != null && AttitudeSensor.current.enabled)
            {
                InputSystem.DisableDevice(AttitudeSensor.current);
            }
            if (UnityEngine.InputSystem.Gyroscope.current != null && UnityEngine.InputSystem.Gyroscope.current.enabled)
            {
                InputSystem.DisableDevice(UnityEngine.InputSystem.Gyroscope.current);
            }
            _gyroInitialized = false;
        }
    }

    private static float ApplyDeadzone(float value, float deadzone)
    {
        return Mathf.Abs(value) > deadzone ? value : 0f;
    }

    private static float NormalizeSignedAngle(float angle)
    {
        return angle > 180f ? angle - 360f : angle;
    }
}
