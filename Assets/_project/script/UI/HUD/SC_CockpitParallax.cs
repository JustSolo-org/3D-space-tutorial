using UnityEngine;

/// <summary>
/// Cockpit HUD Parallax - subtle HUD movement based on G-forces in FPV mode.
/// </summary>
[DisallowMultipleComponent]
[AddComponentMenu("3D Space Shooter/UI/HUD/Cockpit Parallax")]
public class SC_CockpitParallax : MonoBehaviour
{
    [Header("Settings")]
    public RectTransform hudContainer;
    public float maxParallaxOffset = 15f; // pixels
    public float smoothing = 5f;
    public bool affectEntireHUD = true;

    private RectTransform hudRoot;
    private Vector2 currentOffset = Vector2.zero;
    private Vector2 targetOffset = Vector2.zero;
    private bool isActive = false;

    private void Awake()
    {
        hudRoot = hudContainer != null ? hudContainer : (transform.Find("HUD_Root") as RectTransform);
    }

    public void SetActive(bool active)
    {
        isActive = active;
        if (!active)
        {
            targetOffset = Vector2.zero;
            currentOffset = Vector2.zero;
            if (hudRoot != null) hudRoot.anchoredPosition = Vector2.zero;
        }
    }

    public void UpdateParallax(ShipTelemetryData telemetry)
    {
        if (!isActive || hudRoot == null) return;

        // Calculate parallax based on G-forces
        // Pitch G -> vertical offset, Roll G -> horizontal offset
        float pitchG = telemetry.gLoad * Mathf.Sin(telemetry.pitch * Mathf.Deg2Rad);
        float rollG = telemetry.gLoad * Mathf.Sin(telemetry.roll * Mathf.Deg2Rad);

        targetOffset = new Vector2(rollG, pitchG) * maxParallaxOffset;
        targetOffset = Vector2.ClampMagnitude(targetOffset, maxParallaxOffset);

        currentOffset = Vector2.Lerp(currentOffset, targetOffset, Time.deltaTime * smoothing);
        hudRoot.anchoredPosition = currentOffset;
    }
}