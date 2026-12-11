using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Orchestrates the 12-mission campaign: additive mission scene loading, waves, survival timer,
/// target asteroids, VIP defend/escort setup, victory/defeat, and star ratings.
/// </summary>
public class MissionManager : MonoBehaviour
{
    public static MissionManager Instance { get; private set; }

    public static event Action<MissionDefinition> AnyMissionStarted;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStaticState()
    {
        Instance = null;
        AnyMissionStarted = null;
    }
    public event Action<MissionDefinition> MissionStarted;
    public event Action<MissionResult> MissionFinished;
    public event Action MissionProgressUpdated;

    public MissionDefinition CurrentMission { get; private set; }
    public bool IsMissionActive { get; private set; }
    public bool IsTransitioningMission { get; private set; }
    public int CurrentWaveIndex { get; private set; }
    public int TotalKills { get; private set; }
    public int WaveKills { get; private set; }
    public int WaveSpawned { get; private set; }
    public int AsteroidsDestroyed { get; private set; }
    public float ElapsedSeconds { get; private set; }

    private EnemyShipManager _enemyManager;
    private DamageHandler _playerHull;
    private readonly List<Asteroid> _targetAsteroids = new List<Asteroid>();
    private readonly HashSet<EntityId> _targetAsteroidIds = new HashSet<EntityId>();
    private float _spawnCooldown;
    private bool _finished;
    private SpaceStationController _activeStation;
    private EscortShipController _activeEscort;
    private Coroutine _missionLoadCoroutine;

    public Transform ActiveVipTarget { get; private set; }
    public string ActiveVipRoleLabel { get; private set; }

    public bool IsMissionTarget(EntityId id)
    {
        return id != EntityId.None && _targetAsteroidIds.Contains(id);
    }

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
        
