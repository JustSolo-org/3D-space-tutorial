using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;

public class UIManager : MonoBehaviour
{
    public static UIManager Instance;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStaticState()
    {
        Instance = null;
    }

    [SerializeField] private TargetIndicator _targetIndicatorPrefab;
    [SerializeField] private Canvas _mainCanvas;
    [SerializeField] private TMP_Text _scoreText, _highScoreText;
    [SerializeField] private CombatReticleUI _combatReticleUI;
    [SerializeField] private RadarHUDUI _radarHUDUI;
    [SerializeField] private MobileHUDUI _mobileHUDUI;
    [SerializeField] private PlayerStatusHUDUI _playerStatusHUDUI;
    [SerializeField] private MissionHUDUI _missionHUDUI;
    [SerializeField] private StartMenuUI _startMenuUI;

    private RectTransform _safeAreaRoot;
    private List<TargetIndicator> _targetIndicators = new List<TargetIndicator>();

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        if (_targetIndicators == null)
        {
            _targetIndicators = new List<TargetIndicator>();
        }

        ResolveScoreTextReferences();
    }

    private void ResolveScoreTextReferences()
    {
        if (_mainCanvas == null)
        {
            _mainCanvas = GetComponentInChildren<Canvas>(true);
        }

        if (_mainCanvas == null || (_scoreText != null && _highScoreText != null)) return;

        foreach (TMP_Text text in _mainCanvas.GetComponentsInChildren<TMP_Text>(true))
        {
            if (_scoreText == null && text.gameObject.name == "Score")
            {
                _scoreText = text;
            }
            else if (_highScoreText == null && text.gameObject.name == "High Score")
            {
                _highScoreText = text;
            }
        }
    }

    private void OnEnable()
    {
        PlayerShipRegistry.OnShipSwapped += OnActiveShipSwapped;
        SubscribeToEvents();
    }

    private void OnDisable()
    {
        PlayerShipRegistry.OnShipSwapped -= OnActiveShipSwapped;
        UnsubscribeFromEvents();
    }

    private void OnActiveShipSwapped()
    {
        if (PlayerShipRegistry.ActiveTelemetry is ShipControl sc)
        {
            _playerTransform = sc.transform;
            _playerShipControl = sc;
            _combatReticleUI?.Initialize(_mainCanvas, _playerTransform);
            _radarHUDUI?.Initialize(_playerTransform);
            _playerStatusHUDUI?.Initialize(_playerTransform);
            _mobileHUDUI?.Initialize(_playerTransform);
        }
    }

    private void Start()
    {
        ResolveScoreTextReferences();
        EnsureSafeArea();
        EnsureCombatReticle();
        EnsureRadarHUD();
        EnsurePlayerStatusHUD();
        EnsureMobileHUD();
        EnsureMissionHUD();
        EnsureStartMenu();
        SubscribeToEvents();
    }

    private RectTransform EnsureSafeArea()
    {
        if (_mainCanvas == null) return null;
        if (_safeAreaRoot != null) return _safeAreaRoot;

        SafeAreaFitter existing = _mainCanvas.GetComponentInChildren<SafeAreaFitter>(true);
        if (existing != null)
        {
            _safeAreaRoot = existing.GetComponent<RectTransform>();
            return _safeAreaRoot;
        }

        GameObject safeGo = new GameObject("SafeAreaRoot", typeof(RectTransform), typeof(SafeAreaFitter));
        RectTransform safeRect = safeGo.GetComponent<RectTransform>();
        safeRect.SetParent(_mainCanvas.transform, false);

        // Reparent existing HUD containers (Score, BlasterUI, MissileUI, etc.) under SafeAreaRoot.
        for (int i = _mainCanvas.transform.childCount - 1; i >= 0; i--)
        {
            Transform child = _mainCanvas.transform.GetChild(i);
            if (child == safeRect) continue;
            if (child.GetComponent<TargetIndicator>() != null) continue;
            child.SetParent(safeRect, true);
        }

        safeGo.GetComponent<SafeAreaFitter>().ApplySafeArea();
        _safeAreaRoot = safeRect;
        return _safeAreaRoot;
    }

    private void EnsureCombatReticle()
    {
        if (_mainCanvas == null) return;
        Transform hudParent = EnsureSafeArea() ?? _mainCanvas.transform;
        if (_combatReticleUI == null)
        {
            _combatReticleUI = _mainCanvas.GetComponentInChildren<CombatReticleUI>(true);
        }
        if (_combatReticleUI == null)
        {
            GameObject reticleHost = new GameObject("CombatReticleHUD", typeof(RectTransform), typeof(CombatReticleUI));
            reticleHost.transform.SetParent(hudParent, false);
            RectTransform rect = reticleHost.GetComponent<RectTransform>();
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
            _combatReticleUI = reticleHost.GetComponent<CombatReticleUI>();
        }
        _combatReticleUI.Initialize(_mainCanvas, _playerTransform);
    }

    private void EnsureRadarHUD()
    {
        if (_mainCanvas == null) return;
        Transform hudParent = EnsureSafeArea() ?? _mainCanvas.transform;
        if (_radarHUDUI == null)
        {
            _radarHUDUI = _mainCanvas.GetComponentInChildren<RadarHUDUI>(true);
        }
        if (_radarHUDUI == null)
        {
            GameObject radarHost = new GameObject("RadarHUD", typeof(RectTransform), typeof(RadarHUDUI));
            radarHost.transform.SetParent(hudParent, false);
            RectTransform rect = radarHost.GetComponent<RectTransform>();
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
            _radarHUDUI = radarHost.GetComponent<RadarHUDUI>();
        }
        _radarHUDUI.Initialize(_playerTransform);
    }

    private void EnsureMobileHUD()
    {
        if (_mainCanvas == null) return;
        Transform hudParent = EnsureSafeArea() ?? _mainCanvas.transform;
        if (_mobileHUDUI == null)
        {
            _mobileHUDUI = _mainCanvas.GetComponentInChildren<MobileHUDUI>(true);
        }
        if (_mobileHUDUI == null)
        {
            GameObject mobileHost = new GameObject("MobileHUD", typeof(RectTransform), typeof(MobileHUDUI));
            mobileHost.transform.SetParent(hudParent, false);
            RectTransform rect = mobileHost.GetComponent<RectTransform>();
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
            _mobileHUDUI = mobileHost.GetComponent<MobileHUDUI>();
        }
        _mobileHUDUI.Initialize(_playerTransform);
    }

    private void EnsurePlayerStatusHUD()
    {
        if (_mainCanvas == null) return;
        Transform hudParent = EnsureSafeArea() ?? _mainCanvas.transform;
        if (_playerStatusHUDUI == null)
        {
            _playerStatusHUDUI = _mainCanvas.GetComponentInChildren<PlayerStatusHUDUI>(true);
        }
        if (_playerStatusHUDUI == null)
        {
            GameObject statusHost = new GameObject("PlayerStatusHUD", typeof(RectTransform), typeof(PlayerStatusHUDUI));
            statusHost.transform.SetParent(hudParent, false);
            RectTransform rect = statusHost.GetComponent<RectTransform>();
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
            _playerStatusHUDUI = statusHost.GetComponent<PlayerStatusHUDUI>();
        }
        _playerStatusHUDUI.Initialize(_playerTransform);
    }

    private void EnsureMissionHUD()
    {
        if (MissionManager.Instance == null && FindAnyObjectByType<MissionManager>() == null)
        {
            GameObject mmGo = new GameObject("MissionManager", typeof(MissionManager));
            if (GameManager.Instance != null) mmGo.transform.SetParent(GameManager.Instance.transform.parent, false);
        }

        if (_mainCanvas == null) return;
        Transform hudParent = EnsureSafeArea() ?? _mainCanvas.transform;
        if (_missionHUDUI == null)
        {
            _missionHUDUI = _mainCanvas.GetComponentInChildren<MissionHUDUI>(true);
        }
        if (_missionHUDUI == null)
        {
            GameObject missionHost = new GameObject("MissionHUD", typeof(RectTransform), typeof(MissionHUDUI));
            missionHost.transform.SetParent(hudParent, false);
            RectTransform rect = missionHost.GetComponent<RectTransform>();
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
            _missionHUDUI = missionHost.GetComponent<MissionHUDUI>();
        }
        _missionHUDUI.Initialize();
    }

    private void EnsureStartMenu()
    {
        if (_mainCanvas == null) return;
        if (_startMenuUI == null)
        {
            _startMenuUI = _mainCanvas.GetComponentInChildren<StartMenuUI>(true);
        }
        if (_startMenuUI == null)
        {
            GameObject menuHost = new GameObject("StartMenuHost", typeof(RectTransform), typeof(Canvas), typeof(UnityEngine.UI.GraphicRaycaster), typeof(StartMenuUI));
            menuHost.transform.SetParent(_mainCanvas.transform, false);
            Canvas menuCanvas = menuHost.GetComponent<Canvas>();
            menuCanvas.overrideSorting = true;
            menuCanvas.sortingOrder = 100;
            RectTransform rect = menuHost.GetComponent<RectTransform>();
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
            _startMenuUI = menuHost.GetComponent<StartMenuUI>();
        }
        bool showOnStart = GameManager.Instance == null || GameManager.Instance.ShowStartMenuOnLaunch;
        _startMenuUI.Initialize(_mainCanvas, showOnStart);
    }

    private Transform _playerTransform;
    private ShipControl _playerShipControl;

    public void AddTarget(Transform target)
    {
        if (target == null || _targetIndicatorPrefab == null || _mainCanvas == null) return;
        EntityId key = target.GetEntityId();
        if (_targetIndicators.Any(i => i != null && i.Key == key)) return;

        if (_playerTransform == null)
        {
            _playerTransform = PlayerShipRegistry.PlayerTransform;
            if (_playerTransform != null)
            {
                _playerShipControl = _playerTransform.GetComponent<ShipControl>();
            }
        }

        float projectileSpeed = _playerShipControl != null ? _playerShipControl.PrimaryProjectileSpeed : 0f;
        var targetIndicator = Instantiate(_targetIndicatorPrefab, _mainCanvas.transform);
        targetIndicator.Init(target, _mainCanvas, _playerTransform, projectileSpeed);
        _targetIndicators.Add(targetIndicator);
    }

    public void RemoveTarget(Transform target)
    {
        if (target == null || _targetIndicators == null) return;
        EntityId key = target.GetEntityId();
        var indicator = _targetIndicators.FirstOrDefault(i => i != null && i.Key == key);
        if (indicator != null)
        {
            _targetIndicators.Remove(indicator);
            Destroy(indicator.gameObject);
        }
    }

    public void HideTargetIndicators()
    {
        if (_targetIndicators == null) return;
        for (int i = _targetIndicators.Count - 1; i >= 0; i--)
        {
            if (_targetIndicators[i] == null)
            {
                _targetIndicators.RemoveAt(i);
                continue;
            }
            _targetIndicators[i].gameObject.SetActive(false);
        }
    }

    public void UpdateTargetIndicators(List<Transform> targets, EntityId lockedOnTarget, EntityId lockCandidate = default, float lockProgress = 0f)
    {
        if (_targetIndicators == null) return;
        bool hideAll = GameManager.Instance != null &&
                       (GameManager.Instance.IsInStartMenu || GameManager.Instance.IsPaused || GameManager.Instance.IsMissionEnded);
        for (int i = _targetIndicators.Count - 1; i >= 0; i--)
        {
            var targetIndicator = _targetIndicators[i];
            if (targetIndicator == null)
            {
                _targetIndicators.RemoveAt(i);
                continue;
            }

            bool isMissionTarget = MissionManager.Instance != null && MissionManager.Instance.IsMissionTarget(targetIndicator.Key);
            bool inRadarRange = false;
            if (!hideAll && !isMissionTarget && targets != null)
            {
                for (int t = 0; t < targets.Count; t++)
                {
                    Transform candidate = targets[t];
                    if (candidate != null && candidate.GetEntityId() == targetIndicator.Key)
                    {
                        inRadarRange = true;
                        break;
                    }
                }
            }
            bool showIndicator = !hideAll && (isMissionTarget || inRadarRange);
            targetIndicator.gameObject.SetActive(showIndicator);
            bool isLocked = targetIndicator.Key == lockedOnTarget && lockedOnTarget != EntityId.None;
            bool isLocking = !isLocked && targetIndicator.Key == lockCandidate && lockCandidate != EntityId.None && lockProgress > 0f;
            targetIndicator.LockedOn = isLocked;
            targetIndicator.SetLockProgress(isLocked ? 1f : (isLocking ? lockProgress : 0f));
        }
    }

    private void SubscribeToEvents()
    {
        SubscribeToScoreManagerEvents();
    }

    private void UnsubscribeFromEvents()
    {
        UnsubscribeFromScoreManagerEvents();
    }

    private void SubscribeToScoreManagerEvents()
    {
        ScoreManager scoreManager = ScoreManager.Instance != null ? ScoreManager.Instance : FindAnyObjectByType<ScoreManager>();
        if (scoreManager == null) return;
        UnsubscribeFromScoreManagerEvents();
        scoreManager.ScoreChanged += OnScoreChanged;
        scoreManager.HighScoreChanged += OnHighScoreChanged;
        OnScoreChanged(scoreManager.Score);
        OnHighScoreChanged(scoreManager.HighScore);
    }

    private void UnsubscribeFromScoreManagerEvents()
    {
        ScoreManager scoreManager = ScoreManager.Instance != null ? ScoreManager.Instance : FindAnyObjectByType<ScoreManager>();
        if (scoreManager == null) return;
        scoreManager.ScoreChanged -= OnScoreChanged;
        scoreManager.HighScoreChanged -= OnHighScoreChanged;
    }

    private void OnScoreChanged(int score)
    {
        ResolveScoreTextReferences();
        if (_scoreText != null) _scoreText.text = $"SCORE {score}";
    }

    private void OnHighScoreChanged(int highScore)
    {
        ResolveScoreTextReferences();
        if (_highScoreText != null) _highScoreText.text = $"BEST {highScore}";
    }

    private void LateUpdate()
    {
        if (_scoreText != null && _scoreText.transform.parent != null)
        {
            bool hideScore = GameManager.Instance != null &&
                             (GameManager.Instance.IsInStartMenu || GameManager.Instance.IsMissionEnded);
            GameObject scoreContainer = _scoreText.transform.parent.gameObject;
            if (scoreContainer.activeSelf == hideScore)
            {
                scoreContainer.SetActive(!hideScore);
            }
        }
    }
}