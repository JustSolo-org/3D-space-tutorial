using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Pooled corner HUD radar displayed in Third-Person POV (and in Cockpit FPV when Mobile Mode is active).
/// </summary>
public class RadarHUDUI : MonoBehaviour
{
    [SerializeField] private float _radarSize = 210f;
    [SerializeField] private Vector2 _cornerOffset = new Vector2(-28f, -28f);
    [SerializeField] private bool _showInCockpit;
    [SerializeField] private Color _backgroundColor = new Color(0.03f, 0.09f, 0.14f, 0.72f);
    [SerializeField] private Color _ringColor = new Color(0.28f, 0.85f, 1f, 0.42f);
    [SerializeField] private Color _blipColor = new Color(1f, 0.25f, 0.2f, 0.95f);
    [SerializeField] private Color _lockingBlipColor = new Color(1f, 0.72f, 0.12f, 1f);
    [SerializeField] private Color _lockedBlipColor = new Color(1f, 0.1f, 0.1f, 1f);

    private struct BlipVisual
    {
        public RectTransform Root;
        public Image Dot;
        public RectTransform Stem;
        public Image StemImage;
    }

    private RectTransform _panelRoot;
    private RectTransform _blipsContainer;
    private TMP_Text _rangeLabel;
    private RadarScreen _radarScreen;
    private RadarScreen _cachedRadarScreen;
    private readonly List<BlipVisual> _blipPool = new List<BlipVisual>();
    private int _lastRangeRounded = -1;
    private int _lastActiveBlipCount = -1;

    private static Sprite _discSprite;
    private static Sprite _ringSprite;
    private static Sprite _solidSprite;

    public void Initialize(Transform playerTransform = null)
    {
        EnsureVisuals();
        ResolveRadarScreen(playerTransform);
    }

    private void Awake()
    {
        EnsureVisuals();
    }

    private void LateUpdate()
    {
        if (_panelRoot == null) return;

        bool isCockpit = CameraManager.Instance != null && CameraManager.Instance.IsCockpitCameraActive;
        bool isMobile = MobileControlSettings.IsMobileInputActive;
        bool shouldShow = !GameManager.IsGameplayBlocked && (_showInCockpit || !isCockpit || isMobile);
        if (_panelRoot.gameObject.activeSelf != shouldShow)
        {
            _panelRoot.gameObject.SetActive(shouldShow);
        }

        if (!shouldShow) return;

        if (_radarScreen == null || !_radarScreen.isActiveAndEnabled)
        {
            if (_cachedRadarScreen != null && _cachedRadarScreen.isActiveAndEnabled)
            {
                _radarScreen = _cachedRadarScreen;
            }
            else
            {
                ResolveRadarScreen(null);
            }
        }

        UpdateBlips();
    }

    private void ResolveRadarScreen(Transform playerTransform)
    {
        if (playerTransform == null)
        {
            playerTransform = PlayerShipRegistry.PlayerTransform;
        }

        if (playerTransform != null)
        {
            RadarScreen[] local = playerTransform.GetComponentsInChildren<RadarScreen>(true);
            for (int i = 0; i < local.Length; i++)
            {
                if (local[i] != null && local[i].IsConfigured)
                {
                    _radarScreen = local[i];
                    _cachedRadarScreen = local[i];
                    return;
                }
            }
        }
        // Removed FindObjectsByType fallback to avoid GC spikes
    }

    private void UpdateBlips()
    {
        if (_radarScreen == null || _radarScreen.PlayerTransform == null)
        {
            HideUnusedBlips(0);
            if (_rangeLabel != null) _rangeLabel.text = "RADAR";
            return;
        }

        IReadOnlyList<Transform> targets = _radarScreen.TargetsInRangeList;
        Transform player = _radarScreen.PlayerTransform;
        float radarRange = Mathf.Max(1f, _radarScreen.RadarRange);
        float discRadius = (_radarSize * 0.5f) - 10f;

        int activeCount = 0;
        if (targets != null)
        {
            for (int i = 0; i < targets.Count; i++)
            {
                Transform target = targets[i];
                if (target == null || !target.gameObject.activeInHierarchy) continue;

                Vector3 localPos = player.InverseTransformPoint(target.position) / radarRange;
                Vector2 planar = new Vector2(localPos.x, localPos.z);
                float mag = planar.magnitude;
                if (mag > 1f)
                {
                    planar /= mag;
                }

                BlipVisual blip = GetOrCreateBlip(activeCount++);
                blip.Root.gameObject.SetActive(true);
                blip.Root.anchoredPosition = planar * discRadius;

                bool isLocked = _radarScreen.LockedOnTarget == target;
                bool isCandidate = !isLocked && _radarScreen.LockCandidate == target && _radarScreen.LockProgress > 0f;

                float dotSize = isLocked ? 11f : (isCandidate ? 9.5f : 7.5f);
                blip.Dot.rectTransform.sizeDelta = new Vector2(dotSize, dotSize);
                blip.Dot.color = isLocked ? _lockedBlipColor : (isCandidate ? _lockingBlipColor : _blipColor);

                // Elevation stem: upward if target is above ship plane, downward if below.
                float heightRatio = Mathf.Clamp(localPos.y, -1f, 1f);
                float stemHeight = Mathf.Abs(heightRatio) * 14f;
                if (stemHeight > 1.2f)
                {
                    blip.Stem.gameObject.SetActive(true);
                    blip.Stem.sizeDelta = new Vector2(1.6f, stemHeight);
                    blip.Stem.anchoredPosition = new Vector2(0f, (heightRatio > 0f ? 0.5f : -0.5f) * stemHeight);
                    Color stemCol = blip.Dot.color;
                    stemCol.a = 0.7f;
                    blip.StemImage.color = stemCol;
                }
                else
                {
                    blip.Stem.gameObject.SetActive(false);
                }
            }
        }

        HideUnusedBlips(activeCount);
        if (_rangeLabel != null)
        {
            int roundedRange = Mathf.RoundToInt(radarRange);
            if (roundedRange != _lastRangeRounded || activeCount != _lastActiveBlipCount)
            {
                _lastRangeRounded = roundedRange;
                _lastActiveBlipCount = activeCount;
                _rangeLabel.text = $"{roundedRange}m  [{activeCount}]";
            }
        }
    }

