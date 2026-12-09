using UnityEngine;
using TMPro;

/// <summary>
/// Vertical Telemetry Tapes (Left: Speed/Throttle/G, Right: Target Range/Hull/Shield).
/// </summary>
[DisallowMultipleComponent]
[AddComponentMenu("3D Space Shooter/UI/HUD/Telemetry Tapes")]
public class SC_TelemetryTapes : MonoBehaviour
{
    [Header("Configuration")]
    public bool isLeftTape = true;

    [Header("References")]
    public TMP_FontAsset fontAsset;
    public Color primaryColor = Color.white;
    public Color secondaryColor = Color.cyan;

    [Header("Tape Sections")]
    public RectTransform speedTape;
    public RectTransform throttleTape;
    public RectTransform gLoadTape;
    public RectTransform altitudeTape;
    public RectTransform hullTape;
    public RectTransform shieldTape;

    private TextMeshProUGUI speedValue, speedUnit;
    private TextMeshProUGUI throttleValue, throttleUnit;
    private TextMeshProUGUI gLoadValue, gLoadUnit;
    private TextMeshProUGUI altitudeValue, altitudeUnit;
    private TextMeshProUGUI hullValue, hullUnit;
    private TextMeshProUGUI shieldValue, shieldUnit;
    private TextMeshProUGUI[] _cachedTexts;

    private void Awake()
    {
        FindTextComponents();
        UpdateColors();
    }

    private void FindTextComponents()
    {
        _cachedTexts = GetComponentsInChildren<TextMeshProUGUI>(true);
        foreach (var txt in _cachedTexts)
        {
            switch (txt.name)
            {
                case "Value" when txt.transform.parent.name == "Speed_Tape": speedValue = txt; break;
                case "Unit" when txt.transform.parent.name == "Speed_Tape": speedUnit = txt; break;
                case "Value" when txt.transform.parent.name == "Throttle_Tape": throttleValue = txt; break;
                case "Unit" when txt.transform.parent.name == "Throttle_Tape": throttleUnit = txt; break;
                case "Value" when txt.transform.parent.name == "G_Load_Tape": gLoadValue = txt; break;
                case "Unit" when txt.transform.parent.name == "G_Load_Tape": gLoadUnit = txt; break;
                case "Value" when txt.transform.parent.name == "Altitude_Tape": altitudeValue = txt; break;
                case "Unit" when txt.transform.parent.name == "Altitude_Tape": altitudeUnit = txt; break;
                case "Value" when txt.transform.parent.name == "Hull_Shield_Tape": hullValue = txt; break;
                case "Unit" when txt.transform.parent.name == "Hull_Shield_Tape": hullUnit = txt; break;
                case "Value" when txt.transform.parent.name == "Shield_Tape": shieldValue = txt; break;
                case "Unit" when txt.transform.parent.name == "Shield_Tape": shieldUnit = txt; break;
            }
        }
    }

    public void UpdateLeftTape(ShipTelemetryData telemetry)
    {
        if (!isLeftTape) return;

        if (speedValue != null)
        {
            float speed = telemetry.speed;
            speedValue.text = speed >= 1000 ? $"{speed / 1000f:F1}K" : $"{speed:F0}";
            if (speedUnit != null) speedUnit.text = $"m/s  M{telemetry.mach:F1}";
        }

        if (throttleValue != null)
        {
            throttleValue.text = $"{(telemetry.throttle * 100f):F0}";
            if (throttleUnit != null) throttleUnit.text = telemetry.isBoosting ? "AB BOOST" : "% THR";
        }

        if (gLoadValue != null)
        {
            gLoadValue.text = $"{telemetry.gLoad:F1}";
            if (gLoadUnit != null) gLoadUnit.text = "G";
        }
    }

    public void UpdateRightTape(ShipTelemetryData telemetry)
    {
        if (isLeftTape) return;

        if (altitudeValue != null)
        {
            var shipCtrl = PlayerShipRegistry.ActiveTelemetry as ShipControl;
            if (telemetry.lockedTarget != null && shipCtrl != null)
            {
                float range = Vector3.Distance(shipCtrl.transform.position, telemetry.lockedTarget.position);
                altitudeValue.text = $"{range:F0}";
                if (altitudeUnit != null) altitudeUnit.text = $"m  CLS {telemetry.closureRate:+0;-0;0}";
            }
            else
            {
                float alt = shipCtrl != null ? shipCtrl.transform.position.y : 0f;
                altitudeValue.text = $"{alt:F0}";
                if (altitudeUnit != null) altitudeUnit.text = "m ALT";
            }
        }

        if (hullValue != null)
        {
            int hullPct = telemetry.maxHull > 0 ? Mathf.RoundToInt((float)telemetry.hull / telemetry.maxHull * 100f) : 0;
            hullValue.text = $"{hullPct}";
            if (hullUnit != null) hullUnit.text = "% HULL";
        }

        if (shieldValue != null)
        {
            int shieldPct = telemetry.maxShield > 0 ? Mathf.RoundToInt((float)telemetry.shield / telemetry.maxShield * 100f) : 0;
            shieldValue.text = $"{shieldPct}";
            if (shieldUnit != null) shieldUnit.text = shieldPct > 0 ? "% SHD" : "DOWN";
        }
    }

    private void UpdateColors()
    {
        Color p = primaryColor;
        Color s = secondaryColor;

        if (_cachedTexts == null) _cachedTexts = GetComponentsInChildren<TextMeshProUGUI>(true);
        foreach (var txt in _cachedTexts)
        {
            if (txt == null) continue;
            if (txt.name == "Label") txt.color = s;
            else if (txt.name == "Value") txt.color = p;
            else if (txt.name == "Unit") txt.color = s * 0.8f;
        }
    }

    public void SetColors(Color primary, Color secondary)
    {
        primaryColor = primary;
        secondaryColor = secondary;
        UpdateColors();
    }
}
