using System;
using UnityEngine;
using UnityEngine.InputSystem;

public class GameManager : MonoBehaviour
{
    public static GameManager Instance;

    public event Action<GameState> GameStateChanged = delegate { };

    public GameState GameState { get; private set; }

    private bool ShouldQuitGame => Keyboard.current != null && Keyboard.current.escapeKey.wasReleasedThisFrame;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
    }

    private void Start()
    {
        Cursor.lockState = CursorLockMode.Confined;
        Cursor.visible = false;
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

    private void Update()
    {
        if (ShouldQuitGame)
        {
            QuitGame();
        }

        var keyboard = Keyboard.current;
        var gamepad = Gamepad.current;
        bool pausePressed = (keyboard != null && keyboard.f1Key.wasPressedThisFrame) ||
                            (gamepad != null && gamepad.startButton.wasPressedThisFrame);
        if (pausePressed)
        {
            Time.timeScale = Mathf.Approximately(Time.timeScale, 0f) ? 1f : 0f;
        }

        if (keyboard != null && keyboard.cKey.wasPressedThisFrame)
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