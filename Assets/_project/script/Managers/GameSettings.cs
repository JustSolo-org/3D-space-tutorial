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
    private const string KeyVSync = "GS_VSync_v1";
    private const string KeyFullscreen = "GS_Fullscreen_v1";
    private const string KeyDesktopInvertPitch = "GS_DesktopInvertPitch_v1";
    private const string KeyDesktopAutoFire = "GS_DesktopAutoFire_v1";

    public static event Action SettingsApplied;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStaticState()
    {
        SettingsApplied = null;
    }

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
            int fallback = Application.isMobilePlatform ? 0 : max;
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
        get
        {
            int fallback = Application.isMobilePlatform ? 60 : 120;
            return PlayerPrefs.GetInt(KeyTargetFps, fallback);
        }
        set
        {
            int clamped = NormalizeTargetFps(value);
            PlayerPrefs.SetInt(KeyTargetFps, clamped);
            PlayerPrefs.Save();
            ApplyGraphics();
        }
    }

    private static int NormalizeTargetFps(int value)
    {
        if (Application.isMobilePlatform) return value <= 35 ? 30 : 60;
        if (value <= 0) return 0; // Unlimited
        if (value <= 75) return 60;
        if (value <= 130) return 120;
        return 144;
    }

    public static bool VSyncEnabled
    {
        get => PlayerPrefs.GetInt(KeyVSync, 0) != 0;
        set
        {
            PlayerPrefs.SetInt(KeyVSync, value ? 1 : 0);
            PlayerPrefs.Save();
            ApplyGraphics();
        }
    }

    public static bool Fullscreen
    {
        get => PlayerPrefs.GetInt(KeyFullscreen, 1) != 0;
        set
        {
            PlayerPrefs.SetInt(KeyFullscreen, value ? 1 : 0);
            PlayerPrefs.Save();
            ApplyGraphics();
        }
    }

    public static bool DesktopInvertPitch
    {
        get => PlayerPrefs.GetInt(KeyDesktopInvertPitch, 0) != 0;
        set
        {
            PlayerPrefs.SetInt(KeyDesktopInvertPitch, value ? 1 : 0);
            PlayerPrefs.Save();
            SettingsApplied?.Invoke();
        }
    }

    public static bool DesktopAutoFire
    {
        get => PlayerPrefs.GetInt(KeyDesktopAutoFire, 0) != 0;
        set
        {
            PlayerPrefs.SetInt(KeyDesktopAutoFire, value ? 1 : 0);
            PlayerPrefs.Save();
            if (!MobileControlSettings.IsMobileInputActive)
            {
                Blaster.GlobalAutoFire = value;
                if (PlayerShipRegistry.ActiveTelemetry is ShipControl sc)
                {
                    sc.AutoFireEnabled = value;
                }
            }
            SettingsApplied?.Invoke();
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
        if (!MobileControlSettings.IsMobileInputActive)
        {
            Blaster.GlobalAutoFire = DesktopAutoFire;
        }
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
        QualitySettings.vSyncCount = VSyncEnabled ? 1 : 0;
        Application.targetFrameRate = VSyncEnabled ? -1 : (TargetFps <= 0 ? -1 : TargetFps);
        if (!Application.isMobilePlatform)
        {
            Screen.fullScreenMode = Fullscreen ? FullScreenMode.FullScreenWindow : FullScreenMode.Windowed;
            Screen.fullScreen = Fullscreen;
        }
    }

    public static void ResetDefaults()
    {
        MasterVolume = 0.85f;
        MusicVolume = 0.7f;
        SfxVolume = 0.9f;
        int maxQuality = Mathf.Max(0, QualitySettings.names.Length - 1);
        QualityIndex = Application.isMobilePlatform ? 0 : maxQuality;
        TargetFps = Application.isMobilePlatform ? 60 : 120;
        VSyncEnabled = false;
        Fullscreen = true;
        DefaultCameraIndex = 1;
        DesktopSensitivity = DefaultDesktopSens;
        DesktopInvertPitch = false;
        DesktopAutoFire = false;

        MobileControlSettings.Mode = MobileControlSettings.SteeringMode.Touch;
        MobileControlSettings.TouchSensitivity = MobileControlSettings.DefaultTouchSens;
        MobileControlSettings.GyroSensitivity = MobileControlSettings.DefaultGyroSens;
        MobileControlSettings.GyroDeadzone = 0.04f;
        MobileControlSettings.InvertPitch = false;
        MobileControlSettings.AutoFire = true;

        ApplyAll();
    }
}
