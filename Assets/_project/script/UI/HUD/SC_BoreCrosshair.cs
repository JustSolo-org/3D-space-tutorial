using UnityEngine;

/// <summary>
/// Bore Crosshair - projects the ship's true gun-bore convergence point onto the HUD
/// so it moves dynamically during turns and camera lag instead of staying glued to screen center.
/// </summary>
[DisallowMultipleComponent]
[AddComponentMenu("3D Space Shooter/UI/HUD/Bore Crosshair")]
public class SC_BoreCrosshair : MonoBehaviour
{
    [Header("References")]
    public RectTransform crosshairTransform;

    [Header("Settings")]
    public Color crosshairColor = Color.cyan;
    [SerializeField] private float _smoothSpeed = 28f;
    [SerializeField] private float _maxScreenOffset = 380f;

    private Camera _cachedCam;

    public void UpdateBoreCrosshair(ShipTelemetryData telemetry)
    {
        if (crosshairTransform == null) return;
        if (_cachedCam == null) _cachedCam = Camera.main;

        var shipCtrl = PlayerShipRegistry.ActiveTelemetry as ShipControl;
        if (shipCtrl == null || _cachedCam == null || crosshairTransform.parent is not RectTransform parentRect)
        {
            crosshairTransform.anchoredPosition = Vector2.zero;
            return;
        }

        Vector3 boreWorld = shipCtrl.PrimaryConvergencePoint;
        Vector3 sp = _cachedCam.WorldToScreenPoint(boreWorld);
        if (sp.z <= 0.1f)
        {
            crosshairTransform.anchoredPosition = Vector2.Lerp(crosshairTransform.anchoredPosition, Vector2.zero, _smoothSpeed * Time.unscaledDeltaTime);
            return;
        }

        Canvas parentCanvas = crosshairTransform.GetComponentInParent<Canvas>();
        Camera uiCam = (parentCanvas != null && parentCanvas.renderMode != RenderMode.ScreenSpaceOverlay) ? _cachedCam : null;

        if (RectTransformUtility.ScreenPointToLocalPointInRectangle(parentRect, sp, uiCam, out Vector2 localPt))
        {
            localPt = Vector2.ClampMagnitude(localPt, _maxScreenOffset);
            crosshairTransform.anchoredPosition = Vector2.Lerp(crosshairTransform.anchoredPosition, localPt, _smoothSpeed * Time.unscaledDeltaTime);
        }
    }

    public void SetColor(Color color)
    {
        crosshairColor = color;
        if (crosshairTransform != null)
        {
            var images = crosshairTransform.GetComponentsInChildren<UnityEngine.UI.Image>(true);
            foreach (var img in images)
            {
                if (img.color != Color.clear)
                    img.color = color;
            }
        }
    }
}