    private BlipVisual GetOrCreateBlip(int index)
    {
        while (_blipPool.Count <= index)
        {
            GameObject blipGo = new GameObject($"RadarUIBlip_{_blipPool.Count}", typeof(RectTransform));
            blipGo.transform.SetParent(_blipsContainer, false);
            RectTransform blipRect = blipGo.GetComponent<RectTransform>();
            blipRect.sizeDelta = new Vector2(12f, 12f);

            GameObject stemGo = new GameObject("ElevationStem", typeof(RectTransform), typeof(Image));
            stemGo.transform.SetParent(blipRect, false);
            RectTransform stemRect = stemGo.GetComponent<RectTransform>();
            Image stemImg = stemGo.GetComponent<Image>();
            stemImg.sprite = GetSolidSprite();
            stemImg.raycastTarget = false;

            GameObject dotGo = new GameObject("Dot", typeof(RectTransform), typeof(Image));
            dotGo.transform.SetParent(blipRect, false);
            Image dotImg = dotGo.GetComponent<Image>();
            dotImg.sprite = GetDiscSprite();
            dotImg.raycastTarget = false;

            _blipPool.Add(new BlipVisual
            {
                Root = blipRect,
                Dot = dotImg,
                Stem = stemRect,
                StemImage = stemImg
            });
        }

        return _blipPool[index];
    }

    private void HideUnusedBlips(int startIndex)
    {
        for (int i = startIndex; i < _blipPool.Count; i++)
        {
            if (_blipPool[i].Root != null && _blipPool[i].Root.gameObject.activeSelf)
            {
                _blipPool[i].Root.gameObject.SetActive(false);
            }
        }
    }

