using System;
using UnityEngine;
using UnityEngine.InputSystem;

[Serializable]
public class DesktopMovementControls : MovementControlsBase
{
    [SerializeField] private float _deadZoneRadius = 0.1f;
    [SerializeField] private InputActionAsset _inputActions;

    private InputActionAsset _runtimeActions;
    private InputAction _thrustAction;
    private InputAction _rollAction;
    private InputAction _pitchYawAction;
    private InputAction _stickSteerAction;
    private float _rollAmount;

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
            _thrustAction = _runtimeActions.FindAction("Ship/Thrust");
            _rollAction = _runtimeActions.FindAction("Ship/Roll");
            _pitchYawAction = _runtimeActions.FindAction("Ship/PitchYaw");
            _stickSteerAction = _runtimeActions.FindAction("Ship/StickSteer");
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
    }

    private void OnEnable()
    {
        SetupActions();
        InputActionHelper.SetActionsEnabled(true, _thrustAction, _rollAction, _pitchYawAction, _stickSteerAction);
    }

    private void OnDisable()
    {
        InputActionHelper.SetActionsEnabled(false, _thrustAction, _rollAction, _pitchYawAction, _stickSteerAction);
    }

    private void OnDestroy()
    {
        InputActionHelper.DestroyClone(ref _runtimeActions);
    }

    public override float YawAmount
    {
        get
        {
            float stickX = _stickSteerAction != null ? _stickSteerAction.ReadValue<Vector2>().x : 0f;
            if (Mathf.Abs(stickX) > _deadZoneRadius) return stickX;

            if (_pitchYawAction == null || ScreenCenter.x <= 0f) return 0f;
            Vector2 mousePosition = _pitchYawAction.ReadValue<Vector2>();
            float yaw = (mousePosition.x - ScreenCenter.x) / ScreenCenter.x;
            return Mathf.Abs(yaw) > _deadZoneRadius ? Mathf.Clamp(yaw, -1f, 1f) : 0f;
        }
    }

    public override float PitchAmount
    {
        get
        {
            float stickY = _stickSteerAction != null ? _stickSteerAction.ReadValue<Vector2>().y * -1f : 0f;
            if (Mathf.Abs(stickY) > _deadZoneRadius) return stickY;

            if (_pitchYawAction == null || ScreenCenter.y <= 0f) return 0f;
            Vector2 mousePosition = _pitchYawAction.ReadValue<Vector2>();
            float pitch = (mousePosition.y - ScreenCenter.y) / ScreenCenter.y;
            return Mathf.Abs(pitch) > _deadZoneRadius ? Mathf.Clamp(pitch * -1f, -1f, 1f) : 0f;
        }
    }

    public override float RollAmount
    {
        get
        {
            float roll = _rollAction != null ? _rollAction.ReadValue<float>() : 0f;
            _rollAmount = Mathf.Lerp(_rollAmount, roll, Time.deltaTime * 3f);
            return _rollAmount;
        }
    }

    public override float ThrustAmount => _thrustAction != null ? _thrustAction.ReadValue<float>() : 0f;
}

public class DesktopMovementControl : DesktopMovementControls
{
}