        // Subscribe to player spawn events to handle race conditions
        PlayerShipRegistry.OnPlayerRegistered += OnPlayerRegistered;
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
        if (_missionLoadCoroutine != null)
        {
            StopCoroutine(_missionLoadCoroutine);
            _missionLoadCoroutine = null;
        }
        UnsubscribePlayer();
        UnsubscribeVip();
        ClearMissionAsteroids();
        PlayerShipRegistry.OnPlayerRegistered -= OnPlayerRegistered;
    }

    private void OnPlayerRegistered(ShipControl player)
    {
        // If mission is active and player wasn't bound yet, bind now
        if ((IsMissionActive || IsTransitioningMission) && _playerHull == null)
        {
            BindPlayer();
            if (CurrentMission != null && ActiveVipTarget != null)
            {
                Vector3 vipPos = ActiveVipTarget.position;
                if (CurrentMission.ObjectiveType == MissionObjectiveType.DefendStructure)
                {
                    PositionPlayerNear(vipPos + new Vector3(0f, 90f, -460f), vipPos);
                }
                else if (CurrentMission.ObjectiveType == MissionObjectiveType.EscortConvoy && _activeEscort != null)
                {
                    PositionPlayerNear(vipPos + new Vector3(-75f, 30f, -90f), vipPos + _activeEscort.transform.forward * 300f);
                }
            }
        }
    }

    public void StartMission(int missionNumber)
    {
        if (_missionLoadCoroutine != null)
        {
            StopCoroutine(_missionLoadCoroutine);
            _missionLoadCoroutine = null;
        }

        UnsubscribePlayer();
        UnsubscribeVip();
        ClearMissionAsteroids();

        CurrentMission = MissionCatalog.Get(missionNumber);
        IsMissionActive = false;
        IsTransitioningMission = true;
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
            _enemyManager.ClearAllEnemies();
            _enemyManager.SetMissionControlled(true, OnMissionEnemyDestroyed);
        }

        _missionLoadCoroutine = StartCoroutine(LoadEnvironmentAndBeginMission(CurrentMission));
    }

    private IEnumerator LoadEnvironmentAndBeginMission(MissionDefinition mission)
    {
        string targetSceneName = mission != null ? mission.SceneName : string.Empty;
        Scene loadedEnvScene = default;

        if (!string.IsNullOrEmpty(targetSceneName))
        {
            // Unload any previously loaded additive mission environment scenes that don't match the requested mission.
            for (int i = SceneManager.sceneCount - 1; i >= 0; i--)
            {
                Scene openScene = SceneManager.GetSceneAt(i);
                if (!openScene.IsValid() || !openScene.isLoaded) continue;
                if (openScene.name.StartsWith("Mission_", StringComparison.OrdinalIgnoreCase) &&
                    !string.Equals(openScene.name, targetSceneName, StringComparison.OrdinalIgnoreCase))
                {
                    AsyncOperation unloadOp = SceneManager.UnloadSceneAsync(openScene);
                    if (unloadOp != null)
                    {
                        while (!unloadOp.isDone) yield return null;
                    }
                }
            }

            Scene existing = SceneManager.GetSceneByName(targetSceneName);
            if (existing.IsValid() && existing.isLoaded)
            {
                loadedEnvScene = existing;
            }
            else if (Application.CanStreamedLevelBeLoaded(targetSceneName))
            {
                AsyncOperation loadOp = SceneManager.LoadSceneAsync(targetSceneName, LoadSceneMode.Additive);
                if (loadOp != null)
                {
                    while (!loadOp.isDone) yield return null;
                }
                loadedEnvScene = SceneManager.GetSceneByName(targetSceneName);
            }
            else
            {
                Debug.LogWarning($"[MissionManager] Environment scene '{targetSceneName}' is not in Build Settings; falling back to active scene.");
            }
        }

        if (loadedEnvScene.IsValid() && loadedEnvScene.isLoaded)
        {
            SceneManager.SetActiveScene(loadedEnvScene);
        }

        SkyboxSetter skyboxSetter = FindAnyObjectByType<SkyboxSetter>();
        if (skyboxSetter != null)
        {
            skyboxSetter.SyncFromActiveScene(mission != null ? mission.MissionNumber : 1);
        }

        BindPlayer();
        SetupMissionEnvironment(loadedEnvScene);

        IsTransitioningMission = false;
        IsMissionActive = true;
        _missionLoadCoroutine = null;

        MissionStarted?.Invoke(CurrentMission);
        AnyMissionStarted?.Invoke(CurrentMission);
        MissionProgressUpdated?.Invoke();
    }

    private void BindPlayer()
    {
        // Try PlayerShipRegistry first (no FindWithTag)
        if (PlayerShipRegistry.ActiveTelemetry is ShipControl shipControl)
        {
            _playerHull = shipControl.HullDamageHandler;
        }
        else
        {
            // Fallback to FindWithTag if registry not ready
            GameObject player = GameObject.FindWithTag("Player");
            if (player == null) return;
            _playerHull = player.GetComponent<DamageHandler>();
        }
        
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

    private void SetupMissionEnvironment(Scene envScene)
    {
        if (CurrentMission == null) return;

        ActiveVipTarget = null;
        ActiveVipRoleLabel = string.Empty;

        // Apply default mission spawn point from environment scene when not overridden by VIP missions.
        if (CurrentMission.ObjectiveType != MissionObjectiveType.DefendStructure &&
            CurrentMission.ObjectiveType != MissionObjectiveType.EscortConvoy)
        {
            Transform spawnPoint = FindSpawnPointInScene(envScene);
            if (spawnPoint != null)
            {
                PositionPlayerNear(spawnPoint.position, spawnPoint.position + (spawnPoint.forward * 300f));
            }
        }

        var station = FindAnyObjectByType<SpaceStationController>(FindObjectsInactive.Include);
        var escort = FindAnyObjectByType<EscortShipController>(FindObjectsInactive.Include);

        if (CurrentMission.ObjectiveType == MissionObjectiveType.DefendStructure && station != null)
        {
            _activeStation = station;
            _activeStation.ResetForMission(enableActiveDefense: true);
            _activeStation.OnStationDestroyed += OnVipDestroyed;
            ActiveVipTarget = _activeStation.transform;
            ActiveVipRoleLabel = "DEFEND";
            PositionPlayerNear(_activeStation.transform.position + new Vector3(0f, 90f, -460f), _activeStation.transform.position);
        }
        else if (station != null)
        {
            station.ResetForMission(enableActiveDefense: false);
        }

        if (CurrentMission.ObjectiveType == MissionObjectiveType.EscortConvoy && escort != null)
        {
            _activeEscort = escort;
            _activeEscort.ResetAndLaunchEscort();
            _activeEscort.OnEscortDestroyed += OnVipDestroyed;
            _activeEscort.OnDestinationReached += OnEscortArrived;
            ActiveVipTarget = _activeEscort.transform;
            ActiveVipRoleLabel = "ESCORT";
            Vector3 escortStart = _activeEscort.transform.position;
            PositionPlayerNear(escortStart + new Vector3(-75f, 30f, -90f), escortStart + _activeEscort.transform.forward * 300f);
        }
        else if (escort != null)
        {
            escort.HaltEscort();
            escort.gameObject.SetActive(false);
        }

        // Select destructible target asteroids for ClearTargetsAndEnemies (Mission 6: Shatter Zone)
        if (CurrentMission.TargetAsteroidsCount > 0)
        {
            var allAsteroids = FindObjectsByType<Asteroid>(FindObjectsInactive.Exclude);
            List<Asteroid> candidateAsteroids = new List<Asteroid>(allAsteroids.Length);
            for (int i = 0; i < allAsteroids.Length; i++)
            {
                Asteroid ast = allAsteroids[i];
                if (ast == null) continue;
                if (envScene.IsValid() && ast.gameObject.scene != envScene) continue;
                candidateAsteroids.Add(ast);
            }

            if (candidateAsteroids.Count > 0)
            {
                Transform player = PlayerShipRegistry.PlayerTransform;
                if (player != null)
                {
                    Vector3 playerPos = player.position;
                    candidateAsteroids.Sort((a, b) =>
                        Vector3.Distance(playerPos, a.transform.position)
                            .CompareTo(Vector3.Distance(playerPos, b.transform.position)));
                }

                int count = Mathf.Min(CurrentMission.TargetAsteroidsCount, candidateAsteroids.Count);
                for (int i = 0; i < count; i++)
                {
                    Asteroid targetAst = candidateAsteroids[i];
                    _targetAsteroids.Add(targetAst);
                    _targetAsteroidIds.Add(targetAst.transform.GetEntityId());
                    targetAst.Destroyed += OnTargetAsteroidDestroyed;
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

    private static Transform FindSpawnPointInScene(Scene scene)
    {
        if (!scene.IsValid() || !scene.isLoaded) return null;
        GameObject[] roots = scene.GetRootGameObjects();
        for (int i = 0; i < roots.Length; i++)
        {
            if (roots[i] != null && roots[i].name == "PlayerSpawnPoint")
            {
                return roots[i].transform;
            }
        }
        return null;
    }

    private void ClearMissionAsteroids()
    {
        for (int i = 0; i < _targetAsteroids.Count; i++)
        {
            if (_targetAsteroids[i] != null)
            {
                _targetAsteroids[i].Destroyed -= OnTargetAsteroidDestroyed;
            }
        }
        _targetAsteroids.Clear();
        _targetAsteroidIds.Clear();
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
            Vector3? anchor = ActiveVipTarget != null ? ActiveVipTarget.position : null;
            float standoff = CurrentMission.ObjectiveType == MissionObjectiveType.DefendStructure ? 290f : 185f;
            _enemyManager.SpawnMissionEnemy(
                wave.HealthScale,
                wave.ShieldScale,
                wave.MinSpawnRange,
                wave.MaxSpawnRange,
                wave.IsBoss,
                anchor,
                ActiveVipTarget,
                standoff);
            WaveSpawned++;
            _spawnCooldown = 1.6f;
        }
    }

    private void PositionPlayerNear(Vector3 pos, Vector3 lookTarget)
    {
        // Use PlayerShipRegistry for player reference (no FindWithTag)
        Transform player = PlayerShipRegistry.ActiveTelemetry is MonoBehaviour mb
            ? mb.transform
            : null;
            
        if (player == null) return;

        // Smooth teleport: zero velocity first, then position
        Rigidbody rb = player.GetComponent<Rigidbody>();
        if (rb != null)
        {
            rb.linearVelocity = Vector3.zero;
            rb.angularVelocity = Vector3.zero;
            rb.Sleep();
        }

        player.position = pos;
        Vector3 dir = (lookTarget - pos).normalized;
        if (dir.sqrMagnitude > 0.001f)
        {
            player.rotation = Quaternion.LookRotation(dir, Vector3.up);
        }

        if (rb != null)
        {
            rb.WakeUp();
        }
    }

    private void UnsubscribeVip()
    {
        if (_activeStation != null)
        {
            _activeStation.OnStationDestroyed -= OnVipDestroyed;
            _activeStation = null;
        }
        if (_activeEscort != null)
        {
            _activeEscort.OnEscortDestroyed -= OnVipDestroyed;
            _activeEscort.OnDestinationReached -= OnEscortArrived;
            _activeEscort = null;
        }
        ActiveVipTarget = null;
        ActiveVipRoleLabel = string.Empty;
    }

    private void OnVipDestroyed()
    {
        if (!IsMissionActive || _finished) return;
        string msg = CurrentMission.ObjectiveType == MissionObjectiveType.DefendStructure
            ? "STATION DESTROYED"
            : "CONVOY FREIGHTER DESTROYED";
        CompleteMission(false, msg);
    }

    private void OnEscortArrived()
    {
        if (!IsMissionActive || _finished) return;
        CompleteMission(true, "CONVOY REACHED JUMP GATE");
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

    private void OnTargetAsteroidDestroyed(Asteroid asteroid)
    {
        if (asteroid != null)
        {
            asteroid.Destroyed -= OnTargetAsteroidDestroyed;
            _targetAsteroidIds.Remove(asteroid.transform.GetEntityId());
            _targetAsteroids.Remove(asteroid);
        }
        if (!IsMissionActive || _finished) return;
        AsteroidsDestroyed++;
        TryCheckStandardVictory();
        MissionProgressUpdated?.Invoke();
    }

    private void TryCheckStandardVictory()
    {
        if (CurrentMission == null || _finished) return;
        if (CurrentMission.ObjectiveType == MissionObjectiveType.EscortConvoy ||
            CurrentMission.ObjectiveType == MissionObjectiveType.SurviveTimer)
        {
            return;
        }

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

            case MissionObjectiveType.DefendStructure:
                int stShd = _activeStation != null ? Mathf.RoundToInt(_activeStation.ShieldPercent * 100f) : 0;
                int stHull = _activeStation != null ? Mathf.RoundToInt(_activeStation.HullPercent * 100f) : 0;
                return $"M{CurrentMission.MissionNumber} DEFEND HUB: KILLS {TotalKills}/{CurrentMission.TotalEnemyCount}  |  SHD {stShd}%  HULL {stHull}%";

            case MissionObjectiveType.EscortConvoy:
                int esPct = _activeEscort != null ? Mathf.RoundToInt(_activeEscort.RouteProgress * 100f) : 0;
                int esShd = _activeEscort != null ? Mathf.RoundToInt(_activeEscort.ShieldPercent * 100f) : 0;
                int esHull = _activeEscort != null ? Mathf.RoundToInt(_activeEscort.HullPercent * 100f) : 0;
                return $"M{CurrentMission.MissionNumber} ESCORT: GATE {esPct}%  |  AEGIS SHD {esShd}%  HULL {esHull}%";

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
