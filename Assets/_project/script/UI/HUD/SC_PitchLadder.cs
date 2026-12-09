using UnityEngine;
using TMPro;

/// <summary>
/// Rolling pitch ladder with horizon line. Collimated vector text rendering.
/// </summary>
[DisallowMultipleComponent]
[AddComponentMenu("3D Space Shooter/UI/HUD/Pitch Ladder")]
public class SC_PitchLadder : MonoBehaviour
{
    [Header("References")]
    public RectTransform pitchLadderContainer;
    public RectTransform horizonLine;
    public TMP_FontAsset fontAsset;
    public Color textColor = Color.white;

    [Header("Settings")]
    public float degreesPerPixel = 4f; // 4 pixels per degree
    public int majorTickInterval = 30;
    public int minorTickInterval = 10;
    public float ladderWidth = 200f;
    public float majorTickWidth = 200f;
    public float minorTickWidth = 100f;

    private RectTransform rectTransform;
    private float currentRoll = 0f;

    private void Awake()
    {
        rectTransform = GetComponent<RectTransform>();
    }

    public void UpdatePitchLadder(ShipTelemetryData telemetry)
    {
        if (pitchLadderContainer == null) return;

        // Update roll rotation
        float targetRoll = -telemetry.roll; // Negative because UI rotates opposite
        currentRoll = Mathf.LerpAngle(currentRoll, targetRoll, Time.deltaTime * 10f);
        pitchLadderContainer.localRotation = Quaternion.Euler(0, 0, currentRoll);

        // Update pitch position (vertical offset)
        float pitchOffset = telemetry.pitch * degreesPerPixel;
        pitchLadderContainer.anchoredPosition = new Vector2(0, pitchOffset);

        // Horizon line stays level (counter-rotates)
        if (horizonLine != null)
        {
            horizonLine.localRotation = Quaternion.Euler(0, 0, -currentRoll);
        }
    }

    public void SetColors(Color primary, Color secondary)
    {
        textColor = primary;
        if (pitchLadderContainer != null)
        {
            foreach (var img in pitchLadderContainer.GetComponentsInChildren<UnityEngine.UI.Image>(true))
                img.color = new Color(primary.r, primary.g, primary.b, img.color.a > 0.01f ? img.color.a : 0.55f);
            foreach (var tmp in pitchLadderContainer.GetComponentsInChildren<TextMeshProUGUI>(true))
                tmp.color = new Color(primary.r, primary.g, primary.b, 0.75f);
        }
    }
}