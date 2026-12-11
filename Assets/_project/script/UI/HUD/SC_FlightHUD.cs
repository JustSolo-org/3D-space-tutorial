using System.Linq;
using UnityEngine;
using TMPro;

/// <summary>
/// Master Flight HUD Controller - binds to PlayerShipRegistry telemetry and drives all HUD components.
/// </summary>
[DisallowMultipleComponent]
[AddComponentMenu("3D Space Shooter/UI/Flight HUD")]
public class SC_FlightHUD : MonoBehaviour
{
    #region Component References (Auto-bound by HUDLayoutBuilder)

    [Header("Center Suite")]
    public SC_PitchLadder pitchLadder;
    public SC_FlightPathMarker flightPathMarker;
    public SC_GunLeadPipper gunLeadPipper;
    public SC_BoreCrosshair boreCrosshair;

    [Header("Telemetry Tapes")]
    public SC_TelemetryTapes leftTape;
    public SC_TelemetryTapes rightTape;

    [Header("Navigation & Targeting")]
    public SC_HeadingCompass headingCompass;
    public SC_TargetingSuite targetingSuite;
    public SC_RWRThreatRing rwrThreatRing;

    [Header("Cockpit")]
    public SC_CockpitParallax cockpitParallax;

    #endregion

    #region Theme

    [Header("Theme")]
    public SC_HUDTheme currentTheme;
    public bool useThemeColors = true;

    #endregion

    #region State

    public static bool HasActiveInstance { get; private set; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStaticState()
    {
        HasActiveInstance = false;
    }

    private IShipTelemetry telemetrySource;
    private ShipTelemetryData currentTelemetry;
    private bool isCockpitMode = false;

    #endregion

    #region Unity Lifecycle

    private void Awake()
    {
        HasActiveInstance = true;
        // Subscribe to ship registry
        PlayerShipRegistry.OnShipSwapped += OnShipSwapped;

        // Bind to current active ship
        if (PlayerShipRegistry.ActiveTelemetry != null)
        {
            BindTelemetry(PlayerShipRegistry.ActiveTelemetry);
        }

        // Apply theme if assigned
        if (currentTheme != null)
            ApplyTheme(currentTheme);

        if (pitchLadder != null)
            pitchLadder.gameObject.SetActive(false);
    }

    private void OnDestroy()
    {
        HasActiveInstance = false;
        PlayerShipRegistry.OnShipSwapped -= OnShipSwapped;
        UnbindTelemetry();
    }

    private void LateUpdate()
    {
        if (hudVisibilityRoot == null)
        {
            Transform r = transform.Find("HUD_Root");
            if (r != null) hudVisibilityRoot = r.gameObject;
        }

        bool hideHud = GameManager.Instance != null &&
                       (GameManager.Instance.IsInStartMenu || GameManager.Instance.IsPaused || GameManager.Instance.IsMissionEnded);
        if (hudVisibilityRoot != null && hudVisibilityRoot.activeSelf == hideHud)
        {
            hudVisibilityRoot.SetActive(!hideHud);
        }

        if (hideHud || telemetrySource == null) return;

        bool camCockpit = CameraManager.Instance != null && CameraManager.Instance.IsCockpitCameraActive;
        if (camCockpit != isCockpitMode)
        {
            SetCockpitMode(camCockpit);
        }

        UpdateAllComponents();
    }

    private GameObject hudVisibilityRoot;

    #endregion

    #region Telemetry Binding

    private void OnShipSwapped()
    {
        UnbindTelemetry();

        if (PlayerShipRegistry.ActiveTelemetry != null)
        {
            BindTelemetry(PlayerShipRegistry.ActiveTelemetry);
        }
    }

    private void BindTelemetry(IShipTelemetry source)
    {
        telemetrySource = source;
        if (telemetrySource != null)
        {
            telemetrySource.OnTelemetryUpdate += OnTelemetryUpdate;
        }
    }

    private void UnbindTelemetry()
    {
        if (telemetrySource != null)
        {
            telemetrySource.OnTelemetryUpdate -= OnTelemetryUpdate;
            telemetrySource = null;
        }
    }

    private void OnTelemetryUpdate(ShipTelemetryData data)
    {
        currentTelemetry = data;
    }

    #endregion

    #region Component Updates

    private void UpdateAllComponents()
    {
        if (currentTelemetry.Equals(default(ShipTelemetryData))) return;

        // Center Suite (pitch ladder disabled for 6-DOF space combat)
        flightPathMarker?.UpdateFlightPathMarker(currentTelemetry);
        gunLeadPipper?.UpdateLeadPipper(currentTelemetry);
        boreCrosshair?.UpdateBoreCrosshair(currentTelemetry);

        // Telemetry Tapes
        leftTape?.UpdateLeftTape(currentTelemetry);
        rightTape?.UpdateRightTape(currentTelemetry);

        // Navigation & Targeting
        headingCompass?.UpdateCompass(currentTelemetry);
        targetingSuite?.UpdateTargeting(currentTelemetry);
        rwrThreatRing?.UpdateRWR(currentTelemetry);

        // Cockpit
        if (isCockpitMode)
            cockpitParallax?.UpdateParallax(currentTelemetry);
    }

    public void SetCockpitMode(bool enabled)
    {
        isCockpitMode = enabled;
        cockpitParallax?.SetActive(enabled);
    }

    #endregion

    #region Theme

    public void ApplyTheme(SC_HUDTheme theme)
    {
        if (theme == null) return;

        currentTheme = theme;

        Color primary = theme.PrimaryColor;
        Color secondary = theme.SecondaryColor;

        pitchLadder?.SetColors(primary, secondary);
        flightPathMarker?.SetColors(primary, secondary);
        gunLeadPipper?.SetColors(primary, theme.WarningColor, theme.CriticalColor);
        boreCrosshair?.SetColor(secondary);
        leftTape?.SetColors(primary, secondary);
        rightTape?.SetColors(primary, secondary);
        headingCompass?.SetColors(primary, theme.WarningColor, theme.CriticalColor);
        targetingSuite?.SetColors(primary, secondary, theme.FriendlyColor, theme.HostileColor);
        rwrThreatRing?.SetColors(theme.WarningColor, theme.CriticalColor);
    }

    #endregion

    #region Editor

#if UNITY_EDITOR
    private void Reset()
    {
        // Auto-find components in children
        pitchLadder = GetComponentInChildren<SC_PitchLadder>(true);
        flightPathMarker = GetComponentInChildren<SC_FlightPathMarker>(true);
        gunLeadPipper = GetComponentInChildren<SC_GunLeadPipper>(true);
        boreCrosshair = GetComponentInChildren<SC_BoreCrosshair>(true);
        leftTape = GetComponentsInChildren<SC_TelemetryTapes>(true).FirstOrDefault(t => t.isLeftTape);
        rightTape = GetComponentsInChildren<SC_TelemetryTapes>(true).FirstOrDefault(t => !t.isLeftTape);
        headingCompass = GetComponentInChildren<SC_HeadingCompass>(true);
        targetingSuite = GetComponentInChildren<SC_TargetingSuite>(true);
        rwrThreatRing = GetComponentInChildren<SC_RWRThreatRing>(true);
        cockpitParallax = GetComponentInChildren<SC_CockpitParallax>(true);
    }
#endif

    #endregion
}