using UnityEngine;
using TMPro;

/// <summary>
/// Heading Compass - 360° scrolling tape with locked target caret and tactical alerts.
/// </summary>
[DisallowMultipleComponent]
[AddComponentMenu("3D Space Shooter/UI/HUD/Heading Compass")]
public class SC_HeadingCompass : MonoBehaviour
{
    [Header("References")]
    public RectTransform compassTape;
    public RectTransform targetCaret;
    public TextMeshProUGUI tacticalAlertText;
    public TMP_FontAsset fontAsset;

    [Header("Settings")]
    public float degreesPerPixel = 5.33f;
    public float smoothing = 15f;

    [Header("Colors")]
    public Color primaryColor = Color.white;
    public Color warningColor = Color.yellow;
    public Color criticalColor = Color.red;

    private float currentHeading = 0f;
    private float targetCaretPos = 0f;

    public void UpdateCompass(ShipTelemetryData telemetry)
    {
        if (compassTape == null) return;

        float targetHeading = telemetry.yaw;
        currentHeading = Mathf.LerpAngle(currentHeading, targetHeading, Time.unscaledDeltaTime * smoothing);

        float tapeOffset = -(Mathf.Repeat(currentHeading + 180f, 360f) - 180f) * degreesPerPixel;
        compassTape.anchoredPosition = new Vector2(tapeOffset, 0);

        var shipCtrl = PlayerShipRegistry.ActiveTelemetry as ShipControl;
        Transform shipTf = shipCtrl != null ? shipCtrl.transform : null;

        if (targetCaret != null && telemetry.lockedTarget != null && shipTf != null)
        {
            Vector3 toTarget = (telemetry.lockedTarget.position - shipTf.position).normalized;
            float bearing = Mathf.Atan2(Vector3.Dot(toTarget, telemetry.right), Vector3.Dot(toTarget, telemetry.forward)) * Mathf.Rad2Deg;
            targetCaretPos = Mathf.Lerp(targetCaretPos, bearing, Time.unscaledDeltaTime * 12f);

            float caretX = Mathf.Clamp(targetCaretPos * degreesPerPixel, -260f, 260f);
            targetCaret.anchoredPosition = new Vector2(caretX, 0);
            targetCaret.gameObject.SetActive(true);
        }
        else if (targetCaret != null)
        {
            targetCaret.gameObject.SetActive(false);
        }

        if (tacticalAlertText != null)
        {
            bool missileThreat = HasIncomingEnemyMissile(shipTf);
            if (telemetry.jammed)
            {
                tacticalAlertText.text = "WEAPONS OVERHEATED";
                tacticalAlertText.color = criticalColor;
                tacticalAlertText.gameObject.SetActive(true);
            }
            else if (missileThreat)
            {
                tacticalAlertText.text = "MISSILE ALERT";
                tacticalAlertText.color = criticalColor;
                tacticalAlertText.gameObject.SetActive(true);
            }
            else if (!string.IsNullOrEmpty(PlanetController.ActiveAtmosphericWarning))
            {
                tacticalAlertText.text = PlanetController.ActiveAtmosphericWarning;
                tacticalAlertText.color = warningColor;
                tacticalAlertText.gameObject.SetActive(true);
            }
            else if (telemetry.maxShield > 0 && telemetry.shield <= 0)
            {
                tacticalAlertText.text = "SHIELDS DOWN";
                tacticalAlertText.color = warningColor;
                tacticalAlertText.gameObject.SetActive(true);
            }
            else
            {
                tacticalAlertText.gameObject.SetActive(false);
            }
        }
    }

    private static bool HasIncomingEnemyMissile(Transform playerTf)
    {
        if (playerTf == null) return false;
        for (int i = 0; i < Missile.ActiveMissiles.Count; i++)
        {
            Missile m = Missile.ActiveMissiles[i];
            if (m != null && !m.IsPlayerMissile && (m.Target == playerTf || Vector3.Distance(m.transform.position, playerTf.position) < 450f))
            {
                return true;
            }
        }
        return false;
    }

    public void SetColors(Color primary, Color warning, Color critical)
    {
        primaryColor = primary;
        warningColor = warning;
        criticalColor = critical;

        if (tacticalAlertText != null) tacticalAlertText.color = critical;
        if (targetCaret != null)
        {
            var img = targetCaret.GetComponent<UnityEngine.UI.Image>();
            if (img) img.color = warning;
        }
    }
}
