using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Orchestrates the active 10-mission campaign run: waves, survival timer, target asteroids, victory/defeat, and star ratings.
/// </summary>
public class MissionManager : MonoBehaviour
{
    public static MissionManager Instance { get; private set; }

    public static event Action<MissionDefinition> AnyMissionStarted;
    public event Action<MissionDefinition> MissionStarted;
    public event Action<MissionResult> MissionFinished;
    public event Action MissionProgressUpdated;

    public MissionDefinition CurrentMission { get; private set; }
    public bool IsMissionActive { get; private set; }
    public int CurrentWaveIndex { get; private set; }
    public int TotalKills { get; private set; }
    public int WaveKills { get; private set; }
    public int WaveSpawned { get; private set; }
    public int AsteroidsDestroyed { get; private set; }
    public float ElapsedSeconds { get; private set; }

    private EnemyShipManager _enemyManager;
    private DamageHandler _playerHull;
    private readonly List<DamageHandler> _targetAsteroids = new List<DamageHandler>();
    private float _spawnCooldown;
    private bool _finished;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
        UnsubscribePlayer();
    }

    public void StartMission(int missionNumber)
    {
        UnsubscribePlayer();
        ClearMissionAsteroids();

        CurrentMission = MissionCatalog.Get(missionNumber);
        IsMissionActive = true;
        _finished = false;
        CurrentWaveIndex = 0;
        TotalKills = 0;
        WaveKills = 0;
        WaveSpawned = 0;
        AsteroidsDestroyed = 0;
        ElapsedSeconds = 0f;
        _spawnCooldown = 1.5f;

        _enemyManager = FindAnyObjectByType<EnemyShipManager>();
        if (_enemyManager != null)
        {
            _enemyManager.SetMissionControlled(true, OnMissionEnemyDestroyed);
        }

        BindPlayer();
        SetupMissionEnvironment();

        MissionStarted?.Invoke(CurrentMission);
        AnyMissionStarted?.Invoke(CurrentMission);
        MissionProgressUpdated?.Invoke();
    }

    private void BindPlayer()
    {
        GameObject player = GameObject.FindWithTag("Player");
        if (player == null) return;
        _playerHull = player.GetComponent<DamageHandler>();
        if (_playerHull != null)
        {
            _playerHull.ObjectDestroyed.AddListener(OnPlayerDestroyed);
        }
    }

    private void UnsubscribePlayer()
    {
        if (_playerHull != null)
        {
            _playerHull.ObjectDestroyed.RemoveListener(OnPlayerDestroyed);
            _playerHull = null;
        }
    }

    private void SetupMissionEnvironment()
    {
        if (CurrentMission == null) return;

        // Spawn extra asteroid hazards if requested (Missions 3 & 6)
        if (CurrentMission.ExtraAsteroidsToSpawn > 0 || CurrentMission.TargetAsteroidsCount > 0)
        {
            var existingHandlers = FindObjectsByType<DamageHandler>();
            List<DamageHandler> candidateAsteroids = new List<DamageHandler>();
            for (int i = 0; i < existingHandlers.Length; i++)
            {
                var h = existingHandlers[i];
                if (h == null) continue;
                if (h.GetComponent<ShipControl>() != null || h.GetComponent<Shield>() != null) continue;
                if (h.gameObject.layer == LayerMask.NameToLayer("Asteroid") || h.name.Contains("Rock", StringComparison.OrdinalIgnoreCase))
                {
                    candidateAsteroids.Add(h);
                }
            }

            // Pick target asteroids for Mission 6 (Shatter Zone)
            if (CurrentMission.TargetAsteroidsCount > 0 && candidateAsteroids.Count > 0)
            {
                Transform player = GameObject.FindWithTag("Player")?.transform;
                if (player != null)
                {
                    candidateAsteroids.Sort((a, b) =>
                        Vector3.Distance(player.position, a.transform.position)
                            .CompareTo(Vector3.Distance(player.position, b.transform.position)));
                }

                int count = Mathf.Min(CurrentMission.TargetAsteroidsCount, candidateAsteroids.Count);
                for (int i = 0; i < count; i++)
                {
                    DamageHandler targetAst = candidateAsteroids[i];
                    _targetAsteroids.Add(targetAst);
                    targetAst.ObjectDestroyed.AddListener(() => OnTargetAsteroidDestroyed(targetAst));
                    if (targetAst.GetComponent<Targetable>() == null)
                    {
                        targetAst.gameObject.AddComponent<Targetable>();
                    }
                    if (UIManager.Instance != null)
                    {
                        UIManager.Instance.AddTarget(targetAst.transform);
                    }
                }
            }
        }
    }

    private void ClearMissionAsteroids()
    {
        _targetAsteroids.Clear();
    }

    private void Update()
    {
        if (!IsMissionActive || _finished || CurrentMission == null) return;
        if (GameManager.Instance != null && (GameManager.Instance.IsInStartMenu || GameManager.Instance.IsPaused)) return;

        ElapsedSeconds += Time.deltaTime;

        // Check time limit failure
        if (CurrentMission.TimeLimitSeconds > 0f && ElapsedSeconds >= CurrentMission.TimeLimitSeconds)
        {
            CompleteMission(false, "TIME EXPIRED");
            return;
        }

        // Check SurviveTimer victory
        if (CurrentMission.ObjectiveType == MissionObjectiveType.SurviveTimer &&
            ElapsedSeconds >= CurrentMission.SurviveSeconds)
        {
            CompleteMission(true, "SECTOR DEFENDED");
            return;
        }

        UpdateWaveSpawning();
        MissionProgressUpdated?.Invoke();
    }

    private void UpdateWaveSpawning()
    {
        if (_enemyManager == null || CurrentMission.Waves == null || CurrentWaveIndex >= CurrentMission.Waves.Count) return;

        MissionWave wave = CurrentMission.Waves[CurrentWaveIndex];
        _spawnCooldown -= Time.deltaTime;
        if (_spawnCooldown > 0f) return;

        int active = _enemyManager.ActiveEnemyCount;
        if (WaveSpawned < wave.EnemyCount && active < wave.MaxSimultaneous)
        {
            _enemyManager.SpawnMissionEnemy(wave.HealthScale, wave.ShieldScale, wave.MinSpawnRange, wave.MaxSpawnRange, wave.IsBoss);
            WaveSpawned++;
            _spawnCooldown = 1.6f;
        }
    }

    private void OnMissionEnemyDestroyed()
    {
        if (!IsMissionActive || _finished) return;
        TotalKills++;
        WaveKills++;

        if (CurrentMission.ObjectiveType != MissionObjectiveType.SurviveTimer &&
            CurrentWaveIndex < CurrentMission.Waves.Count)
        {
            MissionWave wave = CurrentMission.Waves[CurrentWaveIndex];
            if (WaveKills >= wave.EnemyCount)
            {
                CurrentWaveIndex++;
                WaveKills = 0;
                WaveSpawned = 0;
                _spawnCooldown = 2.0f;

                if (CurrentWaveIndex >= CurrentMission.Waves.Count)
                {
                    TryCheckStandardVictory();
                }
            }
        }

        MissionProgressUpdated?.Invoke();
    }

    private void OnTargetAsteroidDestroyed(DamageHandler asteroid)
    {
        if (!IsMissionActive || _finished) return;
        AsteroidsDestroyed++;
        _targetAsteroids.Remove(asteroid);
        TryCheckStandardVictory();
        MissionProgressUpdated?.Invoke();
    }

    private void TryCheckStandardVictory()
    {
        if (CurrentMission == null || _finished) return;

        bool wavesDone = CurrentWaveIndex >= CurrentMission.Waves.Count;
        bool asteroidsDone = CurrentMission.ObjectiveType != MissionObjectiveType.ClearTargetsAndEnemies ||
                             AsteroidsDestroyed >= CurrentMission.TargetAsteroidsCount;

        if (wavesDone && asteroidsDone)
        {
            CompleteMission(true, "OBJECTIVE COMPLETE");
        }
    }

    private void OnPlayerDestroyed()
    {
        if (!IsMissionActive || _finished) return;
        CompleteMission(false, "SHIP DESTROYED");
    }

    private void CompleteMission(bool victory, string summaryLine)
    {
        _finished = true;
        IsMissionActive = false;

        float hullPct = 0f;
        if (_playerHull != null && _playerHull.MaxHealth > 0)
        {
            hullPct = Mathf.Clamp01((float)_playerHull.Health / _playerHull.MaxHealth);
        }

        int stars = 0;
        if (victory)
        {
            stars = 1;
            if (CurrentMission.ObjectiveType == MissionObjectiveType.SurviveTimer)
            {
                if (TotalKills >= Mathf.Max(2, CurrentMission.BonusKillsRequired / 2)) stars = 2;
                if (TotalKills >= CurrentMission.BonusKillsRequired && hullPct >= 0.5f) stars = 3;
            }
            else
            {
                if (ElapsedSeconds <= CurrentMission.ParTimeSeconds) stars = 2;
                if (stars == 2 && hullPct >= 0.6f) stars = 3;
                else if (hullPct >= 0.75f) stars = Mathf.Max(stars, 2);
            }

            CampaignProgress.RecordVictory(CurrentMission.MissionNumber, stars);
            if (GameManager.Instance != null)
            {
                GameManager.Instance.PlayerWon();
            }
        }

        if (GameManager.Instance != null)
        {
            GameManager.Instance.SetMissionEnded(true);
        }
        else
        {
            Time.timeScale = 0f;
        }

        MissionFinished?.Invoke(new MissionResult
        {
            MissionNumber = CurrentMission.MissionNumber,
            Victory = victory,
            Stars = stars,
            ElapsedSeconds = ElapsedSeconds,
            Kills = TotalKills,
            HullPercent = hullPct,
            SummaryLine = summaryLine
        });
    }

    public string GetObjectiveHudText()
    {
        if (CurrentMission == null) return string.Empty;

        switch (CurrentMission.ObjectiveType)
        {
            case MissionObjectiveType.SurviveTimer:
                float remain = Mathf.Max(0f, CurrentMission.SurviveSeconds - ElapsedSeconds);
                return $"M{CurrentMission.MissionNumber}: SURVIVE {FormatTime(remain)}  |  KILLS {TotalKills}";

            case MissionObjectiveType.ClearTargetsAndEnemies:
                return $"M{CurrentMission.MissionNumber}: ROCKS {AsteroidsDestroyed}/{CurrentMission.TargetAsteroidsCount}  |  FIGHTERS {TotalKills}/{CurrentMission.TotalEnemyCount}";

            default:
                string waveLabel = CurrentWaveIndex < CurrentMission.Waves.Count
                    ? CurrentMission.Waves[CurrentWaveIndex].Label
                    : "CLEAR";
                string timerPart = CurrentMission.TimeLimitSeconds > 0f
                    ? $"  |  {FormatTime(Mathf.Max(0f, CurrentMission.TimeLimitSeconds - ElapsedSeconds))}"
                    : string.Empty;
                return $"M{CurrentMission.MissionNumber} ({waveLabel}): {TotalKills}/{CurrentMission.TotalEnemyCount}{timerPart}";
        }
    }

    public static string FormatTime(float seconds)
    {
        int total = Mathf.Max(0, Mathf.FloorToInt(seconds));
        int mins = total / 60;
        int secs = total % 60;
        return $"{mins:0}:{secs:00}";
    }
}
