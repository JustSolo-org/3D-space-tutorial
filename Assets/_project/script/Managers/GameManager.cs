using System;
using UnityEngine;
using UnityEngine.InputSystem;

public class GameManager : MonoBehaviour
{
    public static GameManager Instance;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStaticState()
    {
        Instance = null;
    }

    public event Action<GameState> GameStateChanged = delegate { };
    public event Action<bool> PauseChanged = delegate { };

    [SerializeField] private bool _simulateMobileInEditor;
    [SerializeField] private bool _showStartMenuOnLaunch = true;

    public GameState GameState { get; private set; }
    public bool IsPaused { get; private set; }
    public bool IsInStartMenu { get; private set; }
    public bool IsMissionEnded { get; private set; }
    public static bool IsGameplayBlocked =>
        (Instance != null && (Instance.IsInStartMenu || Instance.IsPaused || Instance.IsMissionEnded)) ||
        (MissionManager.Instance != null && MissionManager.Instance.IsTransitioningMission);
    public bool ShowStartMenuOnLaunch => _showStartMenuOnLaunch;
    public bool IsMobileActive =>
        Application.isMobilePlatform ||
#if UNITY_ANDROID || UNITY_IOS
        true;
#else
        (Application.isEditor && _simulateMobileInEditor);
#endif

    private bool ShouldQuitGame => false;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        MobileControlSettings.SimulateMobileInEditor = _simulateMobileInEditor;
        Screen.sleepTimeout = IsMobileActive ? SleepTimeout.NeverSleep : SleepTimeout.SystemSetting;
    }

    private void Start()
    {
        RefreshCursorState();
    }

    public void RefreshCursorState()
    {
        if (IsInStartMenu || IsMobileActive || IsPaused || IsMissionEnded)
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }
        else
        {
            Cursor.lockState = CursorLockMode.Confined;
            Cursor.visible = false;
        }
    }

    public void SetStartMenuOpen(bool open)
    {
        IsInStartMenu = open;
        if (open)
        {
            IsPaused = false;
            IsMissionEnded = false;
        }
        Time.timeScale = (IsInStartMenu || IsPaused || IsMissionEnded) ? 0f : 1f;
        RefreshCursorState();
    }

    public void SetMissionEnded(bool ended)
    {
        IsMissionEnded = ended;
        if (ended) IsPaused = false;
        Time.timeScale = (IsInStartMenu || IsPaused || IsMissionEnded) ? 0f : 1f;
        RefreshCursorState();
    }

    public void TogglePause()
    {
        SetPaused(!IsPaused);
    }

    private void OnApplicationPause(bool pauseStatus)
    {
        if (pauseStatus && IsMobileActive && !IsInStartMenu && !IsMissionEnded && !IsPaused)
        {
            SetPaused(true);
        }
    }

    public void SetPaused(bool paused)
    {
        if (IsInStartMenu || IsMissionEnded || IsPaused == paused) return;
        IsPaused = paused;
        Time.timeScale = paused ? 0f : 1f;
        RefreshCursorState();
        PauseChanged?.Invoke(IsPaused);
    }

    private void SetGameState(GameState gameState)
    {
        if (gameState == GameState) return;
        GameState = gameState;
        GameStateChanged?.Invoke(gameState);
    }

    private void OnEnable()
    {
        SetGameState(GameState.Patrol);
        if (MusicManager.Instance != null)
        {
            MusicManager.Instance.PlayPatrolMusic();
        }
    }

    public static bool WasBackPressedThisFrame()
    {
        var keyboard = Keyboard.current;
        if (keyboard != null && keyboard.escapeKey.wasPressedThisFrame) return true;
#if ENABLE_LEGACY_INPUT_MANAGER
        if (Input.GetKeyDown(KeyCode.Escape)) return true;
#endif
        return false;
    }

    private void Update()
    {
        if (ShouldQuitGame)
        {
            QuitGame();
        }

        var keyboard = Keyboard.current;
        var gamepad = Gamepad.current;
        bool backPressed = WasBackPressedThisFrame();
        bool pauseShortcut = (keyboard != null && keyboard.f1Key.wasPressedThisFrame) ||
                             (gamepad != null && gamepad.startButton.wasPressedThisFrame);
        if ((backPressed || pauseShortcut) && !IsInStartMenu && !IsMissionEnded)
        {
            if (IsPaused && StartMenuUI.ActiveInstance != null && StartMenuUI.ActiveInstance.HandleBackInput())
            {
                // Sub-panel or exit confirm handled the back step cleanly.
            }
            else
            {
                TogglePause();
            }
        }

        if (!IsMobileActive && keyboard != null && keyboard.cKey.wasPressedThisFrame)
        {
            Cursor.visible = !Cursor.visible;
            Cursor.lockState = Cursor.visible ? CursorLockMode.None : CursorLockMode.Confined;
        }
    }

    public void InCombat(bool inCombat)
    {
        if (GameState == GameState.GameOver) return;
        if (inCombat)
        {
            if (GameState == GameState.Combat) return;
            if (MusicManager.Instance != null) MusicManager.Instance.PlayCombatMusic();
            SetGameState(GameState.Combat);
            return;
        }

        if (GameState == GameState.Patrol) return;
        if (MusicManager.Instance != null) MusicManager.Instance.PlayPatrolMusic();
        SetGameState(GameState.Patrol);
    }

    public void PlayerWon()
    {
        if (MusicManager.Instance != null) MusicManager.Instance.PlayGameOverMusic();
        SetGameState(GameState.GameOver);
    }

    private void QuitGame()
    {
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }
}