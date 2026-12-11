using System;
using UnityEngine;
using UnityEngine.InputSystem;

[Serializable]
public class DesktopMovementControls : MovementControlsBase
{
    [Header("Input Settings")]
    [SerializeField] private float _deadZoneRadius = 0.1f;
    [SerializeField] private InputActionAsset _inputActions;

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
    private float _rollAmount;
    private float _throttle = 0.5f;
    private float _boostEnergy = 1f;
    private bool _boostRequested;
    private bool _boostOverheated;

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
        UpdateThrottle();
        UpdateRoll();
        UpdateBoost();
    }

    private void UpdateRoll()
    {
        float roll = _rollAction != null ? _rollAction.ReadValue<float>() : 0f;
        _rollAmount = Mathf.Lerp(_rollAmount, roll, Time.deltaTime * 3f);
    }

    private void UpdateThrottle()
    {
        float input = ReadThrottleInput();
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

    // Throttle control (for keyboard: W/S ramp up/down; for gamepad: left stick Y)
    private float ReadThrottleInput()
    {
        if (_thrustAction == null) return 0f;
        return _thrustAction.ReadValue<float>();
    }

    public override float YawAmount
    {
        get
        {
            float sens = GameSettings.DesktopSensitivity;
            float stickX = _stickSteerAction != null ? _stickSteerAction.ReadValue<Vector2>().x : 0f;
            if (Mathf.Abs(stickX) > _deadZoneRadius) return ApplySteeringCurve(stickX, sens);

            if (_pitchYawAction == null || ScreenCenter.x <= 0f) return 0f;
            Vector2 mousePosition = _pitchYawAction.ReadValue<Vector2>();
            float yaw = (mousePosition.x - ScreenCenter.x) / ScreenCenter.x;
            return Mathf.Abs(yaw) > _deadZoneRadius ? ApplySteeringCurve(yaw, sens) : 0f;
        }
    }

    public override float PitchAmount
    {
        get
        {
            float sens = GameSettings.DesktopSensitivity;
            float invert = GameSettings.DesktopInvertPitch ? -1f : 1f;
            float stickY = _stickSteerAction != null ? _stickSteerAction.ReadValue<Vector2>().y * -1f : 0f;
            if (Mathf.Abs(stickY) > _deadZoneRadius) return ApplySteeringCurve(stickY * invert, sens);

            if (_pitchYawAction == null || ScreenCenter.y <= 0f) return 0f;
            Vector2 mousePosition = _pitchYawAction.ReadValue<Vector2>();
            float pitch = (mousePosition.y - ScreenCenter.y) / ScreenCenter.y;
            return Mathf.Abs(pitch) > _deadZoneRadius ? ApplySteeringCurve(pitch * -1f * invert, sens) : 0f;
        }
    }

    private float ApplySteeringCurve(float rawAxis, float sensitivity)
    {
        float abs = Mathf.Clamp01(Mathf.Abs(rawAxis));
        float curved = Mathf.Pow(abs, 1.35f) * sensitivity;
        return Mathf.Clamp(Mathf.Sign(rawAxis) * curved, -1f, 1f);
    }

    public override float RollAmount => _rollAmount;

    /// <summary>
    /// Normalized base throttle 0..1 (without boost multiplier).
    /// Keyboard: W/S ramp. Gamepad: left stick Y.
    /// </summary>
    public override float Throttle => _throttle;

    /// <summary>
    /// True when afterburner/boost is actively engaged.
    /// </summary>
    public override bool IsBoosting => _boostRequested && !_boostOverheated && _boostEnergy > 0.01f;

    /// <summary>
    /// Current boost energy 0..1 (for HUD gauge).
    /// </summary>
    public override float BoostEnergy => _boostEnergy;

    /// <summary>
    /// Final thrust amount including boost multiplier.
    /// </summary>
    public override float ThrustAmount => IsBoosting ? Mathf.Max(_throttle, 1f) * _boostMultiplier : _throttle;

    // Public API for HUD/external control
    public void SetThrottle(float value) => _throttle = Mathf.Clamp01(value);
    public void SetBoostRequested(bool active) => _boostRequested = active;
}

public class DesktopMovementControl : DesktopMovementControls
{
}