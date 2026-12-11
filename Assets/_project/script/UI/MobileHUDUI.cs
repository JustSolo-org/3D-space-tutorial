using System;
using System.Collections.Generic;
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
    private Image _gyroIconImage;
    private Sprite _touchIconSprite;
    private Sprite _gyroIconSprite;
    private GameObject _recenterButtonGo;
    private Image _missileLockRing;
    private TMP_Text _missileCountLabel;
    private TMP_Text _pauseLabel;
    private Image _pauseIconImage;
    private Sprite _pauseIconSprite;
    private Sprite _playIconSprite;
    private static Sprite _buttonFrameSprite;

    private static Sprite _discSprite;
    private static Sprite _ringSprite;
    private static Sprite _solidSprite;

    private readonly List<MobileHudElement> _customizableElements = new List<MobileHudElement>();
    private MobileHudCustomizer _customizer;
    private bool _isEditingLayout;
    private int _lastThrottlePct = int.MinValue;
    private int _lastWepState = -1;
    private int _lastMissileCount = int.MinValue;
    private int _lastPausedState = -1;

    public bool IsEditingLayout => _isEditingLayout;

    public void Initialize(Transform playerTransform = null)
    {
        EnsureEventSystem();
        EnsureVisuals();
        ApplySavedLayout();
        ResolveReferences(playerTransform);
        RefreshToggleVisuals();
    }

    public void ApplySavedLayout()
    {
        if (_root == null || _customizableElements.Count == 0) return;
        MobileHudLayoutStore.ApplySavedLayout(_root, _customizableElements);
    }

    public void EnterLayoutEditMode(Action onClosed = null)
    {
        EnsureEventSystem();
        EnsureVisuals();
        ApplySavedLayout();

        if (_customizer == null)
        {
            _customizer = gameObject.GetComponent<MobileHudCustomizer>();
            if (_customizer == null) _customizer = gameObject.AddComponent<MobileHudCustomizer>();
        }

        _isEditingLayout = true;
        if (_root != null) _root.gameObject.SetActive(true);
        if (_recenterButtonGo != null) _recenterButtonGo.SetActive(true);

        _customizer.BeginEdit(_root, _customizableElements, () =>
        {
            _isEditingLayout = false;
            RefreshToggleVisuals();
            onClosed?.Invoke();
        });
    }

    public void CancelLayoutEditMode()
    {
        if (_isEditingLayout && _customizer != null)
        {
            _customizer.CancelAndClose();
        }
    }

    private void Awake()
    {
        EnsureEventSystem();
        EnsureVisuals();
    }

    private void OnEnable()
    {
        MobileControlSettings.SettingsChanged += RefreshToggleVisuals;
        PlayerShipRegistry.OnShipSwapped += OnActiveShipSwapped;
    }

    private void OnDisable()
    {
        MobileControlSettings.SettingsChanged -= RefreshToggleVisuals;
        PlayerShipRegistry.OnShipSwapped -= OnActiveShipSwapped;
    }

    private void OnActiveShipSwapped()
    {
        _playerShip = null;
        _radarScreen = null;
        _primaryLauncher = null;
        _lastMissileCount = int.MinValue;
        ResolveReferences(PlayerShipRegistry.PlayerTransform);
    }

    private void LateUpdate()
    {
        if (_isEditingLayout)
        {
            if (_root != null && !_root.gameObject.activeSelf)
            {
                _root.gameObject.SetActive(true);
            }
            return;
        }

        bool blockedByMenu = GameManager.Instance != null &&
                             (GameManager.Instance.IsInStartMenu || GameManager.Instance.IsPaused || GameManager.Instance.IsMissionEnded);
        bool shouldShow = MobileControlSettings.IsMobileInputActive && !blockedByMenu;

        if (_root != null && _root.gameObject.activeSelf != shouldShow)
        {
            _root.gameObject.SetActive(shouldShow);
        }

        if (!shouldShow) return;

        if (_mobileMovement == null || _mobileWeapons == null || _playerShip == null || !_playerShip.gameObject.activeInHierarchy)
        {
            ResolveReferences(null);
        }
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
                playerTransform = PlayerShipRegistry.PlayerTransform;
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
                bool wepActive = _mobileMovement.IsWepActive;
                int wepState = wepActive ? 1 : 0;
                int throttlePct = Mathf.RoundToInt(_mobileMovement.Throttle * 100f);
                if (wepState != _lastWepState || (!wepActive && throttlePct != _lastThrottlePct))
                {
                    _lastWepState = wepState;
                    _lastThrottlePct = throttlePct;
                    _throttleLabel.text = wepActive ? "WEP" : $"{throttlePct}%";
                }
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
            int missiles = _primaryLauncher.Missiles;
            if (missiles != _lastMissileCount)
            {
                _lastMissileCount = missiles;
                _missileCountLabel.text = $"MSL\n{missiles}";
            }
        }

        if (GameManager.Instance != null)
        {
            int pausedState = GameManager.Instance.IsPaused ? 1 : 0;
            if (pausedState != _lastPausedState)
            {
                _lastPausedState = pausedState;
                if (_pauseIconImage != null)
                {
                    _pauseIconImage.sprite = GameManager.Instance.IsPaused
                        ? (_playIconSprite != null ? _playIconSprite : _pauseIconImage.sprite)
                        : (_pauseIconSprite != null ? _pauseIconSprite : _pauseIconImage.sprite);
                }
                if (_pauseLabel != null)
                {
                    _pauseLabel.text = GameManager.Instance.IsPaused ? "RESUME" : "PAUSE";
                }
            }
        }
    }

    private void RefreshToggleVisuals()
    {
        bool isGyro = MobileControlSettings.Mode == MobileControlSettings.SteeringMode.Gyro;
        if (_gyroBtnLabel != null)
        {
            _gyroBtnLabel.text = isGyro ? "GYRO" : "TOUCH";
        }
        if (_gyroIconImage != null)
        {
            _gyroIconImage.sprite = isGyro
                ? (_gyroIconSprite != null ? _gyroIconSprite : _gyroIconImage.sprite)
                : (_touchIconSprite != null ? _touchIconSprite : _gyroIconImage.sprite);
        }
        if (_gyroBtnImage != null)
        {
            _gyroBtnImage.color = isGyro
                ? new Color(0.18f, 0.56f, 0.42f, 0.85f)
                : new Color(0.12f, 0.18f, 0.25f, 0.75f);
        }
        if (_recenterButtonGo != null)
        {
            _recenterButtonGo.SetActive(isGyro || _isEditingLayout);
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
        new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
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

        _customizableElements.Clear();
        BuildLeftControls();
        BuildRightControls();
        BuildTopUtilityControls();
        ApplySavedLayout();
    }

    private void RegisterCustomizable(string id, string displayName, RectTransform rect)
    {
        if (rect == null) return;
        _customizableElements.Add(new MobileHudElement
        {
            Id = id,
            DisplayName = displayName,
            Rect = rect,
            DefaultAnchoredPos = rect.anchoredPosition,
            DefaultScale = 1f
        });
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

        Sprite trackSprite = Resources.Load<Sprite>("HUD/HUD_ThrottleTrack");
        Image bgImg = CreatePanelImage(throttleRect, "Bg", trackSprite != null ? trackSprite : GetSolidSprite(), new Color(0.10f, 0.16f, 0.24f, 0.78f));
        if (trackSprite != null) bgImg.type = Image.Type.Sliced;
        bgImg.rectTransform.anchorMin = Vector2.zero;
        bgImg.rectTransform.anchorMax = Vector2.one;
        bgImg.rectTransform.offsetMin = Vector2.zero;
        bgImg.rectTransform.offsetMax = Vector2.zero;

        GameObject fillArea = new GameObject("FillArea", typeof(RectTransform));
        fillArea.transform.SetParent(throttleRect, false);
        RectTransform fillAreaRect = fillArea.GetComponent<RectTransform>();
        fillAreaRect.anchorMin = Vector2.zero;
        fillAreaRect.anchorMax = Vector2.one;
        fillAreaRect.offsetMin = new Vector2(6f, 6f);
        fillAreaRect.offsetMax = new Vector2(-6f, -6f);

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

        Sprite handleSprite = Resources.Load<Sprite>("HUD/HUD_ThrottleHandle");
        Image handleImg = CreatePanelImage(handleAreaRect, "Handle", handleSprite != null ? handleSprite : GetSolidSprite(), new Color(0.92f, 0.97f, 1f, 0.96f));
        handleImg.rectTransform.sizeDelta = new Vector2(52f, 20f);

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
        RegisterCustomizable("ThrottleSlider", "THROTTLE SLIDER", throttleRect);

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

        Sprite knobSprite = Resources.Load<Sprite>("HUD/HUD_JoystickKnob");
        Image stickKnob = CreatePanelImage(stickRect, "Knob", knobSprite != null ? knobSprite : GetDiscSprite(), new Color(0.55f, 0.94f, 1f, 0.88f));
        stickKnob.rectTransform.sizeDelta = new Vector2(68f, 68f);
        stickKnob.raycastTarget = false;

        VirtualJoystickPad pad = stickGo.GetComponent<VirtualJoystickPad>();
        pad.Configure(stickKnob.rectTransform, 65f, input =>
        {
            if (_mobileMovement != null) _mobileMovement.SetTouchStick(input);
        });
        RegisterCustomizable("VirtualAimStick", "AIM JOYSTICK", stickRect);

        // Manual Roll Override Left / Right icon buttons above the stick
        Sprite rollLIcon = Resources.Load<Sprite>("HUD/HUD_RollLeftIcon");
        Sprite rollRIcon = Resources.Load<Sprite>("HUD/HUD_RollRightIcon");
        Sprite frameSprite = GetButtonFrameSprite();

        GameObject rollLGo = CreateHoldButton(_root, "RollLeftBtn", rollLIcon != null ? string.Empty : "< ROLL",
            new Vector2(0f, 0f), new Vector2(175f, 382f), new Vector2(84f, 48f),
            frameSprite, new Color(0.12f, 0.20f, 0.30f, 0.82f),
            held => { if (_mobileMovement != null) _mobileMovement.SetManualRoll(held ? 1f : 0f); });
        AttachButtonIcon(rollLGo, rollLIcon, new Color(0.65f, 0.94f, 1f, 0.95f), 32f, false);
        RegisterCustomizable("RollLeftBtn", "ROLL LEFT", rollLGo.GetComponent<RectTransform>());

        GameObject rollRGo = CreateHoldButton(_root, "RollRightBtn", rollRIcon != null ? string.Empty : "ROLL >",
            new Vector2(0f, 0f), new Vector2(275f, 382f), new Vector2(84f, 48f),
            frameSprite, new Color(0.12f, 0.20f, 0.30f, 0.82f),
            held => { if (_mobileMovement != null) _mobileMovement.SetManualRoll(held ? -1f : 0f); });
        AttachButtonIcon(rollRGo, rollRIcon, new Color(0.65f, 0.94f, 1f, 0.95f), 32f, false);
        RegisterCustomizable("RollRightBtn", "ROLL RIGHT", rollRGo.GetComponent<RectTransform>());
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
        RegisterCustomizable("FireButton", "FIRE BUTTON", fireGo.GetComponent<RectTransform>());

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
        RegisterCustomizable("MissileButton", "MISSILE BUTTON", missileGo.GetComponent<RectTransform>());

        // WEP Boost hold button + icon + energy bar
        Sprite wepIcon = Resources.Load<Sprite>("HUD/HUD_WepBoostIcon");
        GameObject wepGo = CreateHoldButton(_root, "WepBoostButton", "WEP", new Vector2(1f, 0f), new Vector2(-115f, 285f), new Vector2(108f, 58f),
            GetButtonFrameSprite(), new Color(0.12f, 0.20f, 0.30f, 0.82f),
            held => { if (_mobileMovement != null) _mobileMovement.SetWepRequested(held); }, out TMP_Text wepLabel);
        _wepBtnImage = wepGo.GetComponent<Image>();
        AttachButtonIcon(wepGo, wepIcon, new Color(1f, 0.76f, 0.25f, 0.96f), 26f, true, wepLabel);

        _wepFill = CreatePanelImage(wepGo.GetComponent<RectTransform>(), "WepFill", GetSolidSprite(), new Color(1f, 0.7f, 0.15f, 0.9f));
        _wepFill.rectTransform.anchorMin = new Vector2(0f, 0f);
        _wepFill.rectTransform.anchorMax = new Vector2(1f, 0f);
        _wepFill.rectTransform.pivot = new Vector2(0.5f, 0f);
        _wepFill.rectTransform.anchoredPosition = new Vector2(0f, 3f);
        _wepFill.rectTransform.sizeDelta = new Vector2(-14f, 5f);
        _wepFill.type = Image.Type.Filled;
        _wepFill.fillMethod = Image.FillMethod.Horizontal;
        _wepFill.raycastTarget = false;
        RegisterCustomizable("WepBoostButton", "WEP BOOST", wepGo.GetComponent<RectTransform>());

        // War Thunder Zoom toggle button
        Sprite zoomIcon = Resources.Load<Sprite>("HUD/HUD_ZoomIcon");
        GameObject zoomGo = CreateClickButton(_root, "ZoomButton", "ZOOM", new Vector2(1f, 0f), new Vector2(-265f, 240f), new Vector2(98f, 54f),
            new Color(0.12f, 0.20f, 0.30f, 0.82f), () =>
            {
                if (CameraManager.Instance != null) CameraManager.Instance.ToggleZoom();
            });
        _zoomBtnImage = zoomGo.GetComponent<Image>();
        AttachButtonIcon(zoomGo, zoomIcon, new Color(0.65f, 0.94f, 1f, 0.95f), 24f, true, zoomGo.GetComponentInChildren<TMP_Text>());
        RegisterCustomizable("ZoomButton", "ZOOM BUTTON", zoomGo.GetComponent<RectTransform>());
    }

    private void BuildTopUtilityControls()
    {
        // Positioned neatly left of the Top-Right CornerRadar (-28, -28, size 210)
        Sprite camIcon = Resources.Load<Sprite>("HUD/HUD_CameraIcon");
        GameObject camGo = CreateClickButton(_root, "CameraToggleButton", "CAM", new Vector2(1f, 1f), new Vector2(-290f, -44f), new Vector2(88f, 48f),
            new Color(0.12f, 0.20f, 0.30f, 0.82f), () =>
            {
                if (CameraManager.Instance != null) CameraManager.Instance.TogglePlayerCamera();
            });
        AttachButtonIcon(camGo, camIcon, new Color(0.65f, 0.94f, 1f, 0.95f), 22f, true, camGo.GetComponentInChildren<TMP_Text>());
        RegisterCustomizable("CameraToggleButton", "CAMERA BUTTON", camGo.GetComponent<RectTransform>());

        _touchIconSprite = Resources.Load<Sprite>("HUD/HUD_TouchIcon");
        _gyroIconSprite = Resources.Load<Sprite>("HUD/HUD_GyroIcon");
        GameObject gyroGo = CreateClickButton(_root, "SteeringModeButton", "TOUCH", new Vector2(1f, 1f), new Vector2(-386f, -44f), new Vector2(96f, 48f),
            new Color(0.12f, 0.20f, 0.30f, 0.82f), () =>
            {
                MobileControlSettings.Mode = MobileControlSettings.SteeringMode.Touch == MobileControlSettings.Mode
                    ? MobileControlSettings.SteeringMode.Gyro
                    : MobileControlSettings.SteeringMode.Touch;
            });
        _gyroBtnImage = gyroGo.GetComponent<Image>();
        _gyroBtnLabel = gyroGo.GetComponentInChildren<TMP_Text>();
        _gyroIconImage = AttachButtonIcon(gyroGo, _touchIconSprite, new Color(0.65f, 0.94f, 1f, 0.95f), 22f, true, _gyroBtnLabel);
        RegisterCustomizable("SteeringModeButton", "STEERING MODE", gyroGo.GetComponent<RectTransform>());

        Sprite recenterIcon = Resources.Load<Sprite>("HUD/HUD_RecenterIcon");
        _recenterButtonGo = CreateClickButton(_root, "RecenterGyroButton", "CENTER", new Vector2(1f, 1f), new Vector2(-386f, -98f), new Vector2(96f, 42f),
            new Color(0.18f, 0.42f, 0.56f, 0.85f), () =>
            {
                if (_mobileMovement != null) _mobileMovement.RecenterGyro();
            });
        AttachButtonIcon(_recenterButtonGo, recenterIcon, new Color(0.75f, 0.96f, 1f, 0.95f), 20f, true, _recenterButtonGo.GetComponentInChildren<TMP_Text>());
        RegisterCustomizable("RecenterGyroButton", "RECENTER GYRO", _recenterButtonGo.GetComponent<RectTransform>());

        Sprite autoIcon = Resources.Load<Sprite>("HUD/HUD_AutoFireIcon");
        GameObject autoGo = CreateClickButton(_root, "AutoFireButton", "AUTO", new Vector2(1f, 1f), new Vector2(-488f, -44f), new Vector2(92f, 48f),
            new Color(0.12f, 0.20f, 0.30f, 0.82f), () =>
            {
                MobileControlSettings.AutoFire = !MobileControlSettings.AutoFire;
            });
        _autoFireBtnImage = autoGo.GetComponent<Image>();
        AttachButtonIcon(autoGo, autoIcon, new Color(0.65f, 0.94f, 1f, 0.95f), 22f, true, autoGo.GetComponentInChildren<TMP_Text>());
        RegisterCustomizable("AutoFireButton", "AUTO-FIRE", autoGo.GetComponent<RectTransform>());

        _pauseIconSprite = Resources.Load<Sprite>("HUD/HUD_PauseIcon");
        _playIconSprite = Resources.Load<Sprite>("HUD/HUD_PlayIcon");
        GameObject pauseGo = CreateClickButton(_root, "PauseButton", "PAUSE", new Vector2(1f, 1f), new Vector2(-290f, -98f), new Vector2(88f, 42f),
            new Color(0.16f, 0.20f, 0.28f, 0.85f), () =>
            {
                if (GameManager.Instance != null) GameManager.Instance.TogglePause();
            });
        _pauseLabel = pauseGo.GetComponentInChildren<TMP_Text>();
        _pauseIconImage = AttachButtonIcon(pauseGo, _pauseIconSprite, new Color(0.85f, 0.94f, 1f, 0.95f), 18f, true, _pauseLabel);
        RegisterCustomizable("PauseButton", "PAUSE BUTTON", pauseGo.GetComponent<RectTransform>());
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
        if (sprite == _buttonFrameSprite && sprite != null) img.type = Image.Type.Sliced;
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
        Sprite frame = GetButtonFrameSprite();
        img.sprite = frame;
        if (frame == _buttonFrameSprite && frame != null) img.type = Image.Type.Sliced;
        img.color = color;

        Button btn = go.GetComponent<Button>();
        btn.onClick.AddListener(() => onClick?.Invoke());

        CreateLabel(rect, "Label", label, 13f, Vector2.zero, size);
        return go;
    }

    private static Image AttachButtonIcon(GameObject buttonGo, Sprite iconSprite, Color iconColor, float iconSize, bool hasMicroLabel, TMP_Text label = null)
    {
        if (buttonGo == null || iconSprite == null) return null;
        RectTransform btnRect = buttonGo.GetComponent<RectTransform>();
        Image iconImg = CreatePanelImage(btnRect, "Icon", iconSprite, iconColor);
        iconImg.preserveAspect = true;
        iconImg.raycastTarget = false;
        iconImg.rectTransform.anchorMin = new Vector2(0.5f, 0.5f);
        iconImg.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
        iconImg.rectTransform.pivot = new Vector2(0.5f, 0.5f);
        iconImg.rectTransform.sizeDelta = new Vector2(iconSize, iconSize);

        if (hasMicroLabel && label != null)
        {
            iconImg.rectTransform.anchoredPosition = new Vector2(0f, 7f);
            label.fontSize = 10.5f;
            label.rectTransform.anchoredPosition = new Vector2(0f, -13f);
            label.color = new Color(0.88f, 0.96f, 1f, 0.92f);
        }
        else
        {
            iconImg.rectTransform.anchoredPosition = Vector2.zero;
        }
        return iconImg;
    }

    private static Sprite GetButtonFrameSprite()
    {
        if (_buttonFrameSprite == null)
        {
            _buttonFrameSprite = Resources.Load<Sprite>("HUD/HUD_ButtonFrame");
        }
        return _buttonFrameSprite != null ? _buttonFrameSprite : GetSolidSprite();
    }

    private static Image CreatePanelImage(RectTransform parent, string name, Sprite sprite, Color color)
    {
        GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image));
        go.transform.SetParent(parent, false);
        Image img = go.GetComponent<Image>();
        img.sprite = sprite;
        if (sprite == _buttonFrameSprite && sprite != null) img.type = Image.Type.Sliced;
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
