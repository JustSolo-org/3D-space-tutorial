using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;

public class UIManager : MonoBehaviour
{
    public static UIManager Instance;

    [SerializeField] private TargetIndicator _targetIndicatorPrefab;
    [SerializeField] private Canvas _mainCanvas;
    [SerializeField] private TMP_Text _scoreText, _highScoreText;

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
        SubscribeToEvents();
    }

    private void OnDisable()
    {
        UnsubscribeFromEvents();
    }

    private void Start()
    {
        ResolveScoreTextReferences();
        SubscribeToEvents();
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
            GameObject player = GameObject.FindWithTag("Player");
            if (player != null)
            {
                _playerTransform = player.transform;
                _playerShipControl = player.GetComponent<ShipControl>();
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

    public void UpdateTargetIndicators(List<Transform> targets, EntityId lockedOnTarget)
    {
        if (_targetIndicators == null) return;
        for (int i = _targetIndicators.Count - 1; i >= 0; i--)
        {
            var targetIndicator = _targetIndicators[i];
            if (targetIndicator == null)
            {
                _targetIndicators.RemoveAt(i);
                continue;
            }

            bool inRange = targets != null && targets.Any(target => target != null && target.GetEntityId() == targetIndicator.Key);
            targetIndicator.gameObject.SetActive(inRange);
            targetIndicator.LockedOn = targetIndicator.Key == lockedOnTarget;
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
        if (_scoreText != null) _scoreText.text = score.ToString();
    }

    private void OnHighScoreChanged(int highScore)
    {
        ResolveScoreTextReferences();
        if (_highScoreText != null) _highScoreText.text = highScore.ToString();
    }
}