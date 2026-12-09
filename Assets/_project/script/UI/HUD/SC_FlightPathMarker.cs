using UnityEngine;
using TMPro;

/// <summary>
/// Flight Path Marker (Velocity Vector) - shows actual 3D trajectory vs ship bore.
/// </summary>
[DisallowMultipleComponent]
[AddComponentMenu("3D Space Shooter/UI/HUD/Flight Path Marker")]
public class SC_FlightPathMarker : MonoBehaviour
{
    [Header("References")]
    public RectTransform markerTransform;
    public TMP_FontAsset fontAsset;
    public Color textColor = Color.white;

    [Header("Settings")]
    public float maxOffset = 280f;
    public float pixelsPerDegree = 10f;
    public float smoothing = 12f;

    private Vector2 currentPosition = Vector2.zero;

    public void UpdateFlightPathMarker(ShipTelemetryData telemetry)
    {
        if (markerTransform == null) return;

        bool show = telemetry.speed > 8f && telemetry.velocity.sqrMagnitude > 0.25f;
        if (!show)
        {
            if (markerTransform.gameObject.activeSelf)
                markerTransform.gameObject.SetActive(false);
            return;
        }

        if (!markerTransform.gameObject.activeSelf)
            markerTransform.gameObject.SetActive(true);

        Vector3 velDir = telemetry.velocity.normalized;
        float fwdDot = Mathf.Max(0.15f, Vector3.Dot(velDir, telemetry.forward));
        float rightAngle = Mathf.Atan2(Vector3.Dot(velDir, telemetry.right), fwdDot) * Mathf.Rad2Deg;
        float upAngle = Mathf.Atan2(Vector3.Dot(velDir, telemetry.up), fwdDot) * Mathf.Rad2Deg;

        Vector2 targetPosition = Vector2.ClampMagnitude(new Vector2(rightAngle, upAngle) * pixelsPerDegree, maxOffset);
        currentPosition = Vector2.Lerp(currentPosition, targetPosition, Time.unscaledDeltaTime * smoothing);
        markerTransform.anchoredPosition = currentPosition;
    }

    public void SetColors(Color primary, Color secondary)
    {
        textColor = primary;
        if (markerTransform == null) return;
        var images = markerTransform.GetComponentsInChildren<UnityEngine.UI.Image>(true);
        foreach (var img in images)
        {
            if (img.color != Color.clear)
                img.color = primary;
        }
    }
}
