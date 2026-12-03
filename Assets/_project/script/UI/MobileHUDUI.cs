using System;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

/// <summary>
/// Procedural mobile combat HUD for HumanMobile (virtual stick, throttle+WEP slider, roll buttons,
/// fire/missile/zoom/camera/pause/auto-fire/gyro-recenter).
/// </summary>
public class MobileHUDUI : MonoBehaviour
{
    private MobileMovementControls _mobileMovement;
    private MobileWeaponControls _mobileWeapons;
    private ShipControl _playerShip;
    private RadarScreen _radarScreen;
    private MissileLauncher _primaryLauncher;

    private RectTransform _root;
    private Slider _throttleSlider;
    private TMP_Text _throttleLabel;
    private Image _wepFill;
    private Image _wepBtnImage;
    private Image _zoomBtnImage;
    private Image _autoFireBtnImage;
    private Image _gyroBtnImage;
    private TMP_Text _gyroBtnLabel;
    private GameObject _recenterButtonGo;
    private Image _missileLockRing;
    private TMP_Text _missileCountLabel;
    private TMP_Text _pauseLabel;

    private static Sprite _discSprite;
    private static Sprite _ringSprite;
    private static Sprite _solidSprite;

    public void Initialize(Transform playerTransform = null)
    {
        EnsureEventSystem();
        EnsureVisuals();
        ResolveReferences(playerTransform);
        RefreshToggleVisuals();
    }

    private void Awake()
    {
        EnsureEventSystem();
        EnsureVisuals();
    }

    private void OnEnable()
    {
        MobileControlSettings.SettingsChanged += RefreshToggleVisuals;
    }

    private void OnDisable()
    {
        MobileControlSettings.SettingsChanged -= RefreshToggleVisuals;
    }

    private void LateUpdate()
    {
        bool blockedByMenu = GameManager.Instance != null &&
                             (GameManager.Instance.IsInStartMenu || GameManager.Instance.IsPaused || GameManager.Instance.IsMissionEnded);
        bool shouldShow = MobileControlSettings.IsMobileInputActive && !blockedByMenu;

        if (_root != null && _root.gameObject.activeSelf != shouldShow)
        {
            _root.gameObject.SetActive(shouldShow);
        }

        if (!shouldShow) return;

        ResolveReferences(null);
        UpdateDynamicIndicators();
    }

    private void ResolveReferences(Transform playerTransform)
    {
        if (_mobileMovement == null) _mobileMovement = FindAnyObjectByType<MobileMovementControls>();
        if (_mobileWeapons == null) _mobileWeapons = FindAnyObjectByType<MobileWeaponControls>();

        if (_playerShip == null || !_playerShip.gameObject.activeInHierarchy)
        {
            if (playerTransform == null)
            {
                GameObject playerGo = GameObject.FindWithTag("Player");
                if (playerGo != null) playerTransform = playerGo.transform;
            }
            if (playerTransform != null)
            {
                _playerShip = playerTransform.GetComponent<ShipControl>();
                RadarScreen[] radars = playerTransform.GetComponentsInChildren<RadarScreen>(true);
                for (int i = 0; i < radars.Length; i++)
                {
                    if (radars[i] != null && radars[i].IsConfigured)
                    {
                        _radarScreen = radars[i];
                        break;
                    }
                }
                _primaryLauncher = playerTransform.GetComponentInChildren<MissileLauncher>(true);
            }
        }
    }

    private void UpdateDynamicIndicators()
    {
        if (_mobileMovement != null)
        {
            if (_wepFill != null)
            {
                _wepFill.fillAmount = _mobileMovement.WepEnergy;
                _wepFill.color = _mobileMovement.IsWepActive
                    ? new Color(1f, 0.35f, 0.1f, 0.95f)
                    : new Color(1f, 0.7f, 0.15f, 0.85f);
            }

            if (_wepBtnImage != null)
            {
                _wepBtnImage.color = _mobileMovement.IsWepActive
                    ? new Color(0.85f, 0.25f, 0.08f, 0.88f)
                    : new Color(0.12f, 0.18f, 0.25f, 0.72f);
            }

            if (_throttleLabel != null)
            {
                _throttleLabel.text = _mobileMovement.IsWepActive
                    ? "WEP"
                    : $"{Mathf.RoundToInt(_mobileMovement.Throttle * 100f)}%";
            }
        }

        if (_zoomBtnImage != null)
        {
            bool zoomed = CameraManager.Instance != null && CameraManager.Instance.IsZoomed;
            _zoomBtnImage.color = zoomed
                ? new Color(0.15f, 0.55f, 0.78f, 0.88f)
                : new Color(0.12f, 0.18f, 0.25f, 0.72f);
        }

        if (_missileLockRing != null && _radarScreen != null)
        {
            _missileLockRing.fillAmount = _radarScreen.LockProgress;
            _missileLockRing.color = _radarScreen.IsLocked
                ? new Color(1f, 0.18f, 0.15f, 0.95f)
                : new Color(1f, 0.72f, 0.12f, 0.85f);
        }

        if (_missileCountLabel != null && _primaryLauncher != null)
        {
            _missileCountLabel.text = $"MSL\n{_primaryLauncher.Missiles}";
        }

        if (_pauseLabel != null && GameManager.Instance != null)
        {
            _pauseLabel.text = GameManager.Instance.IsPaused ? "RESUME" : "II";
        }
    }

