using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Targeting Suite - AC8 style projected bracket, distance/closure readout, and inner-ring off-axis bogey chevrons.
/// </summary>
[DisallowMultipleComponent]
[AddComponentMenu("3D Space Shooter/UI/HUD/Targeting Suite")]
public class SC_TargetingSuite : MonoBehaviour
{
    [Header("References")]
    public RectTransform targetBracket;
    public TextMeshProUGUI targetNameText;
    public TextMeshProUGUI targetDistanceText;
    public RectTransform bogeyContainer;
    public TMP_FontAsset fontAsset;

    [Header("Settings")]
    public float bracketRotationSpeed = 45f;
    public float chevronRingRadius = 175f;
    public int maxBogeyChevrons = 8;

    [Header("Colors")]
    public Color primaryColor = Color.white;
    public Color secondaryColor = Color.cyan;
    public Color friendlyColor = Color.green;
    public Color hostileColor = Color.red;

    private struct ChevronEntry
    {
        public RectTransform Rect;
        public Image Img;
    }

    private float bracketRotation = 0f;
    private Camera _cachedCam;
    private Image[] _bracketImages;
    private readonly List<ChevronEntry> _chevronPool = new List<ChevronEntry>();
    private static Sprite _chevronSprite;

    private void OnDisable()
    {
        // Clear chevron pool to prevent accumulation across missions/ship swaps
        for (int i = 0; i < _chevronPool.Count; i++)
        {
            if (_chevronPool[i].Rect != null) Destroy(_chevronPool[i].Rect.gameObject);
        }
        _chevronPool.Clear();
    }

    public void UpdateTargeting(ShipTelemetryData telemetry)
    {
        if (targetBracket == null) return;
        if (_cachedCam == null) _cachedCam = Camera.main;

        var shipCtrl = PlayerShipRegistry.ActiveTelemetry as ShipControl;
        Vector3 shipPos = shipCtrl != null ? shipCtrl.transform.position : Vector3.zero;
        Transform vipTarget = MissionManager.Instance != null ? MissionManager.Instance.ActiveVipTarget : null;
        bool hasHostileTarget = telemetry.lockedTarget != null && telemetry.lockedTarget.gameObject.activeInHierarchy;
        bool hasVipFallback = !hasHostileTarget && vipTarget != null && vipTarget.gameObject.activeInHierarchy;
        Transform activeDisplayTarget = hasHostileTarget ? telemetry.lockedTarget : (hasVipFallback ? vipTarget : null);
        bool hasTarget = activeDisplayTarget != null;

        bracketRotation += bracketRotationSpeed * Time.unscaledDeltaTime;
        targetBracket.localRotation = Quaternion.Euler(0, 0, bracketRotation);

        if (hasTarget)
        {
            bool friendly = hasVipFallback || IsFriendly(activeDisplayTarget);
            targetBracket.gameObject.SetActive(true);

            // Project target bracket onto screen space (clamped within safe HUD radius if off-screen)
            if (_cachedCam != null && targetBracket.parent is RectTransform parentRect)
            {
                Vector3 sp = _cachedCam.WorldToScreenPoint(activeDisplayTarget.position);
                bool inFront = sp.z > 0.1f;
                Vector2 localPt;
                if (inFront)
                {
                    RectTransformUtility.ScreenPointToLocalPointInRectangle(parentRect, sp, null, out localPt);
                }
                else
                {
                    RectTransformUtility.ScreenPointToLocalPointInRectangle(parentRect, sp, null, out localPt);
                    localPt = -localPt;
                }
                localPt = Vector2.ClampMagnitude(localPt, 420f);
                targetBracket.anchoredPosition = localPt;

                if (targetNameText != null && targetNameText.transform.parent is RectTransform infoRect && infoRect != targetBracket)
                {
                    infoRect.gameObject.SetActive(true);
                    infoRect.anchoredPosition = localPt + new Vector2(0f, -82f);
                }
            }

            if (targetNameText != null)
            {
                string prefix = hasVipFallback && MissionManager.Instance != null && !string.IsNullOrEmpty(MissionManager.Instance.ActiveVipRoleLabel)
                    ? $"[{MissionManager.Instance.ActiveVipRoleLabel}] "
                    : string.Empty;
                targetNameText.text = prefix + activeDisplayTarget.name.ToUpper();
                targetNameText.color = friendly ? friendlyColor : hostileColor;
            }

            if (targetDistanceText != null)
            {
                float dist = Vector3.Distance(shipPos, activeDisplayTarget.position);
                string cls = telemetry.closureRate >= 0f ? $"+{telemetry.closureRate:F0}" : $"{telemetry.closureRate:F0}";
                targetDistanceText.text = hasHostileTarget ? $"{dist:F0}m  CLS {cls}" : $"{dist:F0}m  VIP";
                targetDistanceText.color = friendly ? friendlyColor : secondaryColor;
            }

            if (_bracketImages == null)
            {
                _bracketImages = targetBracket.GetComponentsInChildren<Image>(true);
            }
            Color bracketCol = friendly ? friendlyColor : hostileColor;
            for (int i = 0; i < _bracketImages.Length; i++)
            {
                if (_bracketImages[i] != null) _bracketImages[i].color = bracketCol;
            }
        }
        else
        {
            targetBracket.gameObject.SetActive(false);
            if (targetNameText != null && targetNameText.transform.parent is RectTransform infoRect && infoRect != targetBracket)
                infoRect.gameObject.SetActive(false);
            if (targetNameText != null) targetNameText.text = string.Empty;
            if (targetDistanceText != null) targetDistanceText.text = string.Empty;
        }

        UpdateBogeyChevrons(telemetry, shipCtrl, shipPos);
    }

