using System;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// War Thunder-inspired Pointer Aim + PID Instructor for Desktop (Mouse/Keyboard + Gamepad fallback).
/// Steers the ship smoothly toward the mouse reticle with coordinated auto-bank and manual roll override.
/// </summary>
[Serializable]
public class DesktopMovementControls : MovementControlsBase
{
    [Header("Input Settings")]
    [SerializeField] private float _deadZoneRadius = 0.025f;
    [SerializeField] private InputActionAsset _inputActions;

    [Header("Instructor PID")]
    [SerializeField] private PIDController _pitchPid = new PIDController();
    [SerializeField] private PIDController _yawPid = new PIDController();
    [SerializeField] private float _maxAngleErrorDegrees = 24f;
    [SerializeField] [Range(0f, 1.5f)] private float _autoBankStrength = 0.95f;
    [SerializeField] private float _rollSmoothing = 9f;

    [Header("Boost/Afterburner")]
    [SerializeField, Range(1f, 3f)] private float _boostMultiplier = 1.5f;
    [SerializeField, Range(0f, 1f)] private float _boostDrainRate = 0.3f;    // energy per second
    [SerializeField, Range(0f, 1f)] private float _boostRegenRate = 0.15f;   // energy per second

    private InputActionAsset _runtimeActions;
    private InputAction _thrustAction;
    private InputAction _rollAction;
    private InputAction _pitchYawAction;
    private InputAction _stickSteerAction;
    private InputAction _boostAction;

    private Transform _shipTransform;
    private Camera _mainCamera;
    private float _pitchOutput;
    private float _yawOutput;
    private float _rollOutput;
    private float _smoothedRoll;
    private float _throttle = 0.5f;
    private float _boostEnergy = 1f;
    private bool _boostRequested;
    private bool _boostOverheated;
    private bool _wasCockpitActive;

    public InputActionAsset InputActionsAsset => _inputActions;

    private Vector2 ScreenCenter => new Vector2(Screen.width * 0.5f, Screen.height * 0.5f);

    private void Awake()
    {
        SetupActions();
    }

    private void SetupActions()
    {
        if (_thrustAction != null) return;

        _runtimeActions = InputActionHelper.CloneAsset(_inputActions);
        if (_runtimeActions != null)
        {
            DesktopKeybindStore.ApplyOverrides(_runtimeActions);
            _thrustAction = _runtimeActions.FindAction("Ship/Thrust");
            _rollAction = _runtimeActions.FindAction("Ship/Roll");
            _pitchYawAction = _runtimeActions.FindAction("Ship/PitchYaw");
            _stickSteerAction = _runtimeActions.FindAction("Ship/StickSteer");
            _boostAction = _runtimeActions.FindAction("Ship/Boost");
        }

        if (_thrustAction == null)
        {
            _thrustAction = new InputAction("Thrust", InputActionType.Value);
            _thrustAction.AddCompositeBinding("1DAxis").With("Positive", "<Keyboard>/w").With("Negative", "<Keyboard>/s");
            _thrustAction.AddCompositeBinding("1DAxis").With("Positive", "<Keyboard>/upArrow").With("Negative", "<Keyboard>/downArrow");
            _thrustAction.AddBinding("<Gamepad>/leftStick/y");
        }

        if (_rollAction == null)
        {
            _rollAction = new InputAction("Roll", InputActionType.Value);
            _rollAction.AddCompositeBinding("1DAxis").With("Positive", "<Keyboard>/q").With("Negative", "<Keyboard>/e");
            _rollAction.AddCompositeBinding("1DAxis").With("Positive", "<Gamepad>/leftShoulder").With("Negative", "<Gamepad>/rightShoulder");
        }

        if (_pitchYawAction == null)
        {
            _pitchYawAction = new InputAction("PitchYaw", InputActionType.Value, "<Mouse>/position");
        }

        if (_stickSteerAction == null)
        {
            _stickSteerAction = new InputAction("StickSteer", InputActionType.Value, "<Gamepad>/rightStick");
        }

        if (_boostAction == null)
        {
            _boostAction = new InputAction("Boost", InputActionType.Button, "<Keyboard>/leftShift");
            _boostAction.AddBinding("<Gamepad>/leftStickPress");
        }
    }

