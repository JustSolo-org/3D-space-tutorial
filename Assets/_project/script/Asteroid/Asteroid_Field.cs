using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

public class Asteroid_Field : MonoBehaviour
{
    [SerializeField] [Range(50, 1000)] private int _asteroidCount = 340;
    [SerializeField] [Range(100f, 5000f)] private float _fieldRadius = 850f;
    [SerializeField] [Range(0f, 1000f)] private float _minCenterClearance = 110f;
    [SerializeField] [Range(0.5f, 10f)] private float _MaxAsteroidScale = 5f;
    [SerializeField] private float _cullDistance = 1200f;
    [SerializeField] private float _mobileCullDistance = 1000f;
    [SerializeField] private List<GameObject> _asteroidPrefabs;

    private struct AsteroidEntry
    {
        public GameObject Go;
        public Transform Transform;
        public Renderer Renderer;
        public Vector3 SpinAxis;
        public float SpinSpeed;
    }

    private Transform _transform;
    private Transform _cullReference;
    private readonly List<AsteroidEntry> _spawned = new List<AsteroidEntry>();
    private int _cullCursor;
    private float _cullDistanceSqr;
    private bool _isMobile;
    private int _tumbleCursor; // Cursor for distributed tumble processing

    public float Radius => _fieldRadius;
    public int AsteroidCount => _asteroidCount;

    public void Configure(int asteroidCount, float fieldRadius, float minCenterClearance, float maxAsteroidScale)
    {
        _asteroidCount = Mathf.Clamp(asteroidCount, 20, 1000);
        _fieldRadius = Mathf.Clamp(fieldRadius, 100f, 5000f);
        _minCenterClearance = Mathf.Clamp(minCenterClearance, 0f, 1000f);
        _MaxAsteroidScale = Mathf.Clamp(maxAsteroidScale, 0.5f, 10f);
    }

    private void Awake()
    {
        _transform = transform;
    }

    private void OnEnable()
    {
        _isMobile = MobileControlSettings.IsMobileInputActive;
        float cullDist = _isMobile ? _mobileCullDistance : _cullDistance;
        _cullDistanceSqr = cullDist * cullDist;
        if (_spawned.Count == 0)
        {
            SpawnAsteroid();
        }
    }

    private void OnDisable()
    {
        if (gameObject.scene.isLoaded)
        {
            for (int i = 0; i < _spawned.Count; i++)
            {
                if (_spawned[i].Go != null) Destroy(_spawned[i].Go);
            }
        }
        _spawned.Clear();
        _cullCursor = 0;
        _tumbleCursor = 0;
    }

    private void SpawnAsteroid()
    {
        if (_asteroidPrefabs == null || _asteroidPrefabs.Count == 0) return;

        int targetCount = _isMobile ? Mathf.Max(48, Mathf.RoundToInt(_asteroidCount * 0.40f)) : _asteroidCount;
        float minRadius = Mathf.Min(_minCenterClearance, _fieldRadius * 0.4f);

        for (int i = 0; i < targetCount; i++)
        {
            Vector3 dir = Random.onUnitSphere;
            if (dir.sqrMagnitude < 0.001f) dir = Vector3.forward;
            float t = Mathf.Pow(Random.value, 0.3333f);
            float dist = Mathf.Lerp(minRadius, _fieldRadius, t);
            Vector3 spawnPos = _transform.position + dir * dist;

            GameObject asteroid = Instantiate(
                _asteroidPrefabs[Random.Range(0, _asteroidPrefabs.Count)],
                spawnPos,
                Random.rotation,
                _transform);

            asteroid.transform.localScale = Vector3.one * Random.Range(0.5f, _MaxAsteroidScale);

            if (asteroid.TryGetComponent<Rigidbody>(out Rigidbody rb))
            {
                rb.isKinematic = true;
                rb.useGravity = false;
            }

            Renderer rend = asteroid.GetComponentInChildren<Renderer>();
            if (rend != null)
            {
                rend.shadowCastingMode = ShadowCastingMode.Off;
                rend.receiveShadows = false;
            }

            _spawned.Add(new AsteroidEntry
            {
                Go = asteroid,
                Transform = asteroid.transform,
                Renderer = rend,
                SpinAxis = Random.onUnitSphere,
                SpinSpeed = Random.Range(2f, 14f)
            });
        }
    }

    private void Update()
    {
        if (Time.timeScale <= 0f || GameManager.IsGameplayBlocked) return;
        int count = _spawned.Count;
        if (count == 0) return;

        // Ensure cull reference is valid - use PlayerShipRegistry for player, fallback to camera
        if (_cullReference == null)
        {
            _cullReference = GetCullReference();
        }
        
        // If still null after all fallbacks, skip this frame
        if (_cullReference == null) return;

        Vector3 refPos = _cullReference.position;
        int checks = Mathf.Min(32, count);
        for (int i = 0; i < checks; i++)
        {
            if (_cullCursor >= _spawned.Count) _cullCursor = 0;
            AsteroidEntry entry = _spawned[_cullCursor];
            if (entry.Go == null)
            {
                _spawned.RemoveAt(_cullCursor);
                if (_spawned.Count == 0) return;
                continue;
            }

            if (entry.Renderer != null)
            {
                float distSqr = (entry.Transform.position - refPos).sqrMagnitude;
                bool visible = distSqr <= _cullDistanceSqr;
                if (entry.Renderer.enabled != visible)
                {
                    entry.Renderer.enabled = visible;
                }
            }

            _cullCursor++;
        }

        // Gentle tumble only on desktop for close asteroids - distribute across frames
        if (!_isMobile)
        {
            float tumbleSqr = 350f * 350f;
            float dt = Time.deltaTime;
            
            // Process up to 20 asteroids per frame for tumble (distributes load)
            int tumbleChecks = Mathf.Min(20, count);
            for (int i = 0; i < tumbleChecks; i++)
            {
                if (_tumbleCursor >= _spawned.Count) _tumbleCursor = 0;
                AsteroidEntry entry = _spawned[_tumbleCursor];
                
                if (entry.Go != null && entry.Renderer != null && entry.Renderer.enabled)
                {
                    if ((entry.Transform.position - refPos).sqrMagnitude <= tumbleSqr)
                    {
                        entry.Transform.Rotate(entry.SpinAxis, entry.SpinSpeed * dt, Space.Self);
                    }
                }
                
                _tumbleCursor++;
            }
        }
    }

    /// <summary>
    /// Gets the reference transform for culling (camera or player)
    /// </summary>
    private Transform GetCullReference()
    {
        // Try PlayerShipRegistry first (no FindWithTag)
        if (PlayerShipRegistry.ActiveTelemetry is MonoBehaviour mb && mb != null)
        {
            return mb.transform;
        }
        
        // Try main camera
        Camera mainCam = Camera.main;
        if (mainCam != null)
        {
            return mainCam.transform;
        }
        
        // Last resort: FindWithTag (only if registry and camera failed)
        GameObject player = GameObject.FindWithTag("Player");
        if (player != null)
        {
            return player.transform;
        }
        
        return null;
    }
}
