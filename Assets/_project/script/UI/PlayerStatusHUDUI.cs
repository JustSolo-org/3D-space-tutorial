using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Displays the player's Hull and Shield health bars with HUD icons at bottom-center.
/// Works in both Desktop and Mobile modes.
/// </summary>
public class PlayerStatusHUDUI : MonoBehaviour
{
    [SerializeField] private float _barWidth = 260f;
    [SerializeField] private float _barHeight = 16f;
    [SerializeField] private float _smoothSpeed = 12f;

    private RectTransform _panelRoot;
    private Image _shieldFill;
    private Image _hullFill;
    private Image _shieldIcon;
    private Image _hullIcon;
    private TMP_Text _shieldLabel;
    private TMP_Text _hullLabel;

    private Transform _playerTransform;
    private DamageHandler _hullHandler;
    private Shield _playerShield;
    private DamageHandler _shieldHandler;

    private float _shieldDisplay = 1f;
    private float _hullDisplay = 1f;
    private int _cachedMaxShield = 5000;
    private int _lastDisplayedShieldHp = int.MinValue;
    private int _lastDisplayedHullHp = int.MinValue;
    private bool _lastShieldDown;

    private static Sprite _solidSprite;

    public void Initialize(Transform playerTransform = null)
    {
        EnsureVisuals();
        if (playerTransform != null)
        {
            BindPlayer(playerTransform);
        }
    }

    private void Awake()
    {
        EnsureVisuals();
    }

    private void LateUpdate()
    {
        if (_panelRoot == null) return;
        bool hideHud = GameManager.IsGameplayBlocked;
        if (_panelRoot.gameObject.activeSelf == hideHud)
        {
            _panelRoot.gameObject.SetActive(!hideHud);
        }
        if (hideHud) return;

        ResolvePlayer();

        float targetShield = 0f;
        int shieldHp = 0;
        int shieldMax = _cachedMaxShield;
        if (_playerShield != null && _playerShield.gameObject.activeInHierarchy && _shieldHandler != null)
        {
            shieldMax = Mathf.Max(1, _shieldHandler.MaxHealth);
            _cachedMaxShield = shieldMax;
            shieldHp = Mathf.Max(0, _shieldHandler.Health);
            targetShield = Mathf.Clamp01((float)shieldHp / shieldMax);
        }

        float targetHull = 0f;
        int hullHp = 0;
        int hullMax = 1;
        if (_hullHandler != null)
        {
            hullMax = Mathf.Max(1, _hullHandler.MaxHealth);
            hullHp = Mathf.Max(0, _hullHandler.Health);
            targetHull = Mathf.Clamp01((float)hullHp / hullMax);
        }

        _shieldDisplay = Mathf.Lerp(_shieldDisplay, targetShield, _smoothSpeed * Time.unscaledDeltaTime);
        _hullDisplay = Mathf.Lerp(_hullDisplay, targetHull, _smoothSpeed * Time.unscaledDeltaTime);

        bool shieldActive = targetShield > 0.01f;
        if (_shieldFill != null)
        {
            if (Mathf.Abs(_shieldFill.fillAmount - _shieldDisplay) > 0.001f)
            {
                _shieldFill.fillAmount = _shieldDisplay;
            }
            _shieldFill.color = shieldActive
                ? new Color(0.28f, 0.86f, 1f, 0.92f)
                : new Color(0.35f, 0.45f, 0.55f, 0.35f);
        }
        if (_shieldIcon != null)
        {
            _shieldIcon.color = shieldActive
                ? new Color(0.45f, 0.92f, 1f, 0.95f)
                : new Color(0.55f, 0.6f, 0.68f, 0.45f);
        }
        if (_shieldLabel != null && (shieldHp != _lastDisplayedShieldHp || !shieldActive != _lastShieldDown))
        {
            _lastDisplayedShieldHp = shieldHp;
            _lastShieldDown = !shieldActive;
            _shieldLabel.text = shieldActive ? $"SHD {shieldHp}" : "SHD DOWN";
            _shieldLabel.color = shieldActive
                ? new Color(0.75f, 0.96f, 1f, 0.95f)
                : new Color(1f, 0.42f, 0.35f, 0.85f);
        }

        Color hullColor = EvaluateHullColor(targetHull);
        if (_hullFill != null)
        {
            if (Mathf.Abs(_hullFill.fillAmount - _hullDisplay) > 0.001f)
            {
                _hullFill.fillAmount = _hullDisplay;
            }
            _hullFill.color = hullColor;
        }
        if (_hullIcon != null)
        {
            _hullIcon.color = hullColor;
        }
        if (_hullLabel != null && hullHp != _lastDisplayedHullHp)
        {
            _lastDisplayedHullHp = hullHp;
            _hullLabel.text = $"HULL {hullHp}";
            _hullLabel.color = hullColor;
        }
    }

