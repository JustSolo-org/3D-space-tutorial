using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

public class Asteroid_Field : MonoBehaviour
{
    [SerializeField] [Range(50, 1000)] private int _asteroidCount = 240;
    [SerializeField] [Range(100f, 5000f)] private float _fieldRadius = 1800f;
    [SerializeField] [Range(0f, 1000f)] private float _minCenterClearance = 150f;
    [SerializeField] [Range(0.5f, 10f)] private float _MaxAsteroidScale = 5f;
    [SerializeField] private float _cullDistance = 1200f;
    [SerializeField] private float _mobileCullDistance = 850f;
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

    public float Radius => _fieldRadius;

    private void Awake()
    {
        _transform = transform;
    }

    private void OnEnable()
    {
        _isMobile = MobileControlSettings.IsMobileInputActive;
        float cullDist = _isMobile ? _mobileCullDistance : _cullDistance;
        _cullDistanceSqr = cullDist * cullDist;
        SpawnAsteroid();
    }

    private void OnDisable()
    {
        _spawned.Clear();
        _cullCursor = 0;
    }

    private void SpawnAsteroid()
    {
        if (_asteroidPrefabs == null || _asteroidPrefabs.Count == 0) return;

        int targetCount = _isMobile ? Mathf.Max(60, Mathf.RoundToInt(_asteroidCount * 0.55f)) : _asteroidCount;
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
        int count = _spawned.Count;
        if (count == 0) return;

        if (_cullReference == null)
        {
            Camera mainCam = Camera.main;
            if (mainCam != null) _cullReference = mainCam.transform;
            else
            {
                GameObject player = GameObject.FindWithTag("Player");
                if (player != null) _cullReference = player.transform;
            }
            if (_cullReference == null) return;
        }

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

        // Gentle tumble only on desktop for close asteroids to avoid mobile PhysX broadphase overhead.
        if (!_isMobile)
        {
            float tumbleSqr = 350f * 350f;
            float dt = Time.deltaTime;
            for (int i = 0; i < _spawned.Count; i++)
            {
                AsteroidEntry entry = _spawned[i];
                if (entry.Go == null || entry.Renderer == null || !entry.Renderer.enabled) continue;
                if ((entry.Transform.position - refPos).sqrMagnitude <= tumbleSqr)
                {
                    entry.Transform.Rotate(entry.SpinAxis, entry.SpinSpeed * dt, Space.Self);
                }
            }
        }
    }
}
