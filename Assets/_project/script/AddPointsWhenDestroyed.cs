using UnityEngine;

public class AddPointsWhenDestroyed : MonoBehaviour
{
    [SerializeField] private int _points = 20;

    private bool _scored;

    private void OnDestroy()
    {
        AddScore();
    }

    private void OnDisable()
    {
        AddScore();
    }

    private void AddScore()
    {
        if (_scored || !Application.isPlaying || !gameObject.scene.isLoaded) return;
        _scored = true;
        ScoreManager scoreManager = ScoreManager.Instance != null ? ScoreManager.Instance : FindAnyObjectByType<ScoreManager>();
        if (scoreManager != null)
        {
            scoreManager.AddPoints(_points);
        }
    }
}