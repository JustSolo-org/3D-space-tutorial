using System;
using UnityEngine;

public class ScoreManager : MonoBehaviour
{
    public static ScoreManager Instance;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStaticState()
    {
        Instance = null;
    }

    public event Action<int> ScoreChanged = delegate { };
    public event Action<int> HighScoreChanged = delegate { };

    public int Score { get; private set; }
    public int HighScore { get; private set; }

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
    }

    public void ResetScore()
    {
        Score = 0;
        ScoreChanged?.Invoke(Score);
    }

    public void AddPoints(int points)
    {
        Score += points;
        ScoreChanged?.Invoke(Score);
        if (Score <= HighScore) return;
        HighScore = Score;
        HighScoreChanged?.Invoke(HighScore);
    }
}