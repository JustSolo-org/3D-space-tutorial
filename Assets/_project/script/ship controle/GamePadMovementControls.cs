using System;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Gamepad movement strategy reading analog sticks and shoulder bumpers via Unity InputSystem.
/// Includes Boost/Afterburner support (Left Stick Press / Left Trigger hold).
/// </summary>
[Serializable]
public class GamePadMovementControls : MovementControlsBase
{
    [Header("Input Settings")]
    [SerializeField, Range(0f, 0.5f)] private float _deadZoneRadius = 0.15f;
    [SerializeField] private bool _invertPitch;
    [SerializeField] private float _rollSmoothing = 3f;
    [SerializeField] private InputActionAsset _inputActions;

    [Header("Boost/Afterburner")]
    [SerializeField, Range(1f, 3f)] private float _boostMultiplier = 1.5f;
    [SerializeField, Range(0f, 1f)] private float _boostDrainRate = 0.3f;
    [SerializeField, Range(0f, 1f)] private float _boostRegenRate = 0.15f;

    private InputActionAsset _runtimeActions;
    private InputAction _thrustAction;
    private InputAction _rollAction;
    private InputAction _pitchYawAction;
    private InputAction _boostAction;
    private float _rollAmount;
    private float _throttle = 0.5f;
    private float _boostEnergy = 1f;
    private bool _boostRequested;
    private bool _boostOverheated;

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
            _thrustAction = _runtimeActions.FindAction("GamePad/Thrust");
            _rollAction = _runtimeActions.FindAction("GamePad/Roll");
            _pitchYawAction = _runtimeActions.FindAction("GamePad/PitchYaw");
            _boostAction = _runtimeActions.FindAction("GamePad/Boost");
        }

        if (_thrustAction == null)
        {
            _thrustAction = new InputAction("Thrust", InputActionType.Value, "<Gamepad>/leftStick/y");
            _thrustAction.AddBinding("<Gamepad>/dpad/y");
        }

        if (_rollAction == null)
        {
            _rollAction = new InputAction("Roll", InputActionType.Value);
            _rollAction.AddCompositeBinding("1DAxis")
                .With("Positive", "<Gamepad>/leftShoulder")
                .With("Negative", "<Gamepad>/rightShoulder");
            _rollAction.AddBinding("<Gamepad>/leftStick/x").WithProcessor("Invert");
        }

        if (_pitchYawAction == null)
        {
            _pitchYawAction = new InputAction("PitchYaw", InputActionType.Value, "<Gamepad>/rightStick");
        }

        if (_boostAction == null)
        {
            _boostAction = new InputAction("Boost", InputActionType.Button, "<Gamepad>/leftStickPress");
            _boostAction.AddBinding("<Gamepad>/leftTrigger");
        }
    }

    private void OnEnable()
    {
        SetupActions();
        InputActionHelper.SetActionsEnabled(true, _thrustAction, _rollAction, _pitchYawAction, _boostAction);
    }

    private void OnDisable()
    {
        InputActionHelper.SetActionsEnabled(false, _thrustAction, _rollAction, _pitchYawAction, _boostAction);
    }

    private void OnDestroy()
    {
        InputActionHelper.DestroyClone(ref _runtimeActions);
    }

    private void Update()
    {
        if (GameManager.IsGameplayBlocked) return;
        UpdateThrottle();
        UpdateRoll();
        UpdateBoost();
    }

    private void UpdateThrottle()
    {
        float input = _thrustAction != null ? ApplyDeadZone(_thrustAction.ReadValue<float>()) : 0f;
        if (!Mathf.Approximately(input, 0f))
        {
            _throttle = Mathf.Clamp01(_throttle + input * Time.deltaTime * 2f);
        }
    }

    private void UpdateRoll()
    {
        float rawRoll = _rollAction != null ? ApplyDeadZone(_rollAction.ReadValue<float>()) : 0f;
        _rollAmount = Mathf.Lerp(_rollAmount, rawRoll, Time.deltaTime * _rollSmoothing);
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

    private float ApplyDeadZone(float value)
    {
        return Mathf.Abs(value) > _deadZoneRadius ? Mathf.Clamp(value, -1f, 1f) : 0f;
    }

    public override float YawAmount
    {
        get
        {
            float rawYaw = _pitchYawAction != null ? _pitchYawAction.ReadValue<Vector2>().x : 0f;
            return ApplyDeadZone(rawYaw);
        }
    }

    public override float PitchAmount
    {
        get
        {
            float rawPitch = _pitchYawAction != null ? _pitchYawAction.ReadValue<Vector2>().y : 0f;
            float sign = _invertPitch ? 1f : -1f;
            return ApplyDeadZone(rawPitch * sign);
        }
    }

    public override float RollAmount => _rollAmount;

    /// <summary>
    /// Normalized base throttle 0..1 (without boost multiplier).
    /// Gamepad: left stick Y (or D-pad).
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