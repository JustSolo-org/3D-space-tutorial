using UnityEngine;
using TMPro;

/// <summary>
/// Gun Lead Pipper - projects ballistic intercept + missile seeker lock state onto the HUD.
/// </summary>
[DisallowMultipleComponent]
[AddComponentMenu("3D Space Shooter/UI/HUD/Gun Lead Pipper")]
public class SC_GunLeadPipper : MonoBehaviour
{
    [Header("References")]
    public RectTransform pipperTransform;
    public RectTransform diamondTransform;
    public RectTransform lockBoxTransform;
    public TextMeshProUGUI lockStatusText;
    public TMP_FontAsset fontAsset;

    [Header("Settings")]
    public float maxPipperOffset = 260f;
    public float lockBoxStartSize = 110f;
    public float lockBoxEndSize = 36f;
    public float diamondRotationSpeed = 90f;

    [Header("Colors")]
    public Color primaryColor = Color.white;
    public Color warningColor = Color.yellow;
    public Color criticalColor = Color.red;

    private float diamondRotation = 0f;
    private Camera _cachedCam;
    private Canvas _cachedParentCanvas;
    private Transform _cachedTargetTf;
    private Rigidbody _cachedTargetRb;

    public void UpdateLeadPipper(ShipTelemetryData telemetry)
    {
        if (pipperTransform == null) return;
        if (_cachedCam == null) _cachedCam = Camera.main;

        bool hasValidTarget = telemetry.lockedTarget != null && telemetry.lockedTarget.gameObject.activeInHierarchy;

        if (!hasValidTarget)
        {
            if (pipperTransform.gameObject.activeSelf)
                pipperTransform.gameObject.SetActive(false);
            return;
        }

        if (!pipperTransform.gameObject.activeSelf)
            pipperTransform.gameObject.SetActive(true);

        diamondRotation += diamondRotationSpeed * Time.unscaledDeltaTime;
        if (diamondTransform != null)
            diamondTransform.localRotation = Quaternion.Euler(0, 0, diamondRotation);

        if (hasValidTarget)
        {
            var shipCtrl = PlayerShipRegistry.ActiveTelemetry as ShipControl;
            Vector3 shipPos = shipCtrl != null ? shipCtrl.transform.position : Vector3.zero;
            float projSpeed = shipCtrl != null ? shipCtrl.PrimaryProjectileSpeed : 200f;
            if (_cachedTargetTf != telemetry.lockedTarget)
            {
                _cachedTargetTf = telemetry.lockedTarget;
                _cachedTargetRb = _cachedTargetTf != null ? _cachedTargetTf.GetComponent<Rigidbody>() : null;
            }
            Vector3 targetVel = _cachedTargetRb != null ? _cachedTargetRb.linearVelocity : Vector3.zero;

            Vector3 interceptPos = telemetry.lockedTarget.position;
            TargetIndicator.TryCalculateInterceptPosition(
                shipPos, telemetry.velocity, telemetry.lockedTarget.position, targetVel, projSpeed, out interceptPos);

            Vector2 targetPos = Vector2.zero;
            if (_cachedCam != null && pipperTransform.parent is RectTransform parentRect)
            {
                Vector3 sp = _cachedCam.WorldToScreenPoint(interceptPos);
                if (sp.z > 0.1f)
                {
                    if (_cachedParentCanvas == null) _cachedParentCanvas = pipperTransform.GetComponentInParent<Canvas>();
                    Camera uiCam = (_cachedParentCanvas != null && _cachedParentCanvas.renderMode != RenderMode.ScreenSpaceOverlay) ? _cachedCam : null;
                    RectTransformUtility.ScreenPointToLocalPointInRectangle(parentRect, sp, uiCam, out targetPos);
                    targetPos = Vector2.ClampMagnitude(targetPos, maxPipperOffset);
                }
            }

            pipperTransform.anchoredPosition = Vector2.Lerp(pipperTransform.anchoredPosition, targetPos, Time.unscaledDeltaTime * 18f);

            float lockProgress = 0f;
            bool isLocked = false;
            if (shipCtrl != null && shipCtrl.RadarScreen != null)
            {
                lockProgress = shipCtrl.RadarScreen.LockProgress;
                isLocked = shipCtrl.RadarScreen.IsLocked;
            }
            else
            {
                lockProgress = 1f;
                isLocked = true;
            }

            if (lockBoxTransform != null)
            {
                float size = Mathf.Lerp(lockBoxStartSize, lockBoxEndSize, lockProgress);
                lockBoxTransform.sizeDelta = new Vector2(size, size);
            }

            if (lockStatusText != null)
            {
                if (isLocked)
                {
                    lockStatusText.text = "SHOOT";
                    lockStatusText.color = criticalColor;
                }
                else if (lockProgress > 0.05f)
                {
                    lockStatusText.text = "LOCKING";
                    lockStatusText.color = Color.Lerp(warningColor, criticalColor, lockProgress);
                }
                else
                {
                    lockStatusText.text = "TRACK";
                    lockStatusText.color = primaryColor;
                }
            }
        }
        else
        {
            pipperTransform.anchoredPosition = Vector2.Lerp(pipperTransform.anchoredPosition, Vector2.zero, Time.unscaledDeltaTime * 10f);
            if (lockBoxTransform != null)
                lockBoxTransform.sizeDelta = new Vector2(lockBoxStartSize, lockBoxStartSize);
            if (lockStatusText != null)
                lockStatusText.text = string.Empty;
        }
    }

    public void SetColors(Color primary, Color warning, Color critical)
    {
        primaryColor = primary;
        warningColor = warning;
        criticalColor = critical;

        if (pipperTransform == null) return;
        var images = pipperTransform.GetComponentsInChildren<UnityEngine.UI.Image>(true);
        foreach (var img in images)
        {
            if (img.color != Color.clear)
                img.color = primary;
        }
    }
}
