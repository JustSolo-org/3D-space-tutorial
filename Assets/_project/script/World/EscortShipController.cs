using System;
using UnityEngine;

/// <summary>
/// Controls a physical 3D friendly Capital Escort Freighter navigating along multi-waypoint deep space routes.
/// Drives Shield + Hull telemetry, engine VFX glow, and Escort Convoy mission completion.
/// </summary>
public class EscortShipController : MonoBehaviour
{
    [Header("Identity & Vitals")]
    [SerializeField] private string _displayName = "HMS AEGIS FREIGHTER";
    [SerializeField] private int _maxHull = 14000;
    [SerializeField] private int _maxShield = 10000;

    [Header("Navigation")]
    [SerializeField] private float _cruiseSpeed = 24f;
    [SerializeField] private float _turnSpeedDeg = 28f;
    [SerializeField] private float _waypointReachRadius = 65f;
    [SerializeField] private Transform[] _routeWaypoints = Array.Empty<Transform>();

    [Header("References")]
    [SerializeField] private DamageHandler _hullDamage;
    [SerializeField] private Shield _shield;
    [SerializeField] private ShipEngine[] _engines = Array.Empty<ShipEngine>();

    private int _currentWaypointIndex;
    private float _totalRouteDistance = 1f;
    private float _traveledDistance;
    private Vector3 _lastPos;
    private bool _moving;
    private Rigidbody _rigidbody;

    public string DisplayName => _displayName;
    public int HullHealth => _hullDamage != null ? _hullDamage.Health : 0;
    public int HullMaxHealth => _hullDamage != null ? Mathf.Max(1, _hullDamage.MaxHealth) : _maxHull;
    public int ShieldHealth => _shield != null && _shield.gameObject.activeInHierarchy ? _shield.CurrentHealth : 0;
    public int ShieldMaxHealth => _shield != null ? Mathf.Max(1, _shield.MaxHealth) : _maxShield;
    public float HullPercent => Mathf.Clamp01((float)HullHealth / HullMaxHealth);
    public float ShieldPercent => Mathf.Clamp01((float)ShieldHealth / ShieldMaxHealth);
    public float RouteProgress => Mathf.Clamp01(_traveledDistance / Mathf.Max(1f, _totalRouteDistance));
    public bool IsDestroyed { get; private set; }
    public bool HasReachedDestination { get; private set; }

    public event Action OnEscortDestroyed;
    public event Action OnDestinationReached;

    private void Awake()
    {
        if (_hullDamage == null) _hullDamage = GetComponent<DamageHandler>();
        if (_shield == null) _shield = GetComponentInChildren<Shield>(true);
        if (_engines == null || _engines.Length == 0) _engines = GetComponentsInChildren<ShipEngine>(true);
        _rigidbody = GetComponent<Rigidbody>();
    }

    private void OnEnable()
    {
        if (_hullDamage != null)
            _hullDamage.ObjectDestroyed.AddListener(HandleHullDestroyed);
    }

    private void OnDisable()
    {
        if (_hullDamage != null)
            _hullDamage.ObjectDestroyed.RemoveListener(HandleHullDestroyed);
    }

    public void SetRouteWaypoints(Transform[] waypoints)
    {
        _routeWaypoints = waypoints ?? Array.Empty<Transform>();
    }

    public void ResetAndLaunchEscort()
    {
        IsDestroyed = false;
        HasReachedDestination = false;
        _currentWaypointIndex = 0;
        _traveledDistance = 0f;

        gameObject.SetActive(true);

        if (_routeWaypoints != null && _routeWaypoints.Length > 0 && _routeWaypoints[0] != null)
        {
            transform.position = _routeWaypoints[0].position;
            if (_routeWaypoints.Length > 1 && _routeWaypoints[1] != null)
            {
                Vector3 dir = (_routeWaypoints[1].position - _routeWaypoints[0].position).normalized;
                if (dir.sqrMagnitude > 0.001f)
                    transform.rotation = Quaternion.LookRotation(dir, Vector3.up);
            }
            _currentWaypointIndex = _routeWaypoints.Length > 1 ? 1 : 0;
        }

        _totalRouteDistance = ComputeTotalRouteLength();
        _lastPos = transform.position;
        _moving = true;

        if (_hullDamage != null)
            _hullDamage.Init(_maxHull);

        if (_shield != null)
        {
            _shield.gameObject.SetActive(true);
            _shield.Init(_maxShield);
        }

        SetEngineThrust(0.75f);
    }

    public void HaltEscort()
    {
        _moving = false;
        SetEngineThrust(0f);
    }

    private void Update()
    {
        if (!_moving || IsDestroyed || HasReachedDestination) return;
        if (GameManager.Instance != null && (GameManager.Instance.IsInStartMenu || GameManager.Instance.IsPaused || GameManager.Instance.IsMissionEnded))
            return;
        if (_routeWaypoints == null || _routeWaypoints.Length == 0) return;

        Transform wp = _routeWaypoints[Mathf.Clamp(_currentWaypointIndex, 0, _routeWaypoints.Length - 1)];
        if (wp == null) return;

        Vector3 toWp = wp.position - transform.position;
        float dist = toWp.magnitude;
        if (dist <= _waypointReachRadius)
        {
            _currentWaypointIndex++;
            if (_currentWaypointIndex >= _routeWaypoints.Length)
            {
                HasReachedDestination = true;
                _moving = false;
                SetEngineThrust(0f);
                OnDestinationReached?.Invoke();
                return;
            }
            wp = _routeWaypoints[_currentWaypointIndex];
            if (wp != null) toWp = wp.position - transform.position;
        }

        Vector3 dir = toWp.sqrMagnitude > 0.001f ? toWp.normalized : transform.forward;
        Quaternion targetRot = Quaternion.LookRotation(dir, Vector3.up);
        transform.rotation = Quaternion.RotateTowards(transform.rotation, targetRot, _turnSpeedDeg * Time.deltaTime);

        float speed = HullPercent < 0.35f ? _cruiseSpeed * 0.72f : _cruiseSpeed;
        Vector3 moveDelta = transform.forward * (speed * Time.deltaTime);
        if (_rigidbody != null)
        {
            _rigidbody.MovePosition(_rigidbody.position + moveDelta);
        }
        else
        {
            transform.position += moveDelta;
        }
        _traveledDistance += Vector3.Distance(transform.position, _lastPos);
        _lastPos = transform.position;

        SetEngineThrust(0.75f);
    }

    private void SetEngineThrust(float amount)
    {
        if (_engines == null) return;
        for (int i = 0; i < _engines.Length; i++)
        {
            if (_engines[i] != null)
            {
                _engines[i].SetManualThrust(amount, false);
            }
        }
    }

    private float ComputeTotalRouteLength()
    {
        if (_routeWaypoints == null || _routeWaypoints.Length < 2) return 1f;
        float total = 0f;
        for (int i = 0; i < _routeWaypoints.Length - 1; i++)
        {
            if (_routeWaypoints[i] != null && _routeWaypoints[i + 1] != null)
                total += Vector3.Distance(_routeWaypoints[i].position, _routeWaypoints[i + 1].position);
        }
        return Mathf.Max(1f, total);
    }

    private void HandleHullDestroyed()
    {
        if (IsDestroyed) return;
        IsDestroyed = true;
        _moving = false;
        SetEngineThrust(0f);
        OnEscortDestroyed?.Invoke();
    }
}
