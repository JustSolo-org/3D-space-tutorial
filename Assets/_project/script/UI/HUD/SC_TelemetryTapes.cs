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

    // Cached display keys to avoid per-frame TMP string allocations when values are unchanged
    private int _lastSpeedKey = int.MinValue;
    private bool _lastSpeedK;
    private int _lastMachTenths = int.MinValue;
    private int _lastThrottlePct = int.MinValue;
    private int _lastBoostingState = -1;
    private int _lastGTenths = int.MinValue;
    private int _lastAltOrRange = int.MinValue;
    private int _lastAltMode = -1;
    private int _lastClosure = int.MinValue;
    private int _lastHullPct = int.MinValue;
    private int _lastShieldPct = int.MinValue;
    private int _lastShieldDownState = -1;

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
            bool isK = speed >= 1000f;
            int speedKey = isK ? Mathf.RoundToInt((speed / 1000f) * 10f) : Mathf.RoundToInt(speed);
            if (speedKey != _lastSpeedKey || isK != _lastSpeedK)
            {
                _lastSpeedKey = speedKey;
                _lastSpeedK = isK;
                speedValue.text = isK ? $"{speed / 1000f:F1}K" : $"{speed:F0}";
            }

            int machTenths = Mathf.RoundToInt(telemetry.mach * 10f);
            if (speedUnit != null && machTenths != _lastMachTenths)
            {
                _lastMachTenths = machTenths;
                speedUnit.text = $"m/s  M{telemetry.mach:F1}";
            }
        }

        if (throttleValue != null)
        {
            int throttlePct = Mathf.RoundToInt(telemetry.throttle * 100f);
            if (throttlePct != _lastThrottlePct)
            {
                _lastThrottlePct = throttlePct;
                throttleValue.text = $"{throttlePct}";
            }

            int boostState = telemetry.isBoosting ? 1 : 0;
            if (throttleUnit != null && boostState != _lastBoostingState)
            {
                _lastBoostingState = boostState;
                throttleUnit.text = telemetry.isBoosting ? "AB BOOST" : "% THR";
            }
        }

        if (gLoadValue != null)
        {
            int gTenths = Mathf.RoundToInt(telemetry.gLoad * 10f);
            if (gTenths != _lastGTenths)
            {
                _lastGTenths = gTenths;
                gLoadValue.text = $"{telemetry.gLoad:F1}";
            }
            if (gLoadUnit != null && _lastGTenths != int.MinValue && gLoadUnit.text != "G") gLoadUnit.text = "G";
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
                int rangeRounded = Mathf.RoundToInt(range);
                if (rangeRounded != _lastAltOrRange || _lastAltMode != 1)
                {
                    _lastAltOrRange = rangeRounded;
                    altitudeValue.text = $"{range:F0}";
                }

                int closureRounded = Mathf.RoundToInt(telemetry.closureRate);
                if (altitudeUnit != null && (closureRounded != _lastClosure || _lastAltMode != 1))
                {
                    _lastClosure = closureRounded;
                    altitudeUnit.text = $"m  CLS {telemetry.closureRate:+0;-0;0}";
                }
                _lastAltMode = 1;
            }
            else
            {
                float alt = shipCtrl != null ? shipCtrl.transform.position.y : 0f;
                int altRounded = Mathf.RoundToInt(alt);
                if (altRounded != _lastAltOrRange || _lastAltMode != 0)
                {
                    _lastAltOrRange = altRounded;
                    altitudeValue.text = $"{alt:F0}";
                }
                if (altitudeUnit != null && _lastAltMode != 0)
                {
                    altitudeUnit.text = "m ALT";
                }
                _lastAltMode = 0;
            }
        }

        if (hullValue != null)
        {
            int hullPct = telemetry.maxHull > 0 ? Mathf.RoundToInt((float)telemetry.hull / telemetry.maxHull * 100f) : 0;
            if (hullPct != _lastHullPct)
            {
                _lastHullPct = hullPct;
                hullValue.text = $"{hullPct}";
                if (hullUnit != null) hullUnit.text = "% HULL";
            }
        }

        if (shieldValue != null)
        {
            int shieldPct = telemetry.maxShield > 0 ? Mathf.RoundToInt((float)telemetry.shield / telemetry.maxShield * 100f) : 0;
            if (shieldPct != _lastShieldPct)
            {
                _lastShieldPct = shieldPct;
                shieldValue.text = $"{shieldPct}";
            }
            int downState = shieldPct > 0 ? 1 : 0;
            if (shieldUnit != null && downState != _lastShieldDownState)
            {
                _lastShieldDownState = downState;
                shieldUnit.text = shieldPct > 0 ? "% SHD" : "DOWN";
            }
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
