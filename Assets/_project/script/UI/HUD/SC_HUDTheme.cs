using TMPro;
using UnityEngine;

/// <summary>
/// ScriptableObject for HUD color themes (Battlefield 6 style presets).
/// </summary>
[CreateAssetMenu(fileName = "HUDTheme", menuName = "3D Space Shooter/HUD Theme", order = 100)]
public class SC_HUDTheme : ScriptableObject
{
    [Header("Primary Colors")]
    public Color PrimaryColor = new Color(1f, 0.85f, 0.2f, 1f);    // Amber
    public Color SecondaryColor = new Color(1f, 0.7f, 0.1f, 1f);
    public Color WarningColor = new Color(1f, 0.3f, 0.1f, 1f);
    public Color CriticalColor = new Color(1f, 0.1f, 0.1f, 1f);
    public Color BackgroundColor = new Color(0f, 0f, 0f, 0.3f);

    [Header("Typography")]
    public TMP_FontAsset FontAsset;

    [Header("VFX Colors")]
    public Color FriendlyColor = new Color(0.2f, 1f, 0.3f, 1f);
    public Color HostileColor = new Color(1f, 0.2f, 0.2f, 1f);
    public Color NeutralColor = new Color(0.8f, 0.8f, 0.8f, 1f);
    public Color LockedColor = new Color(1f, 0.9f, 0.1f, 1f);
    public Color MissileAlertColor = new Color(1f, 0.1f, 0.1f, 1f);

    public static SC_HUDTheme Default => CreateDefault();

    private static SC_HUDTheme CreateDefault()
    {
        var theme = CreateInstance<SC_HUDTheme>();
        theme.name = "Default_HUDTheme";
        return theme;
    }
}