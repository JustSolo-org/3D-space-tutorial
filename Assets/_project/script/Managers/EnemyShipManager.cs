using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Random = UnityEngine.Random;

public class EnemyShipManager : MonoBehaviour
{
    [SerializeField] private GameObject[] _enemyShipPrefabs;
    [SerializeField] private int _maxEnemies = 1;
    [SerializeField] private float _firstSpawnInterval = 10f, _spawnInterval = 30f;
    [SerializeField] private float _minSpawnRange = 500f, _maxSpawnRange = 2000f;
    [SerializeField] private LayerMask _obstacleLayers;
    [SerializeField] private float _spawnClearanceRadius = 150f;

    private List<GameObject> _enemyShips;
    private float _spawnDelay;
    private Transform _transform;
    private bool _missionControlled;
    private Action _onMissionEnemyDestroyed;
    private int _currentMaxEnemies;

    private int MaxEnemies
    {
        get => _currentMaxEnemies;
        set => _currentMaxEnemies = Mathf.Max(value, 0);
    }
    
    private float SpawnInterval { get; set; }
    private int ActiveEnemies => _enemyShips != null ? _enemyShips.Count(e => e != null && e.activeSelf) : 0;
    public int ActiveEnemyCount => ActiveEnemies;

    private bool CanSpawnEnemyShip
    {
        get
        {
            _spawnDelay -= Time.deltaTime;
            return _spawnDelay <= 0f && ActiveEnemies < MaxEnemies;
        }
    }

    private GameObject RandomPrefab => _enemyShipPrefabs[Random.Range(0, _enemyShipPrefabs.Length)];

    private void Awake()
    {
        _transform = transform;
        MaxEnemies = _maxEnemies;
        _currentMaxEnemies = _maxEnemies;
        SpawnInterval = _spawnInterval;
        
        // Cache obstacle layers using actual project layer names
        if (_obstacleLayers == 0)
        {
            _obstacleLayers = LayerMask.GetMask("Player", "PlayerShield", "Asteroid", "Default");
        }
    }

    private void OnEnable()
    {
        _enemyShips = new List<GameObject>();
        _spawnDelay = _firstSpawnInterval;
        // Reset max enemies when re-enabled (fixes permanent reduction bug)
        _currentMaxEnemies = _maxEnemies;
    }

    private void Update()
    {
        if (_missionControlled) return;
        if (_enemyShipPrefabs == null || _enemyShipPrefabs.Length == 0) return;
        if (CanSpawnEnemyShip)
        {
            SpawnEnemyShip();
        }
    }

    public void SetMissionControlled(bool controlled, Action onEnemyDestroyed = null)
    {
        _missionControlled = controlled;
        _onMissionEnemyDestroyed = onEnemyDestroyed;
    }

    public void ClearAllEnemies()
    {
        if (_enemyShips == null) return;
        for (int i = _enemyShips.Count - 1; i >= 0; i--)
        {
            GameObject ship = _enemyShips[i];
            if (ship == null) continue;
            EnemyShipController controller = ship.GetComponent<EnemyShipController>();
            if (controller != null) controller.ShipDestroyed.RemoveListener(OnShipDestroyed);
            Destroy(ship);
        }
        _enemyShips.Clear();
    }

    public GameObject SpawnMissionEnemy(
        float healthScale,
        float shieldScale,
        float minRange,
        float maxRange,
        bool isBoss,
        Vector3? anchorCenter = null,
        Transform objectiveTarget = null,
        float objectiveStandoff = 260f)
    {
        if (_enemyShipPrefabs == null || _enemyShipPrefabs.Length == 0) return null;
        if (_enemyShips == null) _enemyShips = new List<GameObject>();

        Transform player = PlayerShipRegistry.ActiveTelemetry is MonoBehaviour mb ? mb.transform : GameObject.FindWithTag("Player")?.transform;
        Vector3 center = anchorCenter ?? (player != null ? player.position : Vector3.zero);
        
        Vector3 spawnPosition = FindValidSpawnPosition(center, minRange, maxRange, objectiveTarget, objectiveStandoff);

        GameObject enemy = Instantiate(RandomPrefab, _transform);
        enemy.transform.position = spawnPosition;
        EnemyShipController controller = enemy.GetComponent<EnemyShipController>();
        if (controller != null)
        {
            controller.ApplyMissionScaling(healthScale, shieldScale, isBoss);
            if (objectiveTarget != null)
            {
                controller.SetObjectiveTarget(objectiveTarget, objectiveStandoff);
            }
            controller.ShipDestroyed.AddListener(OnShipDestroyed);
        }
        _enemyShips.Add(enemy);
        return enemy;
    }

    private void SpawnEnemyShip()
    {
        Transform player = PlayerShipRegistry.ActiveTelemetry is MonoBehaviour mb ? mb.transform : GameObject.FindWithTag("Player")?.transform;
        Vector3 center = player != null ? player.position : Vector3.zero;
        
        Vector3 spawnPosition = FindValidSpawnPosition(center, _minSpawnRange, _maxSpawnRange);

        GameObject enemy = Instantiate(RandomPrefab, _transform);
        EnemyShipController controller = enemy.GetComponent<EnemyShipController>();
        if (controller != null)
        {
            controller.ShipDestroyed.AddListener(OnShipDestroyed);
        }
        _enemyShips.Add(enemy);
        enemy.transform.position = spawnPosition;
        _spawnDelay = SpawnInterval;
    }

    /// <summary>
    /// Finds a valid spawn position that doesn't intersect with obstacles (station, planet, etc.)
    /// </summary>
    private Vector3 FindValidSpawnPosition(Vector3 center, float minRange, float maxRange, Transform objectiveTarget = null, float objectiveStandoff = 260f)
    {
        const int maxAttempts = 10;
        
        for (int attempt = 0; attempt < maxAttempts; attempt++)
        {
            Vector3 dir = Random.onUnitSphere;
            if (dir.sqrMagnitude < 0.01f) dir = Vector3.forward;
            Vector3 candidate = center + (dir.normalized * Random.Range(minRange, maxRange));

            // Check if too close to objective target (station/escort)
            if (objectiveTarget != null)
            {
                float distToObjective = Vector3.Distance(candidate, objectiveTarget.position);
                if (distToObjective < objectiveStandoff)
                    continue;
            }

            // Check for obstacles (station, planet, asteroids)
            if (Physics.CheckSphere(candidate, _spawnClearanceRadius, _obstacleLayers))
                continue;

            return candidate;
        }

        // Fallback: return last candidate even if not perfect
        Vector3 fallbackDir = Random.onUnitSphere;
        if (fallbackDir.sqrMagnitude < 0.01f) fallbackDir = Vector3.forward;
        return center + (fallbackDir.normalized * Random.Range(minRange, maxRange));
    }

    private void OnShipDestroyed(EntityId id)
    {
        for (int i = 0; i < _enemyShips.Count; ++i)
        {
            GameObject ship = _enemyShips[i];
            if (ship == null || ship.GetEntityId() != id) continue;
            _enemyShips.RemoveAt(i);
            EnemyShipController controller = ship.GetComponent<EnemyShipController>();
            if (controller != null)
            {
                controller.ShipDestroyed.RemoveListener(OnShipDestroyed);
            }
            Destroy(ship);
            if (_missionControlled)
            {
                _onMissionEnemyDestroyed?.Invoke();
            }
            else
            {
                // Don't permanently reduce max enemies - use current max instead
                // MaxEnemies = Mathf.Max(MaxEnemies - 1, _maxEnemies); // BUG: This permanently reduced max enemies
            }
            return;
        }
    }
}