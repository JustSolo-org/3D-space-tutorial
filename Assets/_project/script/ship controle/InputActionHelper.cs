using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Shared helper for cloning an InputActionAsset and toggling its action bindings cleanly.
/// </summary>
public static class InputActionHelper
{
    public static InputActionAsset CloneAsset(InputActionAsset asset)
    {
        return asset != null ? Object.Instantiate(asset) : null;
    }

    public static void SetActionsEnabled(bool enabled, params InputAction[] actions)
    {
        if (actions == null) return;
        foreach (InputAction action in actions)
        {
            if (action == null) continue;
            if (enabled) action.Enable();
            else action.Disable();
        }
    }

    public static void DestroyClone(ref InputActionAsset runtimeAsset)
    {
        if (runtimeAsset == null) return;
        Object.Destroy(runtimeAsset);
        runtimeAsset = null;
    }
}