    private void RefreshToggleVisuals()
    {
        bool isGyro = MobileControlSettings.Mode == MobileControlSettings.SteeringMode.Gyro;
        if (_gyroBtnLabel != null)
        {
            _gyroBtnLabel.text = isGyro ? "GYRO" : "TOUCH";
        }
        if (_gyroBtnImage != null)
        {
            _gyroBtnImage.color = isGyro
                ? new Color(0.18f, 0.56f, 0.42f, 0.85f)
                : new Color(0.12f, 0.18f, 0.25f, 0.75f);
        }
        if (_recenterButtonGo != null)
        {
            _recenterButtonGo.SetActive(isGyro);
        }

        bool autoFire = MobileControlSettings.AutoFire;
        if (_autoFireBtnImage != null)
        {
            _autoFireBtnImage.color = autoFire
                ? new Color(0.2f, 0.62f, 0.32f, 0.88f)
                : new Color(0.12f, 0.18f, 0.25f, 0.72f);
        }
        if (_playerShip != null)
        {
            _playerShip.AutoFireEnabled = autoFire;
        }
    }

    private static void EnsureEventSystem()
    {
        if (FindAnyObjectByType<EventSystem>() != null) return;
        GameObject esGo = new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
        DontDestroyOnLoad(esGo);
    }

    private void EnsureVisuals()
    {
        if (_root != null) return;

        GameObject rootGo = new GameObject("MobileControlsRoot", typeof(RectTransform));
        rootGo.transform.SetParent(transform, false);
        _root = rootGo.GetComponent<RectTransform>();
        _root.anchorMin = Vector2.zero;
        _root.anchorMax = Vector2.one;
        _root.offsetMin = Vector2.zero;
        _root.offsetMax = Vector2.zero;

        BuildLeftControls();
        BuildRightControls();
        BuildTopUtilityControls();
    }

