using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Radar Warning Receiver (RWR) Threat Ring - real 360° directional missile/threat alert.
/// </summary>
[DisallowMultipleComponent]
[AddComponentMenu("3D Space Shooter/UI/HUD/RWR Threat Ring")]
public class SC_RWRThreatRing : MonoBehaviour
{
    [Header("References")]
    public Image ringBackground;
    public RectTransform threatContainer;
    public TextMeshProUGUI missileAlertText;
    public TMP_FontAsset fontAsset;
    public AudioClip rwrAlarmClip;

    [Header("Settings")]
    public float alertFlashRate = 8f;
    public float ringRadius = 115f;

    [Header("Colors")]
    public Color warningColor = Color.yellow;
    public Color criticalColor = Color.red;

    private struct ThreatMarkerEntry
    {
        public RectTransform Rect;
        public Image Img;
    }

    private bool missileAlertActive = false;
    private float flashTimer = 0f;
    private float alarmCooldown = 0f;
    private readonly List<ThreatMarkerEntry> _threatMarkers = new List<ThreatMarkerEntry>();
    private static Sprite _markerSprite;

    public void UpdateRWR(ShipTelemetryData telemetry)
    {
        var shipCtrl = PlayerShipRegistry.ActiveTelemetry as ShipControl;
        Transform playerTf = shipCtrl != null ? shipCtrl.transform : null;

        int incomingCount = 0;
        if (playerTf != null && threatContainer != null)
        {
            threatContainer.gameObject.SetActive(true);
            for (int i = 0; i < Missile.ActiveMissiles.Count; i++)
            {
                Missile m = Missile.ActiveMissiles[i];
                if (m == null || m.IsPlayerMissile) continue;
                bool isThreat = m.Target == playerTf || Vector3.Distance(m.transform.position, playerTf.position) < 550f;
                if (!isThreat) continue;

                Vector3 toMissile = (m.transform.position - playerTf.position).normalized;
                Vector2 dir2D = new Vector2(Vector3.Dot(toMissile, telemetry.right), Vector3.Dot(toMissile, telemetry.forward));
                if (dir2D.sqrMagnitude < 0.0001f) dir2D = Vector2.up;
                dir2D.Normalize();

                ThreatMarkerEntry marker = GetOrCreateMarker(incomingCount++);
                marker.Rect.gameObject.SetActive(true);
                marker.Rect.anchoredPosition = dir2D * ringRadius;
                marker.Rect.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(dir2D.y, dir2D.x) * Mathf.Rad2Deg - 90f);
                if (marker.Img != null) marker.Img.color = criticalColor;
            }
        }
        HideUnusedMarkers(incomingCount);

        bool incomingMissile = incomingCount > 0;
        if (ringBackground != null)
        {
            Color bgc = ringBackground.color;
            bgc.a = incomingMissile ? 0.55f : 0.06f;
            ringBackground.color = bgc;
        }
        if (incomingMissile && !missileAlertActive)
        {
            missileAlertActive = true;
            if (missileAlertText != null)
            {
                missileAlertText.text = "MISSILE ALERT";
                missileAlertText.color = criticalColor;
                missileAlertText.gameObject.SetActive(true);
            }
        }
        else if (!incomingMissile && missileAlertActive)
        {
            missileAlertActive = false;
            if (missileAlertText != null)
                missileAlertText.gameObject.SetActive(false);
        }

        if (missileAlertActive)
        {
            flashTimer += Time.unscaledDeltaTime;
            if (missileAlertText != null)
            {
                float alpha = (Mathf.Sin(flashTimer * alertFlashRate) + 1f) * 0.5f;
                missileAlertText.color = new Color(criticalColor.r, criticalColor.g, criticalColor.b, Mathf.Lerp(0.35f, 1f, alpha));
            }

            alarmCooldown -= Time.unscaledDeltaTime;
            if (alarmCooldown <= 0f && rwrAlarmClip != null && playerTf != null)
            {
                AudioPoolManager.Instance.Play(playerTf.position, rwrAlarmClip, 0.45f, 1f, 0f, 0f, false, 0f);
                alarmCooldown = 1.6f;
            }
        }
    }

    private ThreatMarkerEntry GetOrCreateMarker(int idx)
    {
        while (_threatMarkers.Count <= idx)
        {
            var go = new GameObject($"RWR_Threat_{_threatMarkers.Count}", typeof(RectTransform), typeof(Image));
            go.transform.SetParent(threatContainer, false);
            var rect = go.GetComponent<RectTransform>();
            rect.sizeDelta = new Vector2(14f, 14f);
            var img = go.GetComponent<Image>();
            img.sprite = GetMarkerSprite();
            img.raycastTarget = false;
            _threatMarkers.Add(new ThreatMarkerEntry { Rect = rect, Img = img });
        }
        return _threatMarkers[idx];
    }

    private void HideUnusedMarkers(int startIdx)
    {
        for (int i = startIdx; i < _threatMarkers.Count; i++)
        {
            RectTransform r = _threatMarkers[i].Rect;
            if (r != null && r.gameObject.activeSelf)
                r.gameObject.SetActive(false);
        }
    }

    private static Sprite GetMarkerSprite()
    {
        if (_markerSprite != null) return _markerSprite;
        const int sz = 16;
        Texture2D tex = new Texture2D(sz, sz, TextureFormat.RGBA32, false);
        for (int y = 0; y < sz; y++)
        {
            for (int x = 0; x < sz; x++)
            {
                float nx = Mathf.Abs((x / (float)(sz - 1)) * 2f - 1f);
                float ny = y / (float)(sz - 1);
                float a = ny >= nx ? 1f : 0f;
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
            }
        }
        tex.Apply();
        _markerSprite = Sprite.Create(tex, new Rect(0, 0, sz, sz), new Vector2(0.5f, 0.5f));
        return _markerSprite;
    }

    public void SetColors(Color warning, Color critical)
    {
        warningColor = warning;
        criticalColor = critical;
        if (missileAlertText != null) missileAlertText.color = critical;
    }
}