    private void EnsureVisuals()
    {
        if (_panelRoot != null) return;

        Sprite disc = GetDiscSprite();
        Sprite ring = GetRingSprite();
        Sprite solid = GetSolidSprite();
        Sprite hudDial = Resources.Load<Sprite>("HUD/HUD_RadarDial");

        GameObject panelGo = new GameObject("CornerRadar", typeof(RectTransform), typeof(Image));
        panelGo.transform.SetParent(transform, false);
        _panelRoot = panelGo.GetComponent<RectTransform>();
        _panelRoot.anchorMin = new Vector2(1f, 1f);
        _panelRoot.anchorMax = new Vector2(1f, 1f);
        _panelRoot.pivot = new Vector2(1f, 1f);
        _panelRoot.anchoredPosition = _cornerOffset;
        _panelRoot.sizeDelta = new Vector2(_radarSize, _radarSize);

        Image bg = panelGo.GetComponent<Image>();
        bg.sprite = disc;
        bg.color = _backgroundColor;
        bg.raycastTarget = false;

        if (hudDial != null)
        {
            CreateImageChild(_panelRoot, "RadarDial", hudDial, new Vector2(_radarSize * 1.12f, _radarSize * 1.12f), 0f,
                new Color(_ringColor.r, _ringColor.g, _ringColor.b, 0.72f));
        }
        else
        {
            // Outer border ring
            CreateImageChild(_panelRoot, "OuterRing", ring, new Vector2(_radarSize, _radarSize), 0f, _ringColor);
            // Half-range inner ring
            CreateImageChild(_panelRoot, "InnerRing", ring, new Vector2(_radarSize * 0.5f, _radarSize * 0.5f), 0f, new Color(_ringColor.r, _ringColor.g, _ringColor.b, _ringColor.a * 0.55f));
        }

        // Crosshair axes
        Color axisColor = new Color(_ringColor.r, _ringColor.g, _ringColor.b, _ringColor.a * 0.35f);
        CreateImageChild(_panelRoot, "AxisH", solid, new Vector2(_radarSize - 14f, 1.5f), 0f, axisColor);
        CreateImageChild(_panelRoot, "AxisV", solid, new Vector2(1.5f, _radarSize - 14f), 0f, axisColor);

        // Forward seeker cone guides (+/- 15 deg)
        float coneLen = _radarSize * 0.46f;
        Color coneColor = new Color(0.45f, 0.92f, 1f, 0.25f);
        RectTransform leftCone = CreateImageChild(_panelRoot, "ConeL", solid, new Vector2(1.5f, coneLen), 15f, coneColor);
        leftCone.pivot = new Vector2(0.5f, 0f);
        leftCone.anchoredPosition = Vector2.zero;
        RectTransform rightCone = CreateImageChild(_panelRoot, "ConeR", solid, new Vector2(1.5f, coneLen), -15f, coneColor);
        rightCone.pivot = new Vector2(0.5f, 0f);
        rightCone.anchoredPosition = Vector2.zero;

        // Center player marker
        CreateImageChild(_panelRoot, "PlayerCenter", disc, new Vector2(7f, 7f), 0f, new Color(0.5f, 0.95f, 1f, 0.95f));

        // Blips container
        GameObject containerGo = new GameObject("Blips", typeof(RectTransform));
        containerGo.transform.SetParent(_panelRoot, false);
        _blipsContainer = containerGo.GetComponent<RectTransform>();
        _blipsContainer.anchorMin = Vector2.zero;
        _blipsContainer.anchorMax = Vector2.one;
        _blipsContainer.offsetMin = Vector2.zero;
        _blipsContainer.offsetMax = Vector2.zero;

        // Range & target count label below disc
        GameObject labelGo = new GameObject("RadarRangeLabel", typeof(RectTransform), typeof(TextMeshProUGUI));
        labelGo.transform.SetParent(_panelRoot, false);
        RectTransform labelRect = labelGo.GetComponent<RectTransform>();
        labelRect.anchorMin = new Vector2(0.5f, 0f);
        labelRect.anchorMax = new Vector2(0.5f, 0f);
        labelRect.pivot = new Vector2(0.5f, 1f);
        labelRect.anchoredPosition = new Vector2(0f, -4f);
        labelRect.sizeDelta = new Vector2(_radarSize, 24f);
        _rangeLabel = labelGo.GetComponent<TextMeshProUGUI>();
        _rangeLabel.fontSize = 15f;
        _rangeLabel.color = new Color(0.72f, 0.94f, 1f, 0.85f);
        _rangeLabel.alignment = TextAlignmentOptions.Center;
        _rangeLabel.raycastTarget = false;
        _rangeLabel.text = "RADAR";
    }

    private static RectTransform CreateImageChild(RectTransform parent, string name, Sprite sprite, Vector2 size, float angleDeg, Color color)
    {
        GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image));
        go.transform.SetParent(parent, false);
        RectTransform rect = go.GetComponent<RectTransform>();
        rect.sizeDelta = size;
        rect.localRotation = Quaternion.Euler(0f, 0f, angleDeg);
        Image img = go.GetComponent<Image>();
        img.sprite = sprite;
        img.color = color;
        img.raycastTarget = false;
        return rect;
    }

    private static Sprite GetSolidSprite()
    {
        if (_solidSprite != null) return _solidSprite;
        Texture2D tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
        Color[] pixels = { Color.white, Color.white, Color.white, Color.white };
        tex.SetPixels(pixels);
        tex.Apply();
        _solidSprite = Sprite.Create(tex, new Rect(0, 0, 2, 2), new Vector2(0.5f, 0.5f));
        return _solidSprite;
    }

    private static Sprite GetDiscSprite()
    {
        if (_discSprite != null) return _discSprite;
        const int size = 128;
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        float center = (size - 1) * 0.5f;
        float radius = size * 0.48f;
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float dx = x - center;
                float dy = y - center;
                float dist = Mathf.Sqrt(dx * dx + dy * dy);
                float alpha = Mathf.Clamp01(radius - dist + 0.5f);
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, alpha));
            }
        }
        tex.Apply();
        _discSprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f));
        return _discSprite;
    }

    private static Sprite GetRingSprite()
    {
        if (_ringSprite != null) return _ringSprite;
        const int size = 128;
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        float center = (size - 1) * 0.5f;
        float outerR = size * 0.49f;
        float innerR = size * 0.46f;
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float dx = x - center;
                float dy = y - center;
                float dist = Mathf.Sqrt(dx * dx + dy * dy);
                float alpha = Mathf.Min(Mathf.Clamp01(outerR - dist + 0.5f), Mathf.Clamp01(dist - innerR + 0.5f));
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, alpha));
            }
        }
        tex.Apply();
        _ringSprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f));
        return _ringSprite;
    }
}