    private void BuildLeftControls()
    {
        // Vertical Throttle Slider along far-left edge (clear of BlasterUI & MissileUI)
        GameObject throttleGo = new GameObject("ThrottleSlider", typeof(RectTransform), typeof(Slider));
        throttleGo.transform.SetParent(_root, false);
        RectTransform throttleRect = throttleGo.GetComponent<RectTransform>();
        throttleRect.anchorMin = new Vector2(0f, 0f);
        throttleRect.anchorMax = new Vector2(0f, 0f);
        throttleRect.pivot = new Vector2(0.5f, 0f);
        throttleRect.anchoredPosition = new Vector2(48f, 180f);
        throttleRect.sizeDelta = new Vector2(36f, 260f);

        Image bgImg = CreatePanelImage(throttleRect, "Bg", GetSolidSprite(), new Color(0.08f, 0.12f, 0.18f, 0.72f));
        bgImg.rectTransform.anchorMin = Vector2.zero;
        bgImg.rectTransform.anchorMax = Vector2.one;
        bgImg.rectTransform.offsetMin = Vector2.zero;
        bgImg.rectTransform.offsetMax = Vector2.zero;

        GameObject fillArea = new GameObject("FillArea", typeof(RectTransform));
        fillArea.transform.SetParent(throttleRect, false);
        RectTransform fillAreaRect = fillArea.GetComponent<RectTransform>();
        fillAreaRect.anchorMin = Vector2.zero;
        fillAreaRect.anchorMax = Vector2.one;
        fillAreaRect.offsetMin = new Vector2(4f, 4f);
        fillAreaRect.offsetMax = new Vector2(-4f, -4f);

        Image fillImg = CreatePanelImage(fillAreaRect, "Fill", GetSolidSprite(), new Color(0.25f, 0.78f, 0.95f, 0.85f));
        fillImg.rectTransform.anchorMin = Vector2.zero;
        fillImg.rectTransform.anchorMax = Vector2.one;
        fillImg.rectTransform.offsetMin = Vector2.zero;
        fillImg.rectTransform.offsetMax = Vector2.zero;

        GameObject handleArea = new GameObject("HandleArea", typeof(RectTransform));
        handleArea.transform.SetParent(throttleRect, false);
        RectTransform handleAreaRect = handleArea.GetComponent<RectTransform>();
        handleAreaRect.anchorMin = Vector2.zero;
        handleAreaRect.anchorMax = Vector2.one;
        handleAreaRect.offsetMin = Vector2.zero;
        handleAreaRect.offsetMax = Vector2.zero;

        Image handleImg = CreatePanelImage(handleAreaRect, "Handle", GetSolidSprite(), new Color(0.95f, 0.98f, 1f, 0.95f));
        handleImg.rectTransform.sizeDelta = new Vector2(44f, 16f);

        _throttleSlider = throttleGo.GetComponent<Slider>();
        _throttleSlider.direction = Slider.Direction.BottomToTop;
        _throttleSlider.minValue = 0f;
        _throttleSlider.maxValue = 1f;
        _throttleSlider.value = 0.45f;
        _throttleSlider.fillRect = fillImg.rectTransform;
        _throttleSlider.handleRect = handleImg.rectTransform;
        _throttleSlider.targetGraphic = handleImg;
        _throttleSlider.onValueChanged.AddListener(val =>
        {
            if (_mobileMovement != null) _mobileMovement.SetThrottle(val);
        });

        _throttleLabel = CreateLabel(throttleRect, "ThrottleLabel", "45%", 14f, new Vector2(0f, -20f), new Vector2(70f, 24f));

        // Virtual Aim Stick (left thumb steering pad)
        GameObject stickGo = new GameObject("VirtualAimStick", typeof(RectTransform), typeof(Image), typeof(VirtualJoystickPad));
        stickGo.transform.SetParent(_root, false);
        RectTransform stickRect = stickGo.GetComponent<RectTransform>();
        stickRect.anchorMin = new Vector2(0f, 0f);
        stickRect.anchorMax = new Vector2(0f, 0f);
        stickRect.pivot = new Vector2(0.5f, 0.5f);
        stickRect.anchoredPosition = new Vector2(225f, 255f);
        stickRect.sizeDelta = new Vector2(180f, 180f);

        Image stickBg = stickGo.GetComponent<Image>();
        Sprite joystickRing = Resources.Load<Sprite>("HUD/HUD_JoystickRing");
        stickBg.sprite = joystickRing != null ? joystickRing : GetRingSprite();
        stickBg.color = joystickRing != null
            ? new Color(0.45f, 0.9f, 1f, 0.78f)
            : new Color(0.45f, 0.88f, 1f, 0.42f);

        Image stickKnob = CreatePanelImage(stickRect, "Knob", GetDiscSprite(), new Color(0.55f, 0.92f, 1f, 0.72f));
        stickKnob.rectTransform.sizeDelta = new Vector2(64f, 64f);
        stickKnob.raycastTarget = false;

        VirtualJoystickPad pad = stickGo.GetComponent<VirtualJoystickPad>();
        pad.Configure(stickKnob.rectTransform, 65f, input =>
        {
            if (_mobileMovement != null) _mobileMovement.SetTouchStick(input);
        });

        // Manual Roll Override Left / Right buttons above the stick
        CreateHoldButton(_root, "RollLeftBtn", "< ROLL", new Vector2(0f, 0f), new Vector2(175f, 380f), new Vector2(88f, 44f),
            GetSolidSprite(), new Color(0.12f, 0.18f, 0.25f, 0.72f),
            held => { if (_mobileMovement != null) _mobileMovement.SetManualRoll(held ? 1f : 0f); });

        CreateHoldButton(_root, "RollRightBtn", "ROLL >", new Vector2(0f, 0f), new Vector2(275f, 380f), new Vector2(88f, 44f),
            GetSolidSprite(), new Color(0.12f, 0.18f, 0.25f, 0.72f),
            held => { if (_mobileMovement != null) _mobileMovement.SetManualRoll(held ? -1f : 0f); });
    }