    private void UpdateBogeyChevrons(ShipTelemetryData telemetry, ShipControl shipCtrl, Vector3 shipPos)
    {
        if (bogeyContainer == null) return;
        int used = AppendVipChevron(shipPos, telemetry, 0);
        RadarScreen radar = shipCtrl != null ? shipCtrl.RadarScreen : null;
        if (radar == null || radar.TargetsInRangeList == null)
        {
            HideUnusedChevrons(used);
            return;
        }

        bogeyContainer.gameObject.SetActive(true);
        IReadOnlyList<Transform> targets = radar.TargetsInRangeList;

        for (int i = 0; i < targets.Count && used < maxBogeyChevrons; i++)
        {
            Transform t = targets[i];
            if (t == null || !t.gameObject.activeInHierarchy) continue;

            Vector3 dir = (t.position - shipPos).normalized;
            float angleToNose = Vector3.Angle(telemetry.forward, dir);
            if (angleToNose < 12f) continue; // Only show off-axis targets around the inner ring

            float rx = Vector3.Dot(dir, telemetry.right);
            float ry = Vector3.Dot(dir, telemetry.up);
            Vector2 planar = new Vector2(rx, ry);
            if (planar.sqrMagnitude < 0.0001f) planar = Vector2.up;
            planar.Normalize();

            ChevronEntry chev = GetOrCreateChevron(used++);
            chev.Rect.gameObject.SetActive(true);
            chev.Rect.anchoredPosition = planar * chevronRingRadius;
            float rotDeg = Mathf.Atan2(planar.y, planar.x) * Mathf.Rad2Deg - 90f;
            chev.Rect.localRotation = Quaternion.Euler(0f, 0f, rotDeg);

            if (chev.Img != null)
            {
                bool isLocked = t == telemetry.lockedTarget;
                chev.Img.color = IsFriendly(t) ? friendlyColor : (isLocked ? secondaryColor : hostileColor);
            }
        }

        HideUnusedChevrons(used);
    }

