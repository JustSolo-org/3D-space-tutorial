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

    public const float TouchSensMin = 0.10f;
    public const float TouchSensMax = 1.20f;
    public const float DefaultTouchSens = 0.45f;
    public const float GyroSensMin = 0.10f;
    public const float GyroSensMax = 1.20f;
    public const float DefaultGyroSens = 0.40f;

    private const string ModeKey = "Mobile_SteeringMode_v2";
    private const string TouchSensKey = "Mobile_TouchSens_v4";
    private const string GyroSensKey = "Mobile_GyroSens_v3";
    private const string GyroDeadzoneKey = "Mobile_GyroDeadzone";
    private const string InvertPitchKey = "Mobile_InvertPitch";
    private const string AutoFireKey = "Mobile_AutoFire";

    public static event Action SettingsChanged;

    public static bool SimulateMobileInEditor { get; set; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStaticState()
    {
        SettingsChanged = null;
        SimulateMobileInEditor = false;
    }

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
        get => Mathf.Clamp(PlayerPrefs.GetFloat(TouchSensKey, DefaultTouchSens), TouchSensMin, TouchSensMax);
        set
        {
            PlayerPrefs.SetFloat(TouchSensKey, Mathf.Clamp(value, TouchSensMin, TouchSensMax));
            PlayerPrefs.Save();
            SettingsChanged?.Invoke();
        }
    }

    public static float GyroSensitivity
    {
        get => Mathf.Clamp(PlayerPrefs.GetFloat(GyroSensKey, DefaultGyroSens), GyroSensMin, GyroSensMax);
        set
        {
            PlayerPrefs.SetFloat(GyroSensKey, Mathf.Clamp(value, GyroSensMin, GyroSensMax));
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
