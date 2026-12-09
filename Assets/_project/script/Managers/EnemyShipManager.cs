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

    private List<GameObject> _enemyShips;
    private float _spawnDelay;
    private Transform _transform;
    private bool _missionControlled;
    private Action _onMissionEnemyDestroyed;

    private int MaxEnemies { get; set; }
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
        SpawnInterval = _spawnInterval;
    }

    private void OnEnable()
    {
        _enemyShips = new List<GameObject>();
        _spawnDelay = _firstSpawnInterval;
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

    public GameObject SpawnMissionEnemy(float healthScale, float shieldScale, float minRange, float maxRange, bool isBoss)
    {
        if (_enemyShipPrefabs == null || _enemyShipPrefabs.Length == 0) return null;
        if (_enemyShips == null) _enemyShips = new List<GameObject>();

        Transform player = GameObject.FindWithTag("Player")?.transform;
        Vector3 center = player != null ? player.position : Vector3.zero;
        Vector3 dir = Random.onUnitSphere;
        if (dir.sqrMagnitude < 0.01f) dir = Vector3.forward;
        Vector3 spawnPosition = center + (dir.normalized * Random.Range(minRange, maxRange));

        GameObject enemy = Instantiate(RandomPrefab, _transform);
        enemy.transform.position = spawnPosition;
        EnemyShipController controller = enemy.GetComponent<EnemyShipController>();
        if (controller != null)
        {
            controller.ApplyMissionScaling(healthScale, shieldScale, isBoss);
            controller.ShipDestroyed.AddListener(OnShipDestroyed);
        }
        _enemyShips.Add(enemy);
        return enemy;
    }

    private void SpawnEnemyShip()
    {
        Vector3 spawnPosition = Random.insideUnitSphere * Random.Range(_minSpawnRange, _maxSpawnRange);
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
                ++MaxEnemies;
            }
            return;
        }
    }
}