    private void OnEnable()
    {
        SetupActions();
        DesktopKeybindStore.BindingsChanged += ReloadKeybinds;
        InputActionHelper.SetActionsEnabled(true, _thrustAction, _rollAction, _pitchYawAction, _stickSteerAction, _boostAction);
        _pitchPid.Reset();
        _yawPid.Reset();
    }

    private void OnDisable()
    {
        DesktopKeybindStore.BindingsChanged -= ReloadKeybinds;
        InputActionHelper.SetActionsEnabled(false, _thrustAction, _rollAction, _pitchYawAction, _stickSteerAction, _boostAction);
    }

    private void ReloadKeybinds()
    {
        if (_runtimeActions != null)
        {
            DesktopKeybindStore.ApplyOverrides(_runtimeActions);
        }
    }

    private void OnDestroy()
    {
        InputActionHelper.DestroyClone(ref _runtimeActions);
    }

    private void Update()
    {
        if (GameManager.IsGameplayBlocked || MobileControlSettings.IsMobileInputActive) return;
        ResolveShip();
        if (_mainCamera == null) _mainCamera = Camera.main;

        UpdateThrottle();
        UpdateBoost();
        UpdateInstructorAndRoll();
    }

    private void ResolveShip()
    {
        if (_shipTransform != null && _shipTransform.gameObject.activeInHierarchy) return;
        _shipTransform = PlayerShipRegistry.PlayerTransform;
    }

    private void UpdateThrottle()
    {
        float input = _thrustAction != null ? _thrustAction.ReadValue<float>() : 0f;
        if (!Mathf.Approximately(input, 0f))
        {
            _throttle = Mathf.Clamp01(_throttle + input * Time.deltaTime * 2f);
        }
    }

    private void UpdateBoost()
    {
        _boostRequested = _boostAction != null && _boostAction.IsPressed();

        if (_boostRequested && !_boostOverheated)
        {
            _boostEnergy = Mathf.Max(0f, _boostEnergy - (_boostDrainRate * Time.deltaTime));
            if (_boostEnergy <= 0f)
            {
                _boostOverheated = true;
            }
        }
        else
        {
            _boostEnergy = Mathf.Min(1f, _boostEnergy + (_boostRegenRate * Time.deltaTime));
            if (_boostOverheated && _boostEnergy >= 0.3f)
            {
                _boostOverheated = false;
            }
        }
    }