    private void BuildRightControls()
    {
        // Primary Fire Button (large ergonomic bottom-right)
        Sprite fireIcon = Resources.Load<Sprite>("HUD/HUD_FireButton");
        GameObject fireGo = CreateHoldButton(_root, "FireButton", fireIcon != null ? string.Empty : "FIRE",
            new Vector2(1f, 0f), new Vector2(-125f, 130f), new Vector2(138f, 138f),
            GetDiscSprite(), new Color(0.42f, 0.08f, 0.08f, 0.55f),
            held => { if (_mobileWeapons != null) _mobileWeapons.SetPrimaryHeld(held); });
        if (fireIcon != null)
        {
            Image fireIconImg = CreatePanelImage(fireGo.GetComponent<RectTransform>(), "Icon", fireIcon, new Color(1f, 0.36f, 0.28f, 0.94f));
            fireIconImg.rectTransform.anchorMin = Vector2.zero;
            fireIconImg.rectTransform.anchorMax = Vector2.one;
            fireIconImg.rectTransform.offsetMin = Vector2.zero;
            fireIconImg.rectTransform.offsetMax = Vector2.zero;
            fireIconImg.raycastTarget = false;
        }

        // Missile Launch Button + radial lock-on progress ring
        Sprite missileIcon = Resources.Load<Sprite>("HUD/HUD_MissileButton");
        GameObject missileGo = CreateHoldButton(_root, "MissileButton", "MSL", new Vector2(1f, 0f), new Vector2(-285f, 110f), new Vector2(96f, 96f),
            GetDiscSprite(), new Color(0.08f, 0.14f, 0.22f, 0.62f),
            held =>
            {
                if (_mobileWeapons != null)
                {
                    _mobileWeapons.SetSecondaryHeld(held);
                    if (held) _mobileWeapons.TriggerSecondaryPulse();
                }
            },
            out _missileCountLabel);
        if (missileIcon != null)
        {
            Image missileIconImg = CreatePanelImage(missileGo.GetComponent<RectTransform>(), "Icon", missileIcon, new Color(0.58f, 0.92f, 1f, 0.92f));
            missileIconImg.rectTransform.anchorMin = Vector2.zero;
            missileIconImg.rectTransform.anchorMax = Vector2.one;
            missileIconImg.rectTransform.offsetMin = Vector2.zero;
            missileIconImg.rectTransform.offsetMax = Vector2.zero;
            missileIconImg.raycastTarget = false;
            if (_missileCountLabel != null)
            {
                _missileCountLabel.rectTransform.anchoredPosition = new Vector2(0f, -56f);
                _missileCountLabel.fontSize = 14f;
            }
        }

        GameObject lockRingGo = new GameObject("MissileLockRing", typeof(RectTransform), typeof(Image));
        lockRingGo.transform.SetParent(missileGo.transform, false);
        RectTransform lockRect = lockRingGo.GetComponent<RectTransform>();
        lockRect.anchorMin = Vector2.zero;
        lockRect.anchorMax = Vector2.one;
        lockRect.offsetMin = new Vector2(-4f, -4f);
        lockRect.offsetMax = new Vector2(4f, 4f);
        _missileLockRing = lockRingGo.GetComponent<Image>();
        _missileLockRing.sprite = GetRingSprite();
        _missileLockRing.type = Image.Type.Filled;
        _missileLockRing.fillMethod = Image.FillMethod.Radial360;
        _missileLockRing.fillOrigin = (int)Image.Origin360.Top;
        _missileLockRing.fillAmount = 0f;
        _missileLockRing.raycastTarget = false;

        // WEP Boost hold button + energy bar
        GameObject wepGo = CreateHoldButton(_root, "WepBoostButton", "WEP", new Vector2(1f, 0f), new Vector2(-115f, 285f), new Vector2(104f, 54f),
            GetSolidSprite(), new Color(0.12f, 0.18f, 0.25f, 0.72f),
            held => { if (_mobileMovement != null) _mobileMovement.SetWepRequested(held); });
        _wepBtnImage = wepGo.GetComponent<Image>();

        _wepFill = CreatePanelImage(wepGo.GetComponent<RectTransform>(), "WepFill", GetSolidSprite(), new Color(1f, 0.7f, 0.15f, 0.9f));
        _wepFill.rectTransform.anchorMin = new Vector2(0f, 0f);
        _wepFill.rectTransform.anchorMax = new Vector2(1f, 0f);
        _wepFill.rectTransform.pivot = new Vector2(0.5f, 0f);
        _wepFill.rectTransform.anchoredPosition = new Vector2(0f, 2f);
        _wepFill.rectTransform.sizeDelta = new Vector2(-8f, 6f);
        _wepFill.type = Image.Type.Filled;
        _wepFill.fillMethod = Image.FillMethod.Horizontal;
        _wepFill.raycastTarget = false;

        // War Thunder Zoom toggle button
        GameObject zoomGo = CreateClickButton(_root, "ZoomButton", "ZOOM", new Vector2(1f, 0f), new Vector2(-265f, 240f), new Vector2(96f, 50f),
            new Color(0.12f, 0.18f, 0.25f, 0.75f), () =>
            {
                if (CameraManager.Instance != null) CameraManager.Instance.ToggleZoom();
            });
        _zoomBtnImage = zoomGo.GetComponent<Image>();
    }