    private void ResolvePlayer()
    {
        if (_playerTransform != null && _hullHandler != null) return;
        Transform playerTf = PlayerShipRegistry.PlayerTransform;
        if (playerTf != null)
        {
            BindPlayer(playerTf);
        }
    }

    private void BindPlayer(Transform playerTransform)
    {
        _playerTransform = playerTransform;
        _hullHandler = playerTransform.GetComponent<DamageHandler>();
        _playerShield = playerTransform.GetComponentInChildren<Shield>(true);
        _shieldHandler = _playerShield != null ? _playerShield.GetComponent<DamageHandler>() : null;
        if (_shieldHandler != null && _shieldHandler.MaxHealth > 0)
        {
            _cachedMaxShield = _shieldHandler.MaxHealth;
        }
    }

    private void EnsureVisuals()
    {
        if (_panelRoot != null) return;

        GameObject rootGo = new GameObject("PlayerStatusBars", typeof(RectTransform));
        rootGo.transform.SetParent(transform, false);
        _panelRoot = rootGo.GetComponent<RectTransform>();
        _panelRoot.anchorMin = new Vector2(0.5f, 0f);
        _panelRoot.anchorMax = new Vector2(0.5f, 0f);
        _panelRoot.pivot = new Vector2(0.5f, 0f);
        _panelRoot.anchoredPosition = new Vector2(0f, 20f);
        _panelRoot.sizeDelta = new Vector2(_barWidth + 116f, 64f);

        Sprite shieldSprite = Resources.Load<Sprite>("HUD/HUD_ShieldIcon");
        Sprite hullSprite = Resources.Load<Sprite>("HUD/HUD_HullIcon");

        BuildBarRow(
            "ShieldRow",
            new Vector2(0f, 44f),
            shieldSprite,
            new Color(0.28f, 0.86f, 1f, 0.92f),
            out _shieldIcon,
            out _shieldFill,
            out _shieldLabel);

        BuildBarRow(
            "HullRow",
            new Vector2(0f, 14f),
            hullSprite,
            new Color(0.32f, 0.92f, 0.56f, 0.94f),
            out _hullIcon,
            out _hullFill,
            out _hullLabel);
    }

