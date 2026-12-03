using System;
using UnityEngine;

/// <summary>
/// Persistent mobile control preferences (Touch/Gyro mode, sensitivities, deadzones, and auto-fire).
/// </summary>
public static class MobileControlSettings
{
    public enum SteeringMode
    {
        Touch = 0,
        Gyro = 1
    }

    private const string ModeKey = "Mobile_SteeringMode";
    private const string TouchSensKey = "Mobile_TouchSens";
    private const string GyroSensKey = "Mobile_GyroSens";
    private const string GyroDeadzoneKey = "Mobile_GyroDeadzone";
    private const string InvertPitchKey = "Mobile_InvertPitch";
    private const string AutoFireKey = "Mobile_AutoFire";

    public static event Action SettingsChanged;

    public static bool SimulateMobileInEditor { get; set; }

    public static bool IsMobileInputActive =>
        Application.isMobilePlatform ||
#if UNITY_ANDROID || UNITY_IOS
        true;
#else
        SimulateMobileInEditor ||
        (GameManager.Instance != null && GameManager.Instance.IsMobileActive);
#endif

    public static SteeringMode Mode
    {
        get => (SteeringMode)PlayerPrefs.GetInt(ModeKey, (int)SteeringMode.Touch);
        set
        {
            PlayerPrefs.SetInt(ModeKey, (int)value);
            PlayerPrefs.Save();
            SettingsChanged?.Invoke();
        }
    }

    public static float TouchSensitivity
    {
        get => PlayerPrefs.GetFloat(TouchSensKey, 1f);
        set
        {
            PlayerPrefs.SetFloat(TouchSensKey, Mathf.Clamp(value, 0.3f, 2.5f));
            PlayerPrefs.Save();
            SettingsChanged?.Invoke();
        }
    }

    public static float GyroSensitivity
    {
        get => PlayerPrefs.GetFloat(GyroSensKey, 1.25f);
        set
        {
            PlayerPrefs.SetFloat(GyroSensKey, Mathf.Clamp(value, 0.3f, 3f));
            PlayerPrefs.Save();
            SettingsChanged?.Invoke();
        }
    }

    public static float GyroDeadzone
    {
        get => PlayerPrefs.GetFloat(GyroDeadzoneKey, 0.05f);
        set
        {
            PlayerPrefs.SetFloat(GyroDeadzoneKey, Mathf.Clamp(value, 0f, 0.25f));
            PlayerPrefs.Save();
            SettingsChanged?.Invoke();
        }
    }

    public static bool InvertPitch
    {
        get => PlayerPrefs.GetInt(InvertPitchKey, 0) == 1;
        set
        {
            PlayerPrefs.SetInt(InvertPitchKey, value ? 1 : 0);
            PlayerPrefs.Save();
            SettingsChanged?.Invoke();
        }
    }

    public static bool AutoFire
    {
        get => PlayerPrefs.GetInt(AutoFireKey, 0) == 1;
        set
        {
            PlayerPrefs.SetInt(AutoFireKey, value ? 1 : 0);
            PlayerPrefs.Save();
            SettingsChanged?.Invoke();
        }
    }
}