    private void BuildTopUtilityControls()
    {
        // Positioned neatly left of the Top-Right CornerRadar (-28, -28, size 210)
        CreateClickButton(_root, "CameraToggleButton", "CAM", new Vector2(1f, 1f), new Vector2(-290f, -44f), new Vector2(84f, 44f),
            new Color(0.12f, 0.18f, 0.25f, 0.75f), () =>
            {
                if (CameraManager.Instance != null) CameraManager.Instance.TogglePlayerCamera();
            });

        GameObject gyroGo = CreateClickButton(_root, "SteeringModeButton", "TOUCH", new Vector2(1f, 1f), new Vector2(-384f, -44f), new Vector2(92f, 44f),
            new Color(0.12f, 0.18f, 0.25f, 0.75f), () =>
            {
                MobileControlSettings.Mode = MobileControlSettings.Mode == MobileControlSettings.SteeringMode.Touch
                    ? MobileControlSettings.SteeringMode.Gyro
                    : MobileControlSettings.SteeringMode.Touch;
            });
        _gyroBtnImage = gyroGo.GetComponent<Image>();
        _gyroBtnLabel = gyroGo.GetComponentInChildren<TMP_Text>();

        _recenterButtonGo = CreateClickButton(_root, "RecenterGyroButton", "CENTER", new Vector2(1f, 1f), new Vector2(-384f, -96f), new Vector2(92f, 38f),
            new Color(0.18f, 0.42f, 0.56f, 0.82f), () =>
            {
                if (_mobileMovement != null) _mobileMovement.RecenterGyro();
            });

        GameObject autoGo = CreateClickButton(_root, "AutoFireButton", "AUTO", new Vector2(1f, 1f), new Vector2(-484f, -44f), new Vector2(88f, 44f),
            new Color(0.12f, 0.18f, 0.25f, 0.75f), () =>
            {
                MobileControlSettings.AutoFire = !MobileControlSettings.AutoFire;
            });
        _autoFireBtnImage = autoGo.GetComponent<Image>();

        GameObject pauseGo = CreateClickButton(_root, "PauseButton", "II", new Vector2(1f, 1f), new Vector2(-290f, -96f), new Vector2(84f, 38f),
            new Color(0.18f, 0.18f, 0.24f, 0.8f), () =>
            {
                if (GameManager.Instance != null) GameManager.Instance.TogglePause();
            });
        _pauseLabel = pauseGo.GetComponentInChildren<TMP_Text>();
    }

    private static GameObject CreateHoldButton(
        RectTransform parent,
        string name,
        string label,
        Vector2 anchor,
        Vector2 anchoredPos,
        Vector2 size,
        Sprite sprite,
        Color color,
        Action<bool> onHoldChanged)
    {
        return CreateHoldButton(parent, name, label, anchor, anchoredPos, size, sprite, color, onHoldChanged, out _);
    }

    private static GameObject CreateHoldButton(
        RectTransform parent,
        string name,
        string label,
        Vector2 anchor,
        Vector2 anchoredPos,
        Vector2 size,
        Sprite sprite,
        Color color,
        Action<bool> onHoldChanged,
        out TMP_Text labelComponent)
    {
        GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(HoldButtonHandler));
        go.transform.SetParent(parent, false);
        RectTransform rect = go.GetComponent<RectTransform>();
        rect.anchorMin = anchor;
        rect.anchorMax = anchor;
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = anchoredPos;
        rect.sizeDelta = size;

        Image img = go.GetComponent<Image>();
        img.sprite = sprite;
        img.color = color;

        HoldButtonHandler handler = go.GetComponent<HoldButtonHandler>();
        handler.SetCallback(onHoldChanged);

