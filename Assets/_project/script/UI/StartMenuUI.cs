using System;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Fullscreen Start Menu & Settings Menu (Audio, Controls, Graphics) + Pause Menu overlay.
/// </summary>
public class StartMenuUI : MonoBehaviour
{
    public static StartMenuUI ActiveInstance { get; private set; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStaticState()
    {
        ActiveInstance = null;
    }

    private Canvas _canvas;
    private RectTransform _overlayRoot;
    private GameObject _mainPanel;
    private GameObject _missionSelectPanel;
    private GameObject _settingsPanel;
    private GameObject _pausePanel;
    private GameObject _exitConfirmPanel;

    private TMP_Text _playBtnLabel;
    private TMP_Text _selectedMissionTitle;
    private TMP_Text _selectedMissionBriefing;
    private TMP_Text _campaignStarsLabel;
    private Button _launchMissionBtn;
    private int _selectedMissionNumber = 1;
    private readonly Image[] _missionCardBgs = new Image[MissionCatalog.Count];
    private readonly Image[,] _missionCardStars = new Image[MissionCatalog.Count, 3];
    private readonly GameObject[] _missionLockIcons = new GameObject[MissionCatalog.Count];
    private Slider _masterSlider, _musicSlider, _sfxSlider, _touchSensSlider, _gyroSensSlider, _desktopSensSlider, _pauseSensSlider;
    private TMP_Text _masterVal, _musicVal, _sfxVal, _touchSensVal, _gyroSensVal, _desktopSensVal, _pauseSensVal;
    private TMP_Text _steeringLabel, _invertLabel, _autoFireLabel, _cameraLabel, _qualityLabel, _fpsLabel, _vsyncLabel, _fullscreenLabel;
    private bool _openedFromPause;
    private bool _initialized;
    private bool _isLoadingGameplayScene;
    private MobileHUDUI _activePreviewHud;
    private KeybindCustomizerUI _keybindCustomizer;
    private bool _reopenSettingsAfterHudEdit;
    private GameObject _pauseCustomizeBtnGo;
    private TMP_Text _pauseCustomizeBtnLabel;

    private static Sprite _solidSprite;

    public bool IsMenuOpen => (_overlayRoot != null && _overlayRoot.gameObject.activeSelf);
    public bool IsExitConfirmOpen => (_exitConfirmPanel != null && _exitConfirmPanel.activeSelf);

    private void Awake()
    {
        ActiveInstance = this;
    }

    private void Start()
    {
        if (!_initialized && UIManager.Instance == null)
        {
            Initialize(GetComponentInParent<Canvas>(), true);
        }
    }

    public void Initialize(Canvas canvas, bool showOnStart)
    {
        _initialized = true;
        _canvas = canvas != null ? canvas : GetComponentInParent<Canvas>();
        GameSettings.ApplyAll();
        EnsureVisuals();

        if (CampaignProgress.PendingMissionNumber > 0)
        {
            int missionToLaunch = CampaignProgress.PendingMissionNumber;
            CampaignProgress.PendingMissionNumber = 0;
            LaunchMission(missionToLaunch);
            return;
        }

        if (showOnStart)
        {
            if (MissionManager.Instance == null && MusicManager.Instance != null)
            {
                MusicManager.Instance.PlayPatrolMusic();
            }
            ShowStartMenu();
        }
        else
        {
            HideAllMenus();
        }
    }

    private void OnEnable()
    {
        ActiveInstance = this;
        if (GameManager.Instance != null)
        {
            GameManager.Instance.PauseChanged += OnPauseChanged;
        }
    }

    private void OnDisable()
    {
        if (ActiveInstance == this) ActiveInstance = null;
        if (GameManager.Instance != null)
        {
            GameManager.Instance.PauseChanged -= OnPauseChanged;
        }
    }

    private void Update()
    {
        // During active gameplay/pause, GameManager drives Pause/Back to avoid same-frame toggle races.
        if (GameManager.Instance != null && !GameManager.Instance.IsInStartMenu) return;

        if (GameManager.WasBackPressedThisFrame())
        {
            HandleBackInput();
        }
    }

    public bool HandleBackInput()
    {
        if (_isLoadingGameplayScene) return false;
        EnsureVisuals();

        if (_keybindCustomizer != null && _keybindCustomizer.IsOpen)
        {
            if (!_keybindCustomizer.IsRebinding)
            {
                _keybindCustomizer.Close();
            }
            return true;
        }

        if (_activePreviewHud != null && _activePreviewHud.IsEditingLayout)
        {
            _activePreviewHud.CancelLayoutEditMode();
            return true;
        }
        MobileHUDUI sceneHud = FindAnyObjectByType<MobileHUDUI>();
        if (sceneHud != null && sceneHud.IsEditingLayout)
        {
            sceneHud.CancelLayoutEditMode();
            return true;
        }

        if (_exitConfirmPanel != null && _exitConfirmPanel.activeSelf)
        {
            HideExitConfirm();
            return true;
        }

        if (_settingsPanel != null && _settingsPanel.activeSelf)
        {
            _settingsPanel.SetActive(false);
            if (_openedFromPause && _pausePanel != null) _pausePanel.SetActive(true);
            else if (_mainPanel != null) _mainPanel.SetActive(true);
            return true;
        }

        if (_missionSelectPanel != null && _missionSelectPanel.activeSelf)
        {
            ShowStartMenu();
            return true;
        }

        if (_pausePanel != null && _pausePanel.activeSelf)
        {
            if (GameManager.Instance != null) GameManager.Instance.SetPaused(false);
            return true;
        }

        if (_mainPanel != null && _mainPanel.activeSelf)
        {
            ShowExitConfirm();
            return true;
        }

        return false;
    }

    public void ShowExitConfirm()
    {
        EnsureVisuals();
        if (_overlayRoot != null) _overlayRoot.gameObject.SetActive(true);
        if (_exitConfirmPanel != null) _exitConfirmPanel.SetActive(true);
    }

    public void HideExitConfirm()
    {
        if (_exitConfirmPanel != null) _exitConfirmPanel.SetActive(false);
    }

    private static void QuitApplication()
    {
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

    private void OnPauseChanged(bool isPaused)
    {
        if (GameManager.Instance != null && (GameManager.Instance.IsInStartMenu || GameManager.Instance.IsMissionEnded)) return;
        if (isPaused)
        {
            ShowPauseMenu();
        }
        else
        {
            HideAllMenus();
        }
    }

    public void ShowStartMenu()
    {
        EnsureVisuals();
        _openedFromPause = false;
        _overlayRoot.gameObject.SetActive(true);
        _mainPanel.SetActive(true);
        _missionSelectPanel.SetActive(false);
        _settingsPanel.SetActive(false);
        _pausePanel.SetActive(false);
        if (_exitConfirmPanel != null) _exitConfirmPanel.SetActive(false);

        if (GameManager.Instance != null)
        {
            GameManager.Instance.SetStartMenuOpen(true);
        }
    }

    public void OpenMissionSelect()
    {
        EnsureVisuals();
        _overlayRoot.gameObject.SetActive(true);
        _mainPanel.SetActive(false);
        _settingsPanel.SetActive(false);
        _pausePanel.SetActive(false);
        if (_exitConfirmPanel != null) _exitConfirmPanel.SetActive(false);
        _missionSelectPanel.SetActive(true);
        SelectMission(Mathf.Clamp(CampaignProgress.HighestUnlockedMission, 1, MissionCatalog.Count));
        RefreshMissionCards();
    }

    public void ShowPauseMenu()
    {
        EnsureVisuals();
        _openedFromPause = true;
        _overlayRoot.gameObject.SetActive(true);
        _mainPanel.SetActive(false);
        _missionSelectPanel.SetActive(false);
        _settingsPanel.SetActive(false);
        if (_exitConfirmPanel != null) _exitConfirmPanel.SetActive(false);
        _pausePanel.SetActive(true);
        if (_pauseCustomizeBtnGo != null)
        {
            _pauseCustomizeBtnGo.SetActive(true);
            if (_pauseCustomizeBtnLabel != null)
            {
                _pauseCustomizeBtnLabel.text = MobileControlSettings.IsMobileInputActive ? "CUSTOMIZE HUD" : "KEYBINDINGS";
            }
        }
        RefreshSettingsValues();
    }

    public void OpenSettings(bool fromPause)
    {
        EnsureVisuals();
        _openedFromPause = fromPause;
        _overlayRoot.gameObject.SetActive(true);
        _mainPanel.SetActive(false);
        _missionSelectPanel.SetActive(false);
        _pausePanel.SetActive(false);
        if (_exitConfirmPanel != null) _exitConfirmPanel.SetActive(false);
        _settingsPanel.SetActive(true);
        RefreshSettingsValues();
    }

    public void HideAllMenus()
    {
        if (_keybindCustomizer != null && _keybindCustomizer.IsOpen)
        {
            _keybindCustomizer.Close();
        }
        if (_exitConfirmPanel != null)
        {
            _exitConfirmPanel.SetActive(false);
        }
        if (_overlayRoot != null)
        {
            _overlayRoot.gameObject.SetActive(false);
        }
    }

    private void OnPlayClicked()
    {
        OpenMissionSelect();
    }

    public void LaunchMission(int missionNumber)
    {
        if (_isLoadingGameplayScene) return;

        if (MissionManager.Instance == null)
        {
            _isLoadingGameplayScene = true;
            CampaignProgress.PendingMissionNumber = missionNumber;
            Time.timeScale = 1f;
            if (_launchMissionBtn != null)
            {
                _launchMissionBtn.interactable = false;
                TMP_Text lbl = _launchMissionBtn.GetComponentInChildren<TMP_Text>(true);
                if (lbl != null) lbl.text = "LOADING...";
            }
            if (SceneUtility.GetBuildIndexByScenePath("Assets/_project/Scenes/Main.unity") >= 0)
            {
                SceneManager.LoadSceneAsync("Main");
            }
            else if (SceneManager.sceneCountInBuildSettings > 1)
            {
                SceneManager.LoadSceneAsync(1);
            }
            else
            {
                SceneManager.LoadSceneAsync(0);
            }
            return;
        }

        HideAllMenus();
        if (CameraManager.Instance != null)
        {
            CameraManager.Instance.ApplyPreferredPlayerCamera(GameSettings.DefaultCameraIndex);
        }
        if (GameManager.Instance != null)
        {
            GameManager.Instance.SetStartMenuOpen(false);
        }
        MissionManager.Instance.StartMission(missionNumber);
    }

    private void EnsureVisuals()
    {
        if (_overlayRoot != null) return;
        if (FindAnyObjectByType<EventSystem>() == null)
        {
            new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
        }

        GameObject rootGo = new GameObject("StartMenuOverlay", typeof(RectTransform), typeof(Image));
        rootGo.transform.SetParent(transform, false);
        _overlayRoot = rootGo.GetComponent<RectTransform>();
        _overlayRoot.anchorMin = Vector2.zero;
        _overlayRoot.anchorMax = Vector2.one;
        _overlayRoot.offsetMin = Vector2.zero;
        _overlayRoot.offsetMax = Vector2.zero;

        Image backdrop = rootGo.GetComponent<Image>();
        Sprite bgSprite = Resources.Load<Sprite>("UI/Menu_Backdrop");
        backdrop.sprite = bgSprite != null ? bgSprite : GetSolidSprite();
        backdrop.color = bgSprite != null ? Color.white : new Color(0.03f, 0.05f, 0.1f, 0.96f);
        backdrop.preserveAspect = false;
        backdrop.raycastTarget = false;

        // Safe-area inner container for menu panels
        GameObject safeGo = new GameObject("MenuSafeContent", typeof(RectTransform), typeof(SafeAreaFitter));
        safeGo.transform.SetParent(_overlayRoot, false);
        RectTransform safeRect = safeGo.GetComponent<RectTransform>();
        safeRect.anchorMin = Vector2.zero;
        safeRect.anchorMax = Vector2.one;
        safeRect.offsetMin = Vector2.zero;
        safeRect.offsetMax = Vector2.zero;
        safeGo.GetComponent<SafeAreaFitter>().ApplySafeArea();

        BuildMainPanel(safeRect);
        BuildMissionSelectPanel(safeRect);
        BuildSettingsPanel(safeRect);
        BuildPausePanel(safeRect);
        BuildExitConfirmPanel(_overlayRoot);
    }

    private void BuildMissionSelectPanel(RectTransform parent)
    {
        _missionSelectPanel = new GameObject("MissionSelectPanel", typeof(RectTransform), typeof(Image));
        _missionSelectPanel.transform.SetParent(parent, false);
        RectTransform rect = _missionSelectPanel.GetComponent<RectTransform>();
        rect.anchorMin = new Vector2(0.5f, 0.5f);
        rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.sizeDelta = new Vector2(960f, 540f);
        Image bg = _missionSelectPanel.GetComponent<Image>();
        bg.sprite = GetSolidSprite();
        bg.color = new Color(0.04f, 0.07f, 0.13f, 0.94f);

        CreateText(rect, "Header", "SELECT MISSION", 28f, FontStyles.Bold, new Vector2(0f, 1f), new Vector2(28f, -32f), new Vector2(360f, 40f), TextAlignmentOptions.MidlineLeft, new Color(0.55f, 0.92f, 1f, 1f)).rectTransform.pivot = new Vector2(0f, 0.5f);
        _campaignStarsLabel = CreateText(rect, "TotalStars", "0 / 36 STARS", 18f, FontStyles.Bold, new Vector2(1f, 1f), new Vector2(-28f, -32f), new Vector2(220f, 32f), TextAlignmentOptions.MidlineRight, new Color(1f, 0.84f, 0.25f, 1f));
        _campaignStarsLabel.rectTransform.pivot = new Vector2(1f, 0.5f);

        Sprite lockSprite = Resources.Load<Sprite>("UI/Menu_LockIcon");
        Sprite starEmpty = Resources.Load<Sprite>("UI/Menu_StarEmpty");

        for (int i = 0; i < MissionCatalog.Count; i++)
        {
            MissionDefinition def = MissionCatalog.All[i];
            int col = i % 6;
            int row = i / 6;
            float x = -375f + (col * 150f);
            float y = 104f - (row * 140f);

            int missionNum = def.MissionNumber;
            GameObject cardGo = new GameObject($"MissionCard_{missionNum}", typeof(RectTransform), typeof(Image), typeof(Button));
            cardGo.transform.SetParent(rect, false);
            RectTransform cRect = cardGo.GetComponent<RectTransform>();
            cRect.anchorMin = new Vector2(0.5f, 0.5f);
            cRect.anchorMax = new Vector2(0.5f, 0.5f);
            cRect.pivot = new Vector2(0.5f, 0.5f);
            cRect.anchoredPosition = new Vector2(x, y);
            cRect.sizeDelta = new Vector2(142f, 126f);

            Image cardBg = cardGo.GetComponent<Image>();
            cardBg.sprite = GetSolidSprite();
            _missionCardBgs[i] = cardBg;

            Button btn = cardGo.GetComponent<Button>();
            btn.targetGraphic = cardBg;
            btn.onClick.AddListener(() => SelectMission(missionNum));

            CreateText(cRect, "Num", $"{def.ActLabel}  M{missionNum}", 12f, FontStyles.Bold, new Vector2(0.5f, 1f), new Vector2(0f, -14f), new Vector2(136f, 20f), TextAlignmentOptions.Center, new Color(0.55f, 0.92f, 1f, 0.9f));
            CreateText(cRect, "Title", def.Title, 14f, FontStyles.Bold, new Vector2(0.5f, 0.5f), new Vector2(0f, 8f), new Vector2(132f, 44f), TextAlignmentOptions.Center, Color.white);

            for (int s = 0; s < 3; s++)
            {
                Image st = CreateImage(cRect, $"Star_{s}", starEmpty != null ? starEmpty : GetSolidSprite(), new Vector2(0.5f, 0f), new Vector2((s - 1) * 26f, 20f), new Vector2(20f, 20f), Color.white);
                st.preserveAspect = true;
                _missionCardStars[i, s] = st;
            }

            GameObject lockGo = new GameObject("LockOverlay", typeof(RectTransform), typeof(Image));
            lockGo.transform.SetParent(cRect, false);
            RectTransform lRect = lockGo.GetComponent<RectTransform>();
            lRect.anchorMin = Vector2.zero;
            lRect.anchorMax = Vector2.one;
            lRect.offsetMin = Vector2.zero;
            lRect.offsetMax = Vector2.zero;
            Image lockBg = lockGo.GetComponent<Image>();
            lockBg.sprite = GetSolidSprite();
            lockBg.color = new Color(0.02f, 0.03f, 0.06f, 0.72f);
            if (lockSprite != null)
            {
                CreateImage(lRect, "LockIcon", lockSprite, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(36f, 36f), new Color(0.8f, 0.85f, 0.92f, 0.85f)).preserveAspect = true;
            }
            _missionLockIcons[i] = lockGo;
        }

        _selectedMissionTitle = CreateText(rect, "SelectedTitle", "MISSION 1", 19f, FontStyles.Bold, new Vector2(0f, 0f), new Vector2(28f, 96f), new Vector2(540f, 28f), TextAlignmentOptions.MidlineLeft, new Color(0.55f, 0.92f, 1f, 1f));
        _selectedMissionTitle.rectTransform.pivot = new Vector2(0f, 0.5f);
        _selectedMissionBriefing = CreateText(rect, "SelectedBriefing", "", 14f, FontStyles.Normal, new Vector2(0f, 0f), new Vector2(28f, 58f), new Vector2(540f, 44f), TextAlignmentOptions.TopLeft, new Color(0.88f, 0.94f, 1f, 0.95f));
        _selectedMissionBriefing.rectTransform.pivot = new Vector2(0f, 0.5f);

        CreateMenuButton(rect, "BackBtn", "BACK", null, new Vector2(1f, 0f), new Vector2(-245f, 46f), new Vector2(130f, 48f),
            new Color(0.2f, 0.24f, 0.34f, 0.95f), ShowStartMenu, out _);

        GameObject launchGo = CreateMenuButton(rect, "LaunchBtn", "LAUNCH", Resources.Load<Sprite>("UI/Menu_PlayIcon"), new Vector2(1f, 0f), new Vector2(-105f, 46f), new Vector2(160f, 48f),
            new Color(0.12f, 0.56f, 0.82f, 0.96f), () => LaunchMission(_selectedMissionNumber), out _);
        _launchMissionBtn = launchGo.GetComponent<Button>();

        _missionSelectPanel.SetActive(false);
    }

    private void SelectMission(int missionNumber)
    {
        _selectedMissionNumber = Mathf.Clamp(missionNumber, 1, MissionCatalog.Count);
        MissionDefinition def = MissionCatalog.Get(_selectedMissionNumber);
        bool unlocked = CampaignProgress.IsUnlocked(_selectedMissionNumber);

        if (_selectedMissionTitle != null)
        {
            _selectedMissionTitle.text = $"MISSION {def.MissionNumber}: {def.Title.ToUpperInvariant()}";
        }
        if (_selectedMissionBriefing != null)
        {
            _selectedMissionBriefing.text = unlocked
                ? def.Briefing
                : $"LOCKED — Complete Mission {def.MissionNumber - 1} to unlock.";
        }
        if (_launchMissionBtn != null)
        {
            _launchMissionBtn.interactable = unlocked;
        }
        RefreshMissionCards();
    }

    private void RefreshMissionCards()
    {
        Sprite filled = Resources.Load<Sprite>("UI/Menu_StarFilled");
        Sprite empty = Resources.Load<Sprite>("UI/Menu_StarEmpty");

        if (_campaignStarsLabel != null)
        {
            _campaignStarsLabel.text = $"{CampaignProgress.TotalStarsEarned} / {MissionCatalog.Count * 3} STARS";
        }

        for (int i = 0; i < MissionCatalog.Count; i++)
        {
            int num = i + 1;
            bool unlocked = CampaignProgress.IsUnlocked(num);
            bool selected = num == _selectedMissionNumber;
            int stars = CampaignProgress.GetStars(num);

            if (_missionCardBgs[i] != null)
            {
                _missionCardBgs[i].color = selected
                    ? new Color(0.16f, 0.44f, 0.68f, 0.96f)
                    : (unlocked ? new Color(0.1f, 0.16f, 0.26f, 0.92f) : new Color(0.06f, 0.09f, 0.14f, 0.85f));
            }
            if (_missionLockIcons[i] != null)
            {
                _missionLockIcons[i].SetActive(!unlocked);
            }
            for (int s = 0; s < 3; s++)
            {
                if (_missionCardStars[i, s] == null) continue;
                bool earned = s < stars;
                _missionCardStars[i, s].sprite = earned ? (filled != null ? filled : GetSolidSprite()) : (empty != null ? empty : GetSolidSprite());
                _missionCardStars[i, s].color = earned ? new Color(1f, 0.84f, 0.22f, 1f) : new Color(0.45f, 0.55f, 0.68f, 0.4f);
            }
        }
    }

    private void BuildMainPanel(RectTransform parent)
    {
        _mainPanel = new GameObject("MainPanel", typeof(RectTransform));
        _mainPanel.transform.SetParent(parent, false);
        RectTransform rect = _mainPanel.GetComponent<RectTransform>();
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;

        // Left-side emblem + title
        Sprite emblemSprite = Resources.Load<Sprite>("UI/Menu_Emblem");
        if (emblemSprite != null)
        {
            Image emblem = CreateImage(rect, "Emblem", emblemSprite, new Vector2(0f, 1f), new Vector2(88f, -72f), new Vector2(86f, 86f), new Color(0.55f, 0.92f, 1f, 0.95f));
            emblem.preserveAspect = true;
        }

        TMP_Text title = CreateText(rect, "Title", "STARFALL", 52f, FontStyles.Bold, new Vector2(0f, 1f), new Vector2(148f, -66f), new Vector2(560f, 64f), TextAlignmentOptions.MidlineLeft, Color.white);
        title.rectTransform.pivot = new Vector2(0f, 0.5f);

        TMP_Text subtitle = CreateText(rect, "Subtitle", "TACTICAL SPACE INTERCEPTOR", 17f, FontStyles.Bold, new Vector2(0f, 1f), new Vector2(150f, -112f), new Vector2(560f, 30f), TextAlignmentOptions.MidlineLeft, new Color(0.45f, 0.88f, 1f, 0.9f));
        subtitle.rectTransform.pivot = new Vector2(0f, 0.5f);

        // Main menu buttons on dark left side
        Sprite playIcon = Resources.Load<Sprite>("UI/Menu_PlayIcon");
        Sprite settingsIcon = Resources.Load<Sprite>("UI/Menu_SettingsIcon");

        CreateMenuButton(rect, "PlayButton", "PLAY", playIcon, new Vector2(0f, 0.5f), new Vector2(72f, 24f), new Vector2(300f, 70f),
            new Color(0.12f, 0.52f, 0.78f, 0.92f), OnPlayClicked, out _playBtnLabel);

        CreateMenuButton(rect, "SettingsButton", "SETTINGS", settingsIcon, new Vector2(0f, 0.5f), new Vector2(72f, -64f), new Vector2(300f, 64f),
            new Color(0.12f, 0.18f, 0.28f, 0.88f), () => OpenSettings(false), out _);

        Sprite quitIcon = Resources.Load<Sprite>("UI/Menu_QuitIcon");
        CreateMenuButton(rect, "QuitButton", "EXIT", quitIcon, new Vector2(0f, 0.5f), new Vector2(72f, -146f), new Vector2(300f, 54f),
            new Color(0.28f, 0.12f, 0.16f, 0.9f), ShowExitConfirm, out _);
    }

    private void BuildSettingsPanel(RectTransform parent)
    {
        _settingsPanel = new GameObject("SettingsPanel", typeof(RectTransform), typeof(Image));
        _settingsPanel.transform.SetParent(parent, false);
        RectTransform panelRect = _settingsPanel.GetComponent<RectTransform>();
        panelRect.anchorMin = new Vector2(0.5f, 0.5f);
        panelRect.anchorMax = new Vector2(0.5f, 0.5f);
        panelRect.pivot = new Vector2(0.5f, 0.5f);
        panelRect.sizeDelta = new Vector2(760f, 580f);
        Image panelBg = _settingsPanel.GetComponent<Image>();
        panelBg.sprite = GetSolidSprite();
        panelBg.color = new Color(0.05f, 0.08f, 0.14f, 0.94f);

        CreateText(panelRect, "Header", "SETTINGS", 28f, FontStyles.Bold, new Vector2(0.5f, 1f), new Vector2(0f, -28f), new Vector2(400f, 40f), TextAlignmentOptions.Center, new Color(0.55f, 0.92f, 1f, 1f));

        // Left Column: Audio & Graphics
        float leftX = -180f;
        CreateText(panelRect, "AudioHeader", "AUDIO", 16f, FontStyles.Bold, new Vector2(0.5f, 1f), new Vector2(leftX, -74f), new Vector2(300f, 24f), TextAlignmentOptions.MidlineLeft, new Color(0.75f, 0.92f, 1f, 0.9f));
        (_masterSlider, _masterVal) = CreateSliderRow(panelRect, "Master Volume", new Vector2(leftX, -108f), v => { GameSettings.MasterVolume = v; RefreshSettingsValues(); });
        (_musicSlider, _musicVal) = CreateSliderRow(panelRect, "Music Volume", new Vector2(leftX, -152f), v => { GameSettings.MusicVolume = v; RefreshSettingsValues(); });
        (_sfxSlider, _sfxVal) = CreateSliderRow(panelRect, "SFX Volume", new Vector2(leftX, -196f), v => { GameSettings.SfxVolume = v; RefreshSettingsValues(); });

        CreateText(panelRect, "GfxHeader", "GRAPHICS", 16f, FontStyles.Bold, new Vector2(0.5f, 1f), new Vector2(leftX, -244f), new Vector2(300f, 24f), TextAlignmentOptions.MidlineLeft, new Color(0.75f, 0.92f, 1f, 0.9f));
        _qualityLabel = CreateToggleRow(panelRect, "Quality", new Vector2(leftX, -282f), () =>
        {
            int count = Mathf.Max(1, QualitySettings.names.Length);
            GameSettings.QualityIndex = (GameSettings.QualityIndex + 1) % count;
            RefreshSettingsValues();
        });
        _fpsLabel = CreateToggleRow(panelRect, "Frame Rate", new Vector2(leftX, -328f), () =>
        {
            if (Application.isMobilePlatform)
            {
                GameSettings.TargetFps = GameSettings.TargetFps == 60 ? 30 : 60;
            }
            else
            {
                GameSettings.TargetFps = GameSettings.TargetFps switch
                {
                    60 => 120,
                    120 => 144,
                    144 => 0,
                    _ => 60
                };
            }
            RefreshSettingsValues();
        });
        if (!Application.isMobilePlatform)
        {
            _vsyncLabel = CreateToggleRow(panelRect, "VSync", new Vector2(leftX, -374f), () =>
            {
                GameSettings.VSyncEnabled = !GameSettings.VSyncEnabled;
                RefreshSettingsValues();
            });
            _fullscreenLabel = CreateToggleRow(panelRect, "Window", new Vector2(leftX, -420f), () =>
            {
                GameSettings.Fullscreen = !GameSettings.Fullscreen;
                RefreshSettingsValues();
            });
        }

        // Right Column: Controls & Camera
        float rightX = 180f;
        CreateText(panelRect, "CtrlHeader", "CONTROLS & CAMERA", 16f, FontStyles.Bold, new Vector2(0.5f, 1f), new Vector2(rightX, -74f), new Vector2(300f, 24f), TextAlignmentOptions.MidlineLeft, new Color(0.75f, 0.92f, 1f, 0.9f));
        if (MobileControlSettings.IsMobileInputActive)
        {
            _steeringLabel = CreateToggleRow(panelRect, "Steering", new Vector2(rightX, -112f), () =>
            {
                MobileControlSettings.Mode = MobileControlSettings.Mode == MobileControlSettings.SteeringMode.Touch
                    ? MobileControlSettings.SteeringMode.Gyro
                    : MobileControlSettings.SteeringMode.Touch;
                RefreshSettingsValues();
            });
            (_touchSensSlider, _touchSensVal) = CreateSliderRow(panelRect, "Touch Sens", new Vector2(rightX, -158f), v =>
            {
                MobileControlSettings.TouchSensitivity = Mathf.Lerp(MobileControlSettings.TouchSensMin, MobileControlSettings.TouchSensMax, v);
                RefreshSettingsValues();
            });
            (_gyroSensSlider, _gyroSensVal) = CreateSliderRow(panelRect, "Gyro Sens", new Vector2(rightX, -204f), v =>
            {
                MobileControlSettings.GyroSensitivity = Mathf.Lerp(MobileControlSettings.GyroSensMin, MobileControlSettings.GyroSensMax, v);
                RefreshSettingsValues();
            });
            _invertLabel = CreateToggleRow(panelRect, "Invert Pitch", new Vector2(rightX, -254f), () =>
            {
                MobileControlSettings.InvertPitch = !MobileControlSettings.InvertPitch;
                RefreshSettingsValues();
            });
            _autoFireLabel = CreateToggleRow(panelRect, "Auto-Fire", new Vector2(rightX, -300f), () =>
            {
                MobileControlSettings.AutoFire = !MobileControlSettings.AutoFire;
                RefreshSettingsValues();
            });
            _cameraLabel = CreateToggleRow(panelRect, "Start View", new Vector2(rightX, -346f), () =>
            {
                GameSettings.DefaultCameraIndex = GameSettings.DefaultCameraIndex == 0 ? 1 : 0;
                RefreshSettingsValues();
            });
            CreateToggleRow(panelRect, "Android HUD", new Vector2(rightX, -392f), () => OpenHudCustomizer(fromSettings: true)).text = "CUSTOMIZE";
        }
        else
        {
            (_desktopSensSlider, _desktopSensVal) = CreateSliderRow(panelRect, "Mouse Sens", new Vector2(rightX, -112f), v =>
            {
                GameSettings.DesktopSensitivity = Mathf.Lerp(GameSettings.DesktopSensMin, GameSettings.DesktopSensMax, v);
                RefreshSettingsValues();
            });
            _invertLabel = CreateToggleRow(panelRect, "Invert Pitch", new Vector2(rightX, -162f), () =>
            {
                GameSettings.DesktopInvertPitch = !GameSettings.DesktopInvertPitch;
                RefreshSettingsValues();
            });
            _autoFireLabel = CreateToggleRow(panelRect, "Auto-Fire", new Vector2(rightX, -210f), () =>
            {
                GameSettings.DesktopAutoFire = !GameSettings.DesktopAutoFire;
                RefreshSettingsValues();
            });
            _cameraLabel = CreateToggleRow(panelRect, "Start View", new Vector2(rightX, -258f), () =>
            {
                GameSettings.DefaultCameraIndex = GameSettings.DefaultCameraIndex == 0 ? 1 : 0;
                RefreshSettingsValues();
            });
            CreateToggleRow(panelRect, "Keybindings", new Vector2(rightX, -306f), () => OpenKeybindCustomizer(fromSettings: true)).text = "CUSTOMIZE";
        }

        // Bottom Actions
        CreateMenuButton(panelRect, "ResetBtn", "RESET", null, new Vector2(0.5f, 0f), new Vector2(-130f, 38f), new Vector2(180f, 46f),
            new Color(0.28f, 0.16f, 0.18f, 0.9f), () =>
            {
                GameSettings.ResetDefaults();
                RefreshSettingsValues();
            }, out _);

        CreateMenuButton(panelRect, "BackBtn", "BACK", null, new Vector2(0.5f, 0f), new Vector2(130f, 38f), new Vector2(180f, 46f),
            new Color(0.14f, 0.45f, 0.68f, 0.94f), () =>
            {
                _settingsPanel.SetActive(false);
                if (_openedFromPause) _pausePanel.SetActive(true);
                else _mainPanel.SetActive(true);
            }, out _);

        _settingsPanel.SetActive(false);
    }

    private void BuildPausePanel(RectTransform parent)
    {
        _pausePanel = new GameObject("PausePanel", typeof(RectTransform), typeof(Image));
        _pausePanel.transform.SetParent(parent, false);
        RectTransform rect = _pausePanel.GetComponent<RectTransform>();
        rect.anchorMin = new Vector2(0.5f, 0.5f);
        rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.sizeDelta = new Vector2(390f, 505f);
        Image bg = _pausePanel.GetComponent<Image>();
        bg.sprite = GetSolidSprite();
        bg.color = new Color(0.05f, 0.08f, 0.14f, 0.94f);

        CreateText(rect, "PauseTitle", "PAUSED", 30f, FontStyles.Bold, new Vector2(0.5f, 1f), new Vector2(0f, -32f), new Vector2(300f, 40f), TextAlignmentOptions.Center, new Color(0.55f, 0.92f, 1f, 1f));

        CreateMenuButton(rect, "ResumeBtn", "RESUME", null, new Vector2(0.5f, 0.5f), new Vector2(0f, 138f), new Vector2(250f, 46f),
            new Color(0.12f, 0.52f, 0.78f, 0.92f), () =>
            {
                if (GameManager.Instance != null) GameManager.Instance.SetPaused(false);
            }, out _);

        (_pauseSensSlider, _pauseSensVal) = CreateSliderRow(rect, "Sensitivity", new Vector2(0f, -158f), v =>
        {
            if (MobileControlSettings.IsMobileInputActive)
            {
                if (MobileControlSettings.Mode == MobileControlSettings.SteeringMode.Gyro)
                    MobileControlSettings.GyroSensitivity = Mathf.Lerp(MobileControlSettings.GyroSensMin, MobileControlSettings.GyroSensMax, v);
                else
                    MobileControlSettings.TouchSensitivity = Mathf.Lerp(MobileControlSettings.TouchSensMin, MobileControlSettings.TouchSensMax, v);
            }
            else
            {
                GameSettings.DesktopSensitivity = Mathf.Lerp(GameSettings.DesktopSensMin, GameSettings.DesktopSensMax, v);
            }
            RefreshSettingsValues();
        });

        CreateMenuButton(rect, "PauseSettingsBtn", "SETTINGS", null, new Vector2(0.5f, 0.5f), new Vector2(0f, 22f), new Vector2(250f, 46f),
            new Color(0.14f, 0.2f, 0.3f, 0.9f), () => OpenSettings(true), out _);

        _pauseCustomizeBtnGo = CreateMenuButton(rect, "PauseCustomizeHudBtn",
            MobileControlSettings.IsMobileInputActive ? "CUSTOMIZE HUD" : "KEYBINDINGS", null, new Vector2(0.5f, 0.5f), new Vector2(0f, -36f), new Vector2(250f, 46f),
            new Color(0.14f, 0.32f, 0.44f, 0.92f), () =>
            {
                if (MobileControlSettings.IsMobileInputActive) OpenHudCustomizer(fromSettings: false);
                else OpenKeybindCustomizer(fromSettings: false);
            }, out _pauseCustomizeBtnLabel);

        CreateMenuButton(rect, "MainMenuBtn", "MAIN MENU", null, new Vector2(0.5f, 0.5f), new Vector2(0f, -94f), new Vector2(250f, 46f),
            new Color(0.2f, 0.24f, 0.34f, 0.94f), () =>
            {
                CampaignProgress.PendingMissionNumber = 0;
                Time.timeScale = 1f;
                SceneManager.LoadScene(0);
            }, out _);

        CreateMenuButton(rect, "PauseExitBtn", "EXIT GAME", null, new Vector2(0.5f, 0.5f), new Vector2(0f, -152f), new Vector2(250f, 46f),
            new Color(0.34f, 0.12f, 0.16f, 0.92f), ShowExitConfirm, out _);

        _pausePanel.SetActive(false);
    }

    private void BuildExitConfirmPanel(RectTransform parent)
    {
        _exitConfirmPanel = new GameObject("ExitConfirmPanel", typeof(RectTransform), typeof(Image));
        _exitConfirmPanel.transform.SetParent(parent, false);
        RectTransform scrimRect = _exitConfirmPanel.GetComponent<RectTransform>();
        scrimRect.anchorMin = Vector2.zero;
        scrimRect.anchorMax = Vector2.one;
        scrimRect.offsetMin = Vector2.zero;
        scrimRect.offsetMax = Vector2.zero;

        Image scrim = _exitConfirmPanel.GetComponent<Image>();
        scrim.sprite = GetSolidSprite();
        scrim.color = new Color(0.01f, 0.02f, 0.05f, 0.72f);
        scrim.raycastTarget = true;

        GameObject cardGo = new GameObject("DialogCard", typeof(RectTransform), typeof(Image));
        cardGo.transform.SetParent(scrimRect, false);
        RectTransform cardRect = cardGo.GetComponent<RectTransform>();
        cardRect.anchorMin = new Vector2(0.5f, 0.5f);
        cardRect.anchorMax = new Vector2(0.5f, 0.5f);
        cardRect.pivot = new Vector2(0.5f, 0.5f);
        cardRect.sizeDelta = new Vector2(460f, 230f);

        Image cardBg = cardGo.GetComponent<Image>();
        cardBg.sprite = GetSolidSprite();
        cardBg.color = new Color(0.05f, 0.09f, 0.15f, 0.98f);

        CreateText(cardRect, "ExitTitle", "EXIT GAME", 26f, FontStyles.Bold, new Vector2(0.5f, 1f), new Vector2(0f, -34f), new Vector2(400f, 36f), TextAlignmentOptions.Center, new Color(0.55f, 0.92f, 1f, 1f));
        CreateText(cardRect, "ExitPrompt", "Are you sure you want to exit Starfall?", 17f, FontStyles.Normal, new Vector2(0.5f, 0.5f), new Vector2(0f, 10f), new Vector2(400f, 52f), TextAlignmentOptions.Center, new Color(0.88f, 0.94f, 1f, 0.95f));

        CreateMenuButton(cardRect, "CancelExitBtn", "CANCEL", null, new Vector2(0.5f, 0f), new Vector2(-104f, 44f), new Vector2(172f, 48f),
            new Color(0.16f, 0.24f, 0.36f, 0.95f), HideExitConfirm, out _);

        CreateMenuButton(cardRect, "ConfirmExitBtn", "EXIT", null, new Vector2(0.5f, 0f), new Vector2(104f, 44f), new Vector2(172f, 48f),
            new Color(0.62f, 0.15f, 0.2f, 0.96f), QuitApplication, out _);

        _exitConfirmPanel.SetActive(false);
    }

    private void RefreshSettingsValues()
    {
        if (_masterSlider != null) _masterSlider.SetValueWithoutNotify(GameSettings.MasterVolume);
        if (_musicSlider != null) _musicSlider.SetValueWithoutNotify(GameSettings.MusicVolume);
        if (_sfxSlider != null) _sfxSlider.SetValueWithoutNotify(GameSettings.SfxVolume);
        if (_touchSensSlider != null) _touchSensSlider.SetValueWithoutNotify(Mathf.InverseLerp(MobileControlSettings.TouchSensMin, MobileControlSettings.TouchSensMax, MobileControlSettings.TouchSensitivity));
        if (_gyroSensSlider != null) _gyroSensSlider.SetValueWithoutNotify(Mathf.InverseLerp(MobileControlSettings.GyroSensMin, MobileControlSettings.GyroSensMax, MobileControlSettings.GyroSensitivity));
        if (_desktopSensSlider != null) _desktopSensSlider.SetValueWithoutNotify(Mathf.InverseLerp(GameSettings.DesktopSensMin, GameSettings.DesktopSensMax, GameSettings.DesktopSensitivity));
        if (_pauseSensSlider != null)
        {
            if (MobileControlSettings.IsMobileInputActive)
            {
                bool isGyro = MobileControlSettings.Mode == MobileControlSettings.SteeringMode.Gyro;
                _pauseSensSlider.SetValueWithoutNotify(isGyro
                    ? Mathf.InverseLerp(MobileControlSettings.GyroSensMin, MobileControlSettings.GyroSensMax, MobileControlSettings.GyroSensitivity)
                    : Mathf.InverseLerp(MobileControlSettings.TouchSensMin, MobileControlSettings.TouchSensMax, MobileControlSettings.TouchSensitivity));
            }
            else
            {
                _pauseSensSlider.SetValueWithoutNotify(Mathf.InverseLerp(GameSettings.DesktopSensMin, GameSettings.DesktopSensMax, GameSettings.DesktopSensitivity));
            }
        }

        if (_masterVal != null) _masterVal.text = $"{Mathf.RoundToInt(GameSettings.MasterVolume * 100f)}%";
        if (_musicVal != null) _musicVal.text = $"{Mathf.RoundToInt(GameSettings.MusicVolume * 100f)}%";
        if (_sfxVal != null) _sfxVal.text = $"{Mathf.RoundToInt(GameSettings.SfxVolume * 100f)}%";
        if (_touchSensVal != null) _touchSensVal.text = $"{MobileControlSettings.TouchSensitivity:0.00}x";
        if (_gyroSensVal != null) _gyroSensVal.text = $"{MobileControlSettings.GyroSensitivity:0.00}x";
        if (_desktopSensVal != null) _desktopSensVal.text = $"{GameSettings.DesktopSensitivity:0.00}x";
        if (_pauseSensVal != null)
        {
            float activeSens = MobileControlSettings.IsMobileInputActive
                ? (MobileControlSettings.Mode == MobileControlSettings.SteeringMode.Gyro
                    ? MobileControlSettings.GyroSensitivity
                    : MobileControlSettings.TouchSensitivity)
                : GameSettings.DesktopSensitivity;
            _pauseSensVal.text = $"{activeSens:0.00}x";
        }

        if (_steeringLabel != null) _steeringLabel.text = MobileControlSettings.Mode == MobileControlSettings.SteeringMode.Gyro ? "GYRO" : "TOUCH";
        if (_invertLabel != null)
        {
            bool invert = MobileControlSettings.IsMobileInputActive ? MobileControlSettings.InvertPitch : GameSettings.DesktopInvertPitch;
            _invertLabel.text = invert ? "ON" : "OFF";
        }
        if (_autoFireLabel != null)
        {
            bool autoFire = MobileControlSettings.IsMobileInputActive ? MobileControlSettings.AutoFire : GameSettings.DesktopAutoFire;
            _autoFireLabel.text = autoFire ? "ON" : "OFF";
        }
        if (_cameraLabel != null) _cameraLabel.text = GameSettings.DefaultCameraIndex == 0 ? "COCKPIT" : "3RD PERSON";

        if (_qualityLabel != null)
        {
            string[] names = QualitySettings.names;
            int idx = GameSettings.QualityIndex;
            _qualityLabel.text = names != null && idx < names.Length ? names[idx].ToUpperInvariant() : "HIGH";
        }
        if (_fpsLabel != null)
        {
            _fpsLabel.text = GameSettings.TargetFps <= 0 ? "UNLIMITED" : $"{GameSettings.TargetFps} FPS";
        }
        if (_vsyncLabel != null) _vsyncLabel.text = GameSettings.VSyncEnabled ? "ON" : "OFF";
        if (_fullscreenLabel != null) _fullscreenLabel.text = GameSettings.Fullscreen ? "FULLSCREEN" : "WINDOWED";
    }

    private void OpenKeybindCustomizer(bool fromSettings)
    {
        _reopenSettingsAfterHudEdit = fromSettings;
        if (_settingsPanel != null) _settingsPanel.SetActive(false);
        if (_pausePanel != null) _pausePanel.SetActive(false);

        if (_keybindCustomizer == null)
        {
            _keybindCustomizer = gameObject.GetComponent<KeybindCustomizerUI>();
            if (_keybindCustomizer == null) _keybindCustomizer = gameObject.AddComponent<KeybindCustomizerUI>();
        }

        RectTransform parent = _overlayRoot != null ? _overlayRoot : GetComponentInParent<Canvas>().GetComponent<RectTransform>();
        _keybindCustomizer.Open(parent, null, () =>
        {
            if (_reopenSettingsAfterHudEdit)
            {
                if (_settingsPanel != null) _settingsPanel.SetActive(true);
                if (_pausePanel != null) _pausePanel.SetActive(false);
            }
            else
            {
                if (_pausePanel != null) _pausePanel.SetActive(true);
                if (_settingsPanel != null) _settingsPanel.SetActive(false);
            }
        });
    }

    private void OpenHudCustomizer(bool fromSettings)
    {
        _reopenSettingsAfterHudEdit = fromSettings;
        if (_overlayRoot != null) _overlayRoot.gameObject.SetActive(false);

        MobileHUDUI hud = FindAnyObjectByType<MobileHUDUI>();
        bool createdTempPreview = false;
        if (hud == null)
        {
            Transform parentCanvas = _canvas != null ? _canvas.transform : transform;
            GameObject previewHost = new GameObject("MobileHudPreviewHost", typeof(RectTransform), typeof(SafeAreaFitter), typeof(MobileHUDUI));
            previewHost.transform.SetParent(parentCanvas, false);
            previewHost.GetComponent<SafeAreaFitter>().ApplySafeArea();
            hud = previewHost.GetComponent<MobileHUDUI>();
            hud.Initialize();
            _activePreviewHud = hud;
            createdTempPreview = true;
        }

        hud.EnterLayoutEditMode(() =>
        {
            if (createdTempPreview && _activePreviewHud != null)
            {
                Destroy(_activePreviewHud.gameObject);
                _activePreviewHud = null;
            }
            if (_overlayRoot != null) _overlayRoot.gameObject.SetActive(true);
            if (_reopenSettingsAfterHudEdit)
            {
                if (_settingsPanel != null) _settingsPanel.SetActive(true);
                if (_pausePanel != null) _pausePanel.SetActive(false);
                if (_mainPanel != null) _mainPanel.SetActive(false);
            }
            else
            {
                if (_pausePanel != null) _pausePanel.SetActive(true);
                if (_settingsPanel != null) _settingsPanel.SetActive(false);
            }
        });
    }

    private (Slider slider, TMP_Text valText) CreateSliderRow(RectTransform parent, string title, Vector2 pos, Action<float> onChanged)
    {
        GameObject rowGo = new GameObject(title + "_Row", typeof(RectTransform));
        rowGo.transform.SetParent(parent, false);
        RectTransform rowRect = rowGo.GetComponent<RectTransform>();
        rowRect.anchorMin = new Vector2(0.5f, 1f);
        rowRect.anchorMax = new Vector2(0.5f, 1f);
        rowRect.pivot = new Vector2(0.5f, 0.5f);
        rowRect.anchoredPosition = pos;
        rowRect.sizeDelta = new Vector2(310f, 36f);

        CreateText(rowRect, "Title", title, 14f, FontStyles.Normal, new Vector2(0f, 0.5f), new Vector2(0f, 0f), new Vector2(125f, 28f), TextAlignmentOptions.MidlineLeft, Color.white).rectTransform.pivot = new Vector2(0f, 0.5f);

        GameObject sliderGo = new GameObject("Slider", typeof(RectTransform), typeof(UnityEngine.UI.Image), typeof(UnityEngine.UI.Slider));
        sliderGo.transform.SetParent(rowRect, false);
        RectTransform sRect = sliderGo.GetComponent<RectTransform>();
        sRect.anchorMin = new Vector2(0f, 0.5f);
        sRect.anchorMax = new Vector2(0f, 0.5f);
        sRect.pivot = new Vector2(0f, 0.5f);
        sRect.anchoredPosition = new Vector2(125f, 0f);
        sRect.sizeDelta = new Vector2(130f, 32f);

        // Transparent hit graphic so the entire slider track is easily clickable and draggable
        UnityEngine.UI.Image hitArea = sliderGo.GetComponent<UnityEngine.UI.Image>();
        hitArea.sprite = GetSolidSprite();
        hitArea.color = new Color(1f, 1f, 1f, 0f);
        hitArea.raycastTarget = true;

        UnityEngine.UI.Image bg = CreateImage(sRect, "Bg", GetSolidSprite(), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(130f, 8f), new Color(0.18f, 0.24f, 0.34f, 1f));
        bg.rectTransform.anchorMin = new Vector2(0f, 0.5f);
        bg.rectTransform.anchorMax = new Vector2(1f, 0.5f);
        bg.rectTransform.offsetMin = new Vector2(0f, -4f);
        bg.rectTransform.offsetMax = new Vector2(0f, 4f);

        UnityEngine.UI.Image fill = CreateImage(bg.rectTransform, "Fill", GetSolidSprite(), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero, new Color(0.32f, 0.85f, 1f, 1f));
        fill.rectTransform.anchorMin = Vector2.zero;
        fill.rectTransform.anchorMax = Vector2.one;
        fill.rectTransform.offsetMin = Vector2.zero;
        fill.rectTransform.offsetMax = Vector2.zero;

        GameObject handleSlideArea = new GameObject("HandleSlideArea", typeof(RectTransform));
        handleSlideArea.transform.SetParent(sRect, false);
        RectTransform handleAreaRect = handleSlideArea.GetComponent<RectTransform>();
        handleAreaRect.anchorMin = Vector2.zero;
        handleAreaRect.anchorMax = Vector2.one;
        handleAreaRect.offsetMin = new Vector2(8f, 6f);
        handleAreaRect.offsetMax = new Vector2(-8f, -6f);

        UnityEngine.UI.Image handle = CreateImage(handleAreaRect, "Handle", GetSolidSprite(), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(16f, 0f), Color.white);
        handle.raycastTarget = true;

        UnityEngine.UI.Slider slider = sliderGo.GetComponent<UnityEngine.UI.Slider>();
        slider.minValue = 0f;
        slider.maxValue = 1f;
        slider.fillRect = fill.rectTransform;
        slider.handleRect = handle.rectTransform;
        slider.targetGraphic = handle;
        slider.navigation = new Navigation { mode = Navigation.Mode.None };
        slider.onValueChanged.AddListener(v => onChanged?.Invoke(v));

        TMP_Text valText = CreateText(rowRect, "Value", "100%", 13f, FontStyles.Bold, new Vector2(1f, 0.5f), new Vector2(0f, 0f), new Vector2(52f, 28f), TextAlignmentOptions.MidlineRight, new Color(0.55f, 0.92f, 1f, 1f));
        valText.rectTransform.pivot = new Vector2(1f, 0.5f);

        return (slider, valText);
    }

    private TMP_Text CreateToggleRow(RectTransform parent, string title, Vector2 pos, Action onClick)
    {
        GameObject rowGo = new GameObject(title + "_ToggleRow", typeof(RectTransform));
        rowGo.transform.SetParent(parent, false);
        RectTransform rowRect = rowGo.GetComponent<RectTransform>();
        rowRect.anchorMin = new Vector2(0.5f, 1f);
        rowRect.anchorMax = new Vector2(0.5f, 1f);
        rowRect.pivot = new Vector2(0.5f, 0.5f);
        rowRect.anchoredPosition = pos;
        rowRect.sizeDelta = new Vector2(310f, 36f);

        CreateText(rowRect, "Title", title, 14f, FontStyles.Normal, new Vector2(0f, 0.5f), new Vector2(0f, 0f), new Vector2(145f, 28f), TextAlignmentOptions.MidlineLeft, Color.white).rectTransform.pivot = new Vector2(0f, 0.5f);

        CreateMenuButton(rowRect, "ToggleBtn", "VALUE", null, new Vector2(1f, 0.5f), new Vector2(0f, 0f), new Vector2(150f, 32f),
            new Color(0.14f, 0.24f, 0.36f, 0.95f), onClick, out TMP_Text valLabel).GetComponent<RectTransform>().pivot = new Vector2(1f, 0.5f);
        valLabel.fontSize = 14f;
        return valLabel;
    }

    private static GameObject CreateMenuButton(
        RectTransform parent,
        string name,
        string label,
        Sprite icon,
        Vector2 anchor,
        Vector2 pos,
        Vector2 size,
        Color color,
        Action onClick,
        out TMP_Text labelComponent)
    {
        GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
        go.transform.SetParent(parent, false);
        RectTransform rect = go.GetComponent<RectTransform>();
        rect.anchorMin = anchor;
        rect.anchorMax = anchor;
        rect.pivot = anchor.x < 0.1f ? new Vector2(0f, 0.5f) : new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = pos;
        rect.sizeDelta = size;

        Image bg = go.GetComponent<Image>();
        bg.sprite = GetSolidSprite();
        bg.color = color;

        Button btn = go.GetComponent<Button>();
        btn.targetGraphic = bg;
        btn.onClick.AddListener(() => onClick?.Invoke());

        if (icon != null)
        {
            Image ic = CreateImage(rect, "Icon", icon, new Vector2(0f, 0.5f), new Vector2(28f, 0f), new Vector2(size.y * 0.54f, size.y * 0.54f), Color.white);
            ic.preserveAspect = true;
            ic.raycastTarget = false;
        }

        labelComponent = CreateText(rect, "Label", label, 20f, FontStyles.Bold, new Vector2(0.5f, 0.5f),
            icon != null ? new Vector2(14f, 0f) : Vector2.zero, size, TextAlignmentOptions.Center, Color.white);
        return go;
    }

    private static Image CreateImage(RectTransform parent, string name, Sprite sprite, Vector2 anchor, Vector2 pos, Vector2 size, Color color)
    {
        GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image));
        go.transform.SetParent(parent, false);
        RectTransform rect = go.GetComponent<RectTransform>();
        rect.anchorMin = anchor;
        rect.anchorMax = anchor;
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = pos;
        rect.sizeDelta = size;
        Image img = go.GetComponent<Image>();
        img.sprite = sprite;
        img.color = color;
        img.raycastTarget = false;
        return img;
    }

    private static TMP_Text CreateText(RectTransform parent, string name, string text, float size, FontStyles style, Vector2 anchor, Vector2 pos, Vector2 boxSize, TextAlignmentOptions align, Color color)
    {
        GameObject go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
        go.transform.SetParent(parent, false);
        RectTransform rect = go.GetComponent<RectTransform>();
        rect.anchorMin = anchor;
        rect.anchorMax = anchor;
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = pos;
        rect.sizeDelta = boxSize;
        TMP_Text tmp = go.GetComponent<TextMeshProUGUI>();
        tmp.text = text;
        tmp.fontSize = size;
        tmp.fontStyle = style;
        tmp.alignment = align;
        tmp.color = color;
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
}
