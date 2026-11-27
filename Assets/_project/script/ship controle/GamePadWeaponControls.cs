using System;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Gamepad weapon firing strategy reading triggers and face buttons via Unity InputSystem.
/// </summary>
[Serializable]
public class GamePadWeaponControls : WeaponControlsBase
{
    [SerializeField] private InputActionAsset _inputActions;
    [SerializeField, Range(0.05f, 0.95f)] private float _triggerThreshold = 0.2f;

    private InputActionAsset _runtimeActions;
    private InputAction _primaryFireAction;
    private InputAction _secondaryFireAction;

    public override bool PrimaryFired => IsActionActive(_primaryFireAction);
    public override bool SecondaryFired => IsActionActive(_secondaryFireAction);

    private void Awake()
    {
        SetupActions();
    }

    private void SetupActions()
    {
        if (_primaryFireAction != null) return;

        _runtimeActions = InputActionHelper.CloneAsset(_inputActions);
        if (_runtimeActions != null)
        {
            _primaryFireAction = _runtimeActions.FindAction("GamePad/PrimaryFire");
            _secondaryFireAction = _runtimeActions.FindAction("GamePad/SecondaryFire");
        }

        if (_primaryFireAction == null)
        {
            _primaryFireAction = new InputAction("PrimaryFire", InputActionType.Button, "<Gamepad>/rightTrigger");
            _primaryFireAction.AddBinding("<Gamepad>/buttonSouth");
        }

        if (_secondaryFireAction == null)
        {
            _secondaryFireAction = new InputAction("SecondaryFire", InputActionType.Button, "<Gamepad>/leftTrigger");
            _secondaryFireAction.AddBinding("<Gamepad>/buttonEast");
        }
    }

    private void OnEnable()
    {
        SetupActions();
        InputActionHelper.SetActionsEnabled(true, _primaryFireAction, _secondaryFireAction);
    }

    private void OnDisable()
    {
        InputActionHelper.SetActionsEnabled(false, _primaryFireAction, _secondaryFireAction);
    }

    private void OnDestroy()
    {
        InputActionHelper.DestroyClone(ref _runtimeActions);
    }

    private bool IsActionActive(InputAction action)
    {
        return action != null && (action.IsPressed() || action.ReadValue<float>() >= _triggerThreshold);
    }
}