    private int AppendVipChevron(Vector3 shipPos, ShipTelemetryData telemetry, int used)
    {
        Transform vip = MissionManager.Instance != null ? MissionManager.Instance.ActiveVipTarget : null;
        if (vip == null || !vip.gameObject.activeInHierarchy || bogeyContainer == null || used >= maxBogeyChevrons)
            return used;

        Vector3 dir = (vip.position - shipPos).normalized;
        float angleToNose = Vector3.Angle(telemetry.forward, dir);
        if (angleToNose < 10f) return used;

        float rx = Vector3.Dot(dir, telemetry.right);
        float ry = Vector3.Dot(dir, telemetry.up);
        Vector2 planar = new Vector2(rx, ry);
        if (planar.sqrMagnitude < 0.0001f) planar = Vector2.up;
        planar.Normalize();

        bogeyContainer.gameObject.SetActive(true);
        ChevronEntry chev = GetOrCreateChevron(used++);
        chev.Rect.gameObject.SetActive(true);
        chev.Rect.anchoredPosition = planar * (chevronRingRadius + 16f);
        float rotDeg = Mathf.Atan2(planar.y, planar.x) * Mathf.Rad2Deg - 90f;
        chev.Rect.localRotation = Quaternion.Euler(0f, 0f, rotDeg);
        if (chev.Img != null) chev.Img.color = friendlyColor;
        return used;
    }

    private ChevronEntry GetOrCreateChevron(int index)
    {
        while (_chevronPool.Count <= index)
        {
            var go = new GameObject($"BogeyChevron_{_chevronPool.Count}", typeof(RectTransform), typeof(Image));
            go.transform.SetParent(bogeyContainer, false);
            var rect = go.GetComponent<RectTransform>();
            rect.sizeDelta = new Vector2(18f, 18f);
            var img = go.GetComponent<Image>();
            img.sprite = GetChevronSprite();
            img.raycastTarget = false;
            _chevronPool.Add(new ChevronEntry { Rect = rect, Img = img });
        }
        return _chevronPool[index];
    }

    private void HideUnusedChevrons(int startIdx)
    {
        for (int i = startIdx; i < _chevronPool.Count; i++)
        {
            RectTransform r = _chevronPool[i].Rect;
            if (r != null && r.gameObject.activeSelf)
                r.gameObject.SetActive(false);
        }
    }

    private static Sprite GetChevronSprite()
    {
        if (_chevronSprite != null) return _chevronSprite;
        const int sz = 32;
        Texture2D tex = new Texture2D(sz, sz, TextureFormat.RGBA32, false);
        for (int y = 0; y < sz; y++)
        {
            for (int x = 0; x < sz; x++)
            {
                float nx = (x / (float)(sz - 1)) * 2f - 1f;
                float ny = (y / (float)(sz - 1)) * 2f - 1f;
                // Crisp V chevron pointing up (+Y)
                float dist = Mathf.Abs(ny - (0.65f - Mathf.Abs(nx) * 1.15f));
                float a = (ny > -0.6f && Mathf.Abs(nx) < 0.85f && dist < 0.22f) ? 1f : 0f;
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
            }
        }
        tex.Apply();
        _chevronSprite = Sprite.Create(tex, new Rect(0, 0, sz, sz), new Vector2(0.5f, 0.5f));
        return _chevronSprite;
    }

    private bool IsFriendly(Transform target)
    {
        if (target == null) return false;
        if (MissionManager.Instance != null && MissionManager.Instance.ActiveVipTarget == target) return true;
        if (target.GetComponentInParent<SpaceStationController>() != null || target.GetComponentInParent<EscortShipController>() != null)
            return true;
        int playerLayer = LayerMask.NameToLayer("Player");
        int shieldLayer = LayerMask.NameToLayer("PlayerShield");
        return target.gameObject.layer == playerLayer || target.gameObject.layer == shieldLayer;
    }

    public void SetColors(Color primary, Color secondary, Color friendly, Color hostile)
    {
        primaryColor = primary;
        secondaryColor = secondary;
        friendlyColor = friendly;
        hostileColor = hostile;

        if (targetBracket != null)
        {
            var images = targetBracket.GetComponentsInChildren<Image>(true);
            foreach (var img in images)
            {
                if (img.color != Color.clear)
                    img.color = primary;
            }
        }
    }
}