        labelComponent = CreateLabel(rect, "Label", label, 16f, Vector2.zero, size);
        return go;
    }

    private static GameObject CreateClickButton(
        RectTransform parent,
        string name,
        string label,
        Vector2 anchor,
        Vector2 anchoredPos,
        Vector2 size,
        Color color,
        Action onClick)
    {
        GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
        go.transform.SetParent(parent, false);
        RectTransform rect = go.GetComponent<RectTransform>();
        rect.anchorMin = anchor;
        rect.anchorMax = anchor;
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = anchoredPos;
        rect.sizeDelta = size;

        Image img = go.GetComponent<Image>();
        img.sprite = GetSolidSprite();
        img.color = color;

        Button btn = go.GetComponent<Button>();
        btn.onClick.AddListener(() => onClick?.Invoke());

        CreateLabel(rect, "Label", label, 14f, Vector2.zero, size);
        return go;
    }

    private static Image CreatePanelImage(RectTransform parent, string name, Sprite sprite, Color color)
    {
        GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image));
        go.transform.SetParent(parent, false);
        Image img = go.GetComponent<Image>();
        img.sprite = sprite;
        img.color = color;
        return img;
    }

    private static TMP_Text CreateLabel(RectTransform parent, string name, string text, float fontSize, Vector2 pos, Vector2 size)
    {
        GameObject go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
        go.transform.SetParent(parent, false);
        RectTransform rect = go.GetComponent<RectTransform>();
        rect.anchoredPosition = pos;
        rect.sizeDelta = size;
        TMP_Text tmp = go.GetComponent<TextMeshProUGUI>();
        tmp.text = text;
        tmp.fontSize = fontSize;
        tmp.fontStyle = FontStyles.Bold;
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.color = Color.white;
        tmp.raycastTarget = false;
        return tmp;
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
        const int size = 96;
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
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.Clamp01(radius - dist + 0.5f)));
            }
        }
        tex.Apply();
        _discSprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f));
        return _discSprite;
    }

    private static Sprite GetRingSprite()
    {
        if (_ringSprite != null) return _ringSprite;
        const int size = 96;
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        float center = (size - 1) * 0.5f;
        float outerR = size * 0.49f;
        float innerR = size * 0.43f;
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

public class HoldButtonHandler : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
{
    private Action<bool> _callback;

    public void SetCallback(Action<bool> callback)
    {
        _callback = callback;
    }

    public void OnPointerDown(PointerEventData eventData)
    {
        _callback?.Invoke(true);
    }

    public void OnPointerUp(PointerEventData eventData)
    {
        _callback?.Invoke(false);
    }

    public void OnPointerExit(PointerEventData eventData)
    {
        _callback?.Invoke(false);
    }

    private void OnDisable()
    {
        _callback?.Invoke(false);
    }
}

public class VirtualJoystickPad : MonoBehaviour, IPointerDownHandler, IDragHandler, IPointerUpHandler
{
    private RectTransform _padRect;
    private RectTransform _knobRect;
    private float _maxRadius = 65f;
    private Action<Vector2> _onValueChanged;

    private void Awake()
    {
        _padRect = GetComponent<RectTransform>();
    }

    public void Configure(RectTransform knobRect, float maxRadius, Action<Vector2> onValueChanged)
    {
        _knobRect = knobRect;
        _maxRadius = maxRadius;
        _onValueChanged = onValueChanged;
    }

    public void OnPointerDown(PointerEventData eventData)
    {
        UpdateStick(eventData);
    }

    public void OnDrag(PointerEventData eventData)
    {
        UpdateStick(eventData);
    }

    public void OnPointerUp(PointerEventData eventData)
    {
        ResetStick();
    }

    private void OnDisable()
    {
        ResetStick();
    }

    private void UpdateStick(PointerEventData eventData)
    {
        if (_padRect == null) return;
        if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(_padRect, eventData.position, eventData.pressEventCamera, out Vector2 localPoint))
        {
            return;
        }

        Vector2 clamped = Vector2.ClampMagnitude(localPoint, _maxRadius);
        if (_knobRect != null)
        {
            _knobRect.anchoredPosition = clamped;
        }

        _onValueChanged?.Invoke(clamped / Mathf.Max(1f, _maxRadius));
    }

    private void ResetStick()
    {
        if (_knobRect != null)
        {
            _knobRect.anchoredPosition = Vector2.zero;
        }
        _onValueChanged?.Invoke(Vector2.zero);
    }
}