    private void UpdateInstructorAndRoll()
    {
        float sens = GameSettings.DesktopSensitivity;
        float invert = GameSettings.DesktopInvertPitch ? -1f : 1f;
        float manualRoll = _rollAction != null ? _rollAction.ReadValue<float>() : 0f;

        // Gamepad right-stick override if active
        Vector2 stick = _stickSteerAction != null ? _stickSteerAction.ReadValue<Vector2>() : Vector2.zero;
        if (stick.sqrMagnitude > (_deadZoneRadius * _deadZoneRadius))
        {
            _yawOutput = Mathf.Clamp(stick.x * sens, -1f, 1f);
            _pitchOutput = Mathf.Clamp(-stick.y * invert * sens, -1f, 1f);
            float stickRoll = Mathf.Abs(manualRoll) > 0.05f ? manualRoll : Mathf.Clamp(-_yawOutput * _autoBankStrength, -1f, 1f);
            _smoothedRoll = Mathf.Lerp(_smoothedRoll, stickRoll, _rollSmoothing * Time.deltaTime);
            _rollOutput = _smoothedRoll;
            return;
        }

        if (_shipTransform == null || _pitchYawAction == null || ScreenCenter.x <= 0f || ScreenCenter.y <= 0f)
        {
            _yawOutput = 0f;
            _pitchOutput = 0f;
            _smoothedRoll = Mathf.Lerp(_smoothedRoll, manualRoll, _rollSmoothing * Time.deltaTime);
            _rollOutput = _smoothedRoll;
            return;
        }

        bool isCockpit = CameraManager.Instance != null && CameraManager.Instance.IsCockpitCameraActive;
        if (isCockpit != _wasCockpitActive)
        {
            _wasCockpitActive = isCockpit;
            _pitchPid.Reset();
            _yawPid.Reset();
        }

        Vector2 mousePos = _pitchYawAction.ReadValue<Vector2>();
        mousePos.x = Mathf.Clamp(mousePos.x, 0f, Screen.width);
        mousePos.y = Mathf.Clamp(mousePos.y, 0f, Screen.height);

        Vector2 normOffset = new Vector2(
            (mousePos.x - ScreenCenter.x) / ScreenCenter.x,
            (mousePos.y - ScreenCenter.y) / ScreenCenter.y);

        if (normOffset.magnitude < _deadZoneRadius)
        {
            normOffset = Vector2.zero;
        }

        Vector3 desiredForward;
        if (!isCockpit && _mainCamera != null && !GameSettings.DesktopInvertPitch)
        {
            Vector2 targetScreen = new Vector2(
                ScreenCenter.x + normOffset.x * ScreenCenter.x,
                ScreenCenter.y + normOffset.y * ScreenCenter.y);
            desiredForward = _mainCamera.ScreenPointToRay(targetScreen).direction;
        }
        else
        {
            float halfFovRad = (_mainCamera != null ? _mainCamera.fieldOfView : 60f) * 0.5f * Mathf.Deg2Rad;
            float tanHalfV = Mathf.Tan(halfFovRad);
            float aspect = _mainCamera != null
                ? _mainCamera.aspect
                : (Screen.height > 0 ? (float)Screen.width / Screen.height : 16f / 9f);

            desiredForward = (_shipTransform.forward +
                              (_shipTransform.right * (normOffset.x * tanHalfV * aspect)) +
                              (_shipTransform.up * (normOffset.y * invert * tanHalfV))).normalized;
        }

        Vector3 localDir = _shipTransform.InverseTransformDirection(desiredForward);
        float forwardZ = Mathf.Max(0.05f, localDir.z);

        float yawErrorDeg = Mathf.Atan2(localDir.x, forwardZ) * Mathf.Rad2Deg;
        float pitchErrorDeg = -Mathf.Atan2(localDir.y, forwardZ) * Mathf.Rad2Deg;

        float effectiveMaxAngle = Mathf.Max(5f, _maxAngleErrorDegrees / Mathf.Max(0.35f, sens));
        float normYawError = Mathf.Clamp(yawErrorDeg / effectiveMaxAngle, -1f, 1f);
        float normPitchError = Mathf.Clamp(pitchErrorDeg / effectiveMaxAngle, -1f, 1f);

        _yawOutput = _yawPid.UpdateError(Time.deltaTime, normYawError);
        _pitchOutput = _pitchPid.UpdateError(Time.deltaTime, normPitchError);

        // Auto-bank wings into turns for crisp dogfight carving unless manual roll (Q/E) is pressed
        float targetRoll = Mathf.Abs(manualRoll) > 0.05f
            ? manualRoll
            : Mathf.Clamp(-_yawOutput * _autoBankStrength, -1f, 1f);

        _smoothedRoll = Mathf.Lerp(_smoothedRoll, targetRoll, _rollSmoothing * Time.deltaTime);
        _rollOutput = _smoothedRoll;
    }

    public override float YawAmount => _yawOutput;
    public override float PitchAmount => _pitchOutput;
    public override float RollAmount => _rollOutput;
    public override float Throttle => _throttle;
    public override bool IsBoosting => _boostRequested && !_boostOverheated && _boostEnergy > 0.01f;
    public override float BoostEnergy => _boostEnergy;
    public override float ThrustAmount => IsBoosting ? Mathf.Max(_throttle, 1f) * _boostMultiplier : _throttle;

    // Public API for HUD/external control
    public void SetThrottle(float value) => _throttle = Mathf.Clamp01(value);
    public void SetBoostRequested(bool active) => _boostRequested = active;
}

public class DesktopMovementControl : DesktopMovementControls
{
}
