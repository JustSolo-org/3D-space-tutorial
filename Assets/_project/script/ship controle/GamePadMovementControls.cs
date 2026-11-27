using System;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Gamepad movement strategy reading analog sticks and shoulder bumpers via Unity InputSystem.
/// </summary>
[Serializable]
public class GamePadMovementControls : MovementControlsBase
{
    [SerializeField, Range(0f, 0.5f)] private float _deadZoneRadius = 0.15f;
    [SerializeField] private bool _invertPitch;
    [SerializeField] private float _rollSmoothing = 3f;
    [SerializeField] private InputActionAsset _inputActions;

    private InputActionAsset _runtimeActions;
    private InputAction _thrustAction;
    private InputAction _rollAction;
    private InputAction _pitchYawAction;
    private float _rollAmount;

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
    }

    private void OnEnable()
    {
        SetupActions();
        InputActionHelper.SetActionsEnabled(true, _thrustAction, _rollAction, _pitchYawAction);
    }

    private void OnDisable()
    {
        InputActionHelper.SetActionsEnabled(false, _thrustAction, _rollAction, _pitchYawAction);
    }

    private void OnDestroy()
    {
        InputActionHelper.DestroyClone(ref _runtimeActions);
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

    public override float RollAmount
    {
        get
        {
            float rawRoll = _rollAction != null ? ApplyDeadZone(_rollAction.ReadValue<float>()) : 0f;
            _rollAmount = Mathf.Lerp(_rollAmount, rawRoll, Time.deltaTime * _rollSmoothing);
            return _rollAmount;
        }
    }

    public override float ThrustAmount
    {
        get
        {
            float rawThrust = _thrustAction != null ? _thrustAction.ReadValue<float>() : 0f;
            return ApplyDeadZone(rawThrust);
        }
    }
}
