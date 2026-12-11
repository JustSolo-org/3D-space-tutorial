using System;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Persistent keybinding override store for Windows / Desktop InputActionAssets.
/// Saves and loads Unity Input System binding overrides via PlayerPrefs.
/// </summary>
public static class DesktopKeybindStore
{
    public readonly struct KeybindSlot
    {
        public readonly string DisplayName;
        public readonly string ActionPath;
        public readonly string CompositePartName;
        public readonly string FallbackLabel;

        public KeybindSlot(string displayName, string actionPath, string compositePartName, string fallbackLabel)
        {
            DisplayName = displayName;
            ActionPath = actionPath;
            CompositePartName = compositePartName;
            FallbackLabel = fallbackLabel;
        }
    }

    private const string PrefsKey = "DKB_BindingOverrides_v1";

    public static readonly KeybindSlot[] Slots =
    {
        new KeybindSlot("Throttle Up",    "Ship/Thrust",        "positive", "W"),
        new KeybindSlot("Throttle Down",  "Ship/Thrust",        "negative", "S"),
        new KeybindSlot("Roll Left",      "Ship/Roll",          "positive", "Q"),
        new KeybindSlot("Roll Right",     "Ship/Roll",          "negative", "E"),
        new KeybindSlot("Boost / WEP",    "Ship/Boost",         null,       "Left Shift"),
        new KeybindSlot("Primary Fire",   "Ship/PrimaryFire",   null,       "LMB"),
        new KeybindSlot("Launch Missile", "Ship/SecondaryFire", null,       "RMB"),
        new KeybindSlot("Target Zoom",    "Ship/Zoom",          null,       "Z"),
        new KeybindSlot("Switch Camera",  "Ship/SwitchCamera",  null,       "V")
    };

    public static event Action BindingsChanged;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStaticState()
    {
        BindingsChanged = null;
    }

    public static bool HasSavedOverrides => PlayerPrefs.HasKey(PrefsKey);

    public static string GetSavedOverridesJson()
    {
        return PlayerPrefs.GetString(PrefsKey, string.Empty);
    }

    public static void ApplyOverrides(InputActionAsset asset)
    {
        if (asset == null) return;
        asset.RemoveAllBindingOverrides();
        string json = GetSavedOverridesJson();
        if (!string.IsNullOrEmpty(json))
        {
            asset.LoadBindingOverridesFromJson(json);
        }
    }

    public static void SaveOverrides(InputActionAsset asset)
    {
        if (asset == null) return;
        string json = asset.SaveBindingOverridesAsJson();
        if (string.IsNullOrEmpty(json))
        {
            PlayerPrefs.DeleteKey(PrefsKey);
        }
        else
        {
            PlayerPrefs.SetString(PrefsKey, json);
        }
        PlayerPrefs.Save();
        BindingsChanged?.Invoke();
    }

    public static void ResetToDefaults(InputActionAsset asset = null)
    {
        if (asset != null)
        {
            asset.RemoveAllBindingOverrides();
        }
        PlayerPrefs.DeleteKey(PrefsKey);
        PlayerPrefs.Save();
        BindingsChanged?.Invoke();
    }

    /// <summary>
    /// Resolves the Desktop (Keyboard/Mouse) binding index for a slot on the given InputAction.
    /// </summary>
    public static int FindBindingIndex(InputAction action, string compositePartName)
    {
        if (action == null) return -1;

        var bindings = action.bindings;
        if (!string.IsNullOrEmpty(compositePartName))
        {
            for (int i = 0; i < bindings.Count; i++)
            {
                if (bindings[i].isPartOfComposite &&
                    string.Equals(bindings[i].name, compositePartName, StringComparison.OrdinalIgnoreCase))
                {
                    string path = bindings[i].effectivePath;
                    if (string.IsNullOrEmpty(path) || path.StartsWith("<Keyboard>", StringComparison.OrdinalIgnoreCase) ||
                        path.StartsWith("<Mouse>", StringComparison.OrdinalIgnoreCase))
                    {
                        return i;
                    }
                }
            }

            for (int i = 0; i < bindings.Count; i++)
            {
                if (bindings[i].isPartOfComposite &&
                    string.Equals(bindings[i].name, compositePartName, StringComparison.OrdinalIgnoreCase))
                {
                    return i;
                }
            }
            return -1;
        }

        for (int i = 0; i < bindings.Count; i++)
        {
            if (bindings[i].isComposite || bindings[i].isPartOfComposite) continue;
            string path = bindings[i].effectivePath;
            if (string.IsNullOrEmpty(path) || path.StartsWith("<Keyboard>", StringComparison.OrdinalIgnoreCase) ||
                path.StartsWith("<Mouse>", StringComparison.OrdinalIgnoreCase))
            {
                return i;
            }
        }

        for (int i = 0; i < bindings.Count; i++)
        {
            if (!bindings[i].isComposite && !bindings[i].isPartOfComposite)
            {
                return i;
            }
        }

        return -1;
    }

    public static string GetDisplayString(InputActionAsset asset, KeybindSlot slot)
    {
        if (asset == null) return slot.FallbackLabel;
        InputAction action = asset.FindAction(slot.ActionPath, throwIfNotFound: false);
        int idx = FindBindingIndex(action, slot.CompositePartName);
        if (action == null || idx < 0) return slot.FallbackLabel;

        string label = action.GetBindingDisplayString(idx);
        return string.IsNullOrEmpty(label) ? slot.FallbackLabel : label;
    }
}
