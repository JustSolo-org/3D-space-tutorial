using System;
using UnityEngine;

public class ShipInputManager : MonoBehaviour
{
    public enum InputType
    {
        HumanDesktop,
        HumanGamePad,
        HumanMobile,
        Bot
    }

    public static IMovementControls GetMovementControls(InputType inputType)
    {
        return inputType switch
        {
            InputType.HumanDesktop => GetOrCreateControl<DesktopMovementControls>("DesktopMovementControls"),
            InputType.HumanGamePad => GetOrCreateControl<GamePadMovementControls>("GamePadMovementControls"),
            InputType.HumanMobile => GetOrCreateControl<MobileMovementControls>("MobileMovementControls"),
            InputType.Bot => null,
            _ => throw new ArgumentOutOfRangeException(nameof(inputType), inputType, null)
        };
    }

    public static IWeaponControls GetWeaponControls(InputType inputType)
    {
        return inputType switch
        {
            InputType.HumanDesktop => GetOrCreateControl<DesktopWeaponControls>("DesktopWeaponControls"),
            InputType.HumanGamePad => GetOrCreateControl<GamePadWeaponControls>("GamePadWeaponControls"),
            InputType.HumanMobile => GetOrCreateControl<MobileWeaponControls>("MobileWeaponControls"),
            InputType.Bot => null,
            _ => throw new ArgumentOutOfRangeException(nameof(inputType), inputType, null)
        };
    }

    private static T GetOrCreateControl<T>(string objectName) where T : Component
    {
        T existing = FindAnyObjectByType<T>();
        if (existing != null) return existing;

        GameObject go = new GameObject(objectName);
        return go.AddComponent<T>();
    }
}

public class ShipIInputManager : ShipInputManager
{
    public static IMovementControls GetIMovementControls(InputType inputType) => GetMovementControls(inputType);
}
