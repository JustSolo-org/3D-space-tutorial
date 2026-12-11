using System;
using UnityEngine;

/// <summary>
/// Persistent Audio, Control, and Graphics settings backed by PlayerPrefs.
/// </summary>
public static class GameSettings
{
    public const float DesktopSensMin = 0.20f;
    public const float DesktopSensMax = 1.50f;
    public const float DefaultDesktopSens = 0.65f;

    private const string KeyMasterVol = "GS_MasterVol";
    private const string KeyMusicVol = "GS_MusicVol";
    private const string KeySfxVol = "GS_SfxVol";
    private const string KeyQuality = "GS_Quality_v2";
    private const string KeyTargetFps = "GS_TargetFps";
    private const string KeyDefaultCamera = "GS_DefaultCamera"; // 0 = Cockpit, 1 = 3rd Person
    private const string KeyDesktopSens = "GS_DesktopSens_v1";

    public static event Action SettingsApplied;

    public static float MasterVolume
    {
        get => PlayerPrefs.GetFloat(KeyMasterVol, 0.85f);
        set
        {
            PlayerPrefs.SetFloat(KeyMasterVol, Mathf.Clamp01(value));
            PlayerPrefs.Save();
            ApplyAudio();
        }
    }

    public static float MusicVolume
    {
        get => PlayerPrefs.GetFloat(KeyMusicVol, 0.7f);
        set
        {
            PlayerPrefs.SetFloat(KeyMusicVol, Mathf.Clamp01(value));
            PlayerPrefs.Save();
            ApplyAudio();
        }
    }

    public static float SfxVolume
    {
        get => PlayerPrefs.GetFloat(KeySfxVol, 0.9f);
        set
        {
            PlayerPrefs.SetFloat(KeySfxVol, Mathf.Clamp01(value));
            PlayerPrefs.Save();
            ApplyAudio();
        }
    }

    public static int QualityIndex
    {
        get
        {
            int max = Mathf.Max(0, QualitySettings.names.Length - 1);
            int fallback = Application.isMobilePlatform ? 0 : (max >= 1 ? 1 : max);
            return Mathf.Clamp(PlayerPrefs.GetInt(KeyQuality, fallback), 0, max);
        }
        set
        {
            int max = Mathf.Max(0, QualitySettings.names.Length - 1);
            PlayerPrefs.SetInt(KeyQuality, Mathf.Clamp(value, 0, max));
            PlayerPrefs.Save();
            ApplyGraphics();
        }
    }

    public static int TargetFps
    {
        get => PlayerPrefs.GetInt(KeyTargetFps, 60);
        set
        {
            int clamped = value <= 35 ? 30 : 60;
            PlayerPrefs.SetInt(KeyTargetFps, clamped);
            PlayerPrefs.Save();
            ApplyGraphics();
        }
    }

    /// <summary>0 = Cockpit FPV, 1 = 3rd-Person Follow.</summary>
    public static int DefaultCameraIndex
    {
        get => Mathf.Clamp(PlayerPrefs.GetInt(KeyDefaultCamera, 1), 0, 1);
        set
        {
            PlayerPrefs.SetInt(KeyDefaultCamera, Mathf.Clamp(value, 0, 1));
            PlayerPrefs.Save();
        }
    }

    public static float DesktopSensitivity
    {
        get => Mathf.Clamp(PlayerPrefs.GetFloat(KeyDesktopSens, DefaultDesktopSens), DesktopSensMin, DesktopSensMax);
        set
        {
            PlayerPrefs.SetFloat(KeyDesktopSens, Mathf.Clamp(value, DesktopSensMin, DesktopSensMax));
            PlayerPrefs.Save();
            SettingsApplied?.Invoke();
        }
    }

    public static void ApplyAll()
    {
        ApplyAudio();
        ApplyGraphics();
        SettingsApplied?.Invoke();
    }

    public static void ApplyAudio()
    {
        AudioListener.volume = MasterVolume;

        if (MusicManager.Instance != null)
        {
            foreach (AudioSource src in MusicManager.Instance.GetComponentsInChildren<AudioSource>(true))
            {
                if (src != null) src.volume = MusicVolume;
            }
        }

        if (SoundManager.Instance != null)
        {
            AudioSource sfx = SoundManager.Instance.GetComponent<AudioSource>();
            if (sfx != null) sfx.volume = SfxVolume;
        }
    }

    public static void ApplyGraphics()
    {
        if (QualitySettings.names != null && QualitySettings.names.Length > 0)
        {
            QualitySettings.SetQualityLevel(QualityIndex, true);
        }
        QualitySettings.vSyncCount = 0;
        Application.targetFrameRate = TargetFps;
    }

    public static void ResetDefaults()
    {
        MasterVolume = 0.85f;
        MusicVolume = 0.7f;
        SfxVolume = 0.9f;
        int maxQuality = Mathf.Max(0, QualitySettings.names.Length - 1);
        QualityIndex = Application.isMobilePlatform ? 0 : (maxQuality >= 1 ? 1 : maxQuality);
        TargetFps = 60;
        DefaultCameraIndex = 1;
        DesktopSensitivity = DefaultDesktopSens;

        MobileControlSettings.Mode = MobileControlSettings.SteeringMode.Touch;
        MobileControlSettings.TouchSensitivity = MobileControlSettings.DefaultTouchSens;
        MobileControlSettings.GyroSensitivity = MobileControlSettings.DefaultGyroSens;
        MobileControlSettings.GyroDeadzone = 0.04f;
        MobileControlSettings.InvertPitch = false;
        MobileControlSettings.AutoFire = true;

        ApplyAll();
    }
}
