using System;
using UnityEngine;
using UnityEngine.InputSystem;

[Serializable]
public class DesktopWeaponControls : WeaponControlsBase
{
    [SerializeField] private InputActionAsset _inputActions;

    private InputActionAsset _runtimeActions;
    private InputAction _primaryFireAction;
    private InputAction _secondaryFireAction;

    public override bool PrimaryFired => _primaryFireAction != null && _primaryFireAction.IsPressed();
    public override bool SecondaryFired => _secondaryFireAction != null && _secondaryFireAction.WasPressedThisFrame();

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
            DesktopKeybindStore.ApplyOverrides(_runtimeActions);
            _primaryFireAction = _runtimeActions.FindAction("Ship/PrimaryFire");
            _secondaryFireAction = _runtimeActions.FindAction("Ship/SecondaryFire");
        }

        if (_primaryFireAction == null)
        {
            _primaryFireAction = new InputAction("PrimaryFire", InputActionType.Button, "<Mouse>/leftButton");
            _primaryFireAction.AddBinding("<Gamepad>/rightTrigger");
        }

        if (_secondaryFireAction == null)
        {
            _secondaryFireAction = new InputAction("SecondaryFire", InputActionType.Button, "<Mouse>/rightButton");
            _secondaryFireAction.AddBinding("<Gamepad>/leftTrigger");
        }
    }

    private void OnEnable()
    {
        SetupActions();
        DesktopKeybindStore.BindingsChanged += ReloadKeybinds;
        InputActionHelper.SetActionsEnabled(true, _primaryFireAction, _secondaryFireAction);
    }

    private void OnDisable()
    {
        DesktopKeybindStore.BindingsChanged -= ReloadKeybinds;
        InputActionHelper.SetActionsEnabled(false, _primaryFireAction, _secondaryFireAction);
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
}