    private void BuildBarRow(
        string rowName,
        Vector2 anchoredPos,
        Sprite iconSprite,
        Color accentColor,
        out Image iconImage,
        out Image fillImage,
        out TMP_Text valueLabel)
    {
        GameObject rowGo = new GameObject(rowName, typeof(RectTransform));
        rowGo.transform.SetParent(_panelRoot, false);
        RectTransform rowRect = rowGo.GetComponent<RectTransform>();
        rowRect.anchorMin = new Vector2(0.5f, 0f);
        rowRect.anchorMax = new Vector2(0.5f, 0f);
        rowRect.pivot = new Vector2(0.5f, 0.5f);
        rowRect.anchoredPosition = anchoredPos;
        rowRect.sizeDelta = new Vector2(_barWidth + 116f, 26f);

        // Icon
        GameObject iconGo = new GameObject("Icon", typeof(RectTransform), typeof(Image));
        iconGo.transform.SetParent(rowRect, false);
        RectTransform iconRect = iconGo.GetComponent<RectTransform>();
        iconRect.anchorMin = new Vector2(0f, 0.5f);
        iconRect.anchorMax = new Vector2(0f, 0.5f);
        iconRect.pivot = new Vector2(0.5f, 0.5f);
        iconRect.anchoredPosition = new Vector2(14f, 0f);
        iconRect.sizeDelta = new Vector2(24f, 24f);
        iconImage = iconGo.GetComponent<Image>();
        iconImage.sprite = iconSprite != null ? iconSprite : GetSolidSprite();
        iconImage.color = accentColor;
        iconImage.raycastTarget = false;

        // Bar Background
        GameObject bgGo = new GameObject("Bg", typeof(RectTransform), typeof(Image));
        bgGo.transform.SetParent(rowRect, false);
        RectTransform bgRect = bgGo.GetComponent<RectTransform>();
        bgRect.anchorMin = new Vector2(0f, 0.5f);
        bgRect.anchorMax = new Vector2(0f, 0.5f);
        bgRect.pivot = new Vector2(0f, 0.5f);
        bgRect.anchoredPosition = new Vector2(34f, 0f);
        bgRect.sizeDelta = new Vector2(_barWidth, _barHeight);
        Image bgImg = bgGo.GetComponent<Image>();
        bgImg.sprite = GetSolidSprite();
        bgImg.color = new Color(0.05f, 0.09f, 0.14f, 0.78f);
        bgImg.raycastTarget = false;

        // Bar Fill
        GameObject fillGo = new GameObject("Fill", typeof(RectTransform), typeof(Image));
        fillGo.transform.SetParent(bgRect, false);
        RectTransform fillRect = fillGo.GetComponent<RectTransform>();
        fillRect.anchorMin = Vector2.zero;
        fillRect.anchorMax = Vector2.one;
        fillRect.offsetMin = new Vector2(2f, 2f);
        fillRect.offsetMax = new Vector2(-2f, -2f);
        fillImage = fillGo.GetComponent<Image>();
        fillImage.sprite = GetSolidSprite();
        fillImage.type = Image.Type.Filled;
        fillImage.fillMethod = Image.FillMethod.Horizontal;
        fillImage.fillOrigin = (int)Image.OriginHorizontal.Left;
        fillImage.fillAmount = 1f;
        fillImage.color = accentColor;
        fillImage.raycastTarget = false;

        // Numeric Label
        GameObject textGo = new GameObject("Label", typeof(RectTransform), typeof(TextMeshProUGUI));
        textGo.transform.SetParent(rowRect, false);
        RectTransform textRect = textGo.GetComponent<RectTransform>();
        textRect.anchorMin = new Vector2(0f, 0.5f);
        textRect.anchorMax = new Vector2(0f, 0.5f);
        textRect.pivot = new Vector2(0f, 0.5f);
        textRect.anchoredPosition = new Vector2(34f + _barWidth + 8f, 0f);
        textRect.sizeDelta = new Vector2(82f, 22f);
        valueLabel = textGo.GetComponent<TextMeshProUGUI>();
        valueLabel.fontSize = 13f;
        valueLabel.fontStyle = FontStyles.Bold;
        valueLabel.alignment = TextAlignmentOptions.MidlineLeft;
        valueLabel.color = accentColor;
        valueLabel.raycastTarget = false;
    }

    private static Color EvaluateHullColor(float ratio)
    {
        if (ratio > 0.5f)
        {
            return Color.Lerp(new Color(1f, 0.76f, 0.16f, 0.95f), new Color(0.32f, 0.92f, 0.56f, 0.95f), (ratio - 0.5f) * 2f);
        }
        return Color.Lerp(new Color(1f, 0.2f, 0.18f, 0.98f), new Color(1f, 0.76f, 0.16f, 0.95f), ratio * 2f);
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
}
