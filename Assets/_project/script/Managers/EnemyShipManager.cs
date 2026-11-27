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
    private int MaxEnemies { get; set; }
    private float SpawnInterval { get; set; }
    private int ActiveEnemies => _enemyShips.Count(e => e != null && e.activeSelf);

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
        if (_enemyShipPrefabs == null || _enemyShipPrefabs.Length == 0) return;
        if (CanSpawnEnemyShip)
        {
            SpawnEnemyShip();
        }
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
            ++MaxEnemies;
            return;
        }
    }
}