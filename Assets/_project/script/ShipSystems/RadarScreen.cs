using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class RadarScreen : MonoBehaviour
{
    [SerializeField] private GameObject _blipPrefab;
    [SerializeField] private LayerMask _layerMask;
    [SerializeField] [Range(100, 5000)] private float _radarRange = 500f;
    [SerializeField] [Range(0, 1000)] private float _lockOnRange = 1000f;
    [SerializeField] [Range(0, 45)] private float _lockOnRadius = 15f;
    [SerializeField] private int _maxTargets = 200;
    [SerializeField] private float _refreshDelay = 0.25f;
    [SerializeField] private GameObject _radarScreen;
    [SerializeField] private Transform _player;

    private Transform _transform;
    private WaitForSeconds _waitForSeconds;
    private List<Transform> _targetsInRange = new List<Transform>();
    private float _radarWidth, _radarHeight;
    private Transform _radarTransform;
    private Renderer _radarRenderer;
    private Vector3 _targetPosition = Vector3.zero;
    private Vector3 _blipPosition = Vector3.zero;
    private Vector3 _localDirection;
    private float _angleToTarget;
    private float _playerAngle;
    private float _radarAngle;
    private float _normalizedDistance;
    private float _angleRadians;
    private float _blipX, _blipY;
    private float _pitch;
    private Collider[] _targetColliders;
    private Transform _lockedOnTarget;

    public Transform LockedOnTarget => _lockedOnTarget;
    private int TargetsInRange => _targetsInRange != null ? _targetsInRange.Count : 0;
    private bool InCombat { get; set; }

    private void Awake()
    {
        InitComponents();
        _lockedOnTarget = null;
    }

    private void Start()
    {
        InitComponents();
        if (_targetColliders == null || _targetColliders.Length != _maxTargets)
        {
            _targetColliders = new Collider[_maxTargets];
        }
        _waitForSeconds = new WaitForSeconds(_refreshDelay);
        if (_radarRenderer != null)
        {
            var bounds = _radarRenderer.bounds;
            _radarWidth = bounds.size.x;
            _radarHeight = bounds.size.y;
        }
    }

    private void InitComponents()
    {
        if (_transform == null) _transform = transform;
        if (_player == null) _player = transform;
        if (_targetsInRange == null) _targetsInRange = new List<Transform>();
        if (_targetColliders == null) _targetColliders = new Collider[_maxTargets];
        if (_radarScreen != null)
        {
            if (_radarTransform == null) _radarTransform = _radarScreen.transform;
            if (_radarRenderer == null) _radarRenderer = _radarScreen.GetComponent<Renderer>();
        }
    }

    private void OnEnable()
    {
        InitComponents();
        _lockedOnTarget = null;
        StartCoroutine(nameof(RefreshTargetList));
    }

    private void OnDisable()
    {
        StopCoroutine(nameof(RefreshTargetList));
    }

    private void LateUpdate()
    {
        DrawTargetBlips();
        if (UIManager.Instance != null)
        {
            UIManager.Instance.UpdateTargetIndicators(_targetsInRange, _lockedOnTarget ? _lockedOnTarget.GetEntityId() : EntityId.None);
        }

        if (GameManager.Instance == null) return;
        if (TargetsInRange > 0)
        {
            if (InCombat) return;
            InCombat = true;
            GameManager.Instance.InCombat(true);
            return;
        }

        if (!InCombat) return;
        InCombat = false;
        GameManager.Instance.InCombat(false);
    }

    private IEnumerator RefreshTargetList()
    {
        int size = 0;
        while (true)
        {
            InitComponents();
            _targetsInRange.Clear();
            _lockedOnTarget = null;
            float closest = _lockOnRange;
            Vector3 myPosition = _transform.position;

            if (_transform != null && _targetColliders != null)
            {
                size = Physics.OverlapSphereNonAlloc(myPosition, _radarRange, _targetColliders, _layerMask);
                for (int i = 0; i < size; ++i)
                {
                    var target = GetRootTransform(i);
                    if (target == null || !target.gameObject.activeSelf) continue;

                    closest = TryLockOnTarget(target, myPosition, closest);

                    if (!_targetsInRange.Contains(target))
                    {
                        _targetsInRange.Add(target);
                    }
                }
            }
            yield return _waitForSeconds;
        }
    }

    private float TryLockOnTarget(Transform target, Vector3 myPosition, float closest)
    {
        Vector3 targetPosition = target.position;
        float distance = Vector3.Distance(targetPosition, myPosition);
        Vector3 direction = targetPosition - myPosition;
        float angle = Vector3.Angle(direction, _transform.forward);
        if (distance < closest && angle < _lockOnRadius)
        {
            closest = distance;
            _lockedOnTarget = target;
        }

        return closest;
    }

    private void DrawTargetBlips()
    {
        ClearDisplay();

        if (_blipPrefab == null || _radarTransform == null || _player == null) return;

        foreach (var target in _targetsInRange)
        {
            if (target == null) continue;
            _targetPosition = (target.position - _player.position) / _radarRange;
            CalculateBlipPosition();
            var blip = Instantiate(_blipPrefab, _radarTransform);
            blip.transform.localScale = _blipPrefab.transform.localScale;
            blip.transform.localPosition = _blipPosition;
            DrawHeightLines(blip);
        }

        void DrawHeightLines(GameObject blip)
        {
            if (Mathf.Approximately(0f, _pitch)) return;
            RadarBlip radarBlip = blip.GetComponent<RadarBlip>();
            if (radarBlip == null) return;
            radarBlip.LineAbove.SetActive(_pitch < 0f);
            radarBlip.LineBelow.SetActive(_pitch > 0f);
            Vector3 scale;
            if (_pitch < 0f)
            {
                scale = radarBlip.LineAbove.transform.localScale;
                scale.y = Mathf.Clamp(Mathf.Abs(_pitch) / 90f, 0f, 1f);
                radarBlip.LineAbove.transform.localScale = scale;
            }
            else if (_pitch > 0f)
            {
                scale = radarBlip.LineBelow.transform.localScale;
                scale.y = Mathf.Clamp(Mathf.Abs(_pitch) / 90f, 0f, 1f);
                radarBlip.LineBelow.transform.localScale = scale;
            }
        }
    }

    private void CalculateBlipPosition()
    {
        _angleToTarget = Mathf.Atan2(_targetPosition.x, _targetPosition.z) * Mathf.Rad2Deg;
        _localDirection = Quaternion.Inverse(_player.rotation) * _targetPosition;
        _pitch = Vector3.Angle(Vector3.down, _localDirection) - 90f;
        _playerAngle = _player.eulerAngles.y;
        _radarAngle = _angleToTarget - _playerAngle - 90f;
        _normalizedDistance = _targetPosition.magnitude;
        _angleRadians = _radarAngle * Mathf.Deg2Rad;
        _blipX = _normalizedDistance * Mathf.Cos(_angleRadians);
        _blipY = _normalizedDistance * Mathf.Sin(_angleRadians);
        _blipPosition.x = _blipX * (_radarWidth * 0.25f);
        _blipPosition.y = _blipY * (_radarHeight * 0.25f) * -1f;
        if (_player.localEulerAngles.z is < 270f and > 90f)
        {
            _blipPosition.x *= -1f;
        }

        _blipPosition.z = -0.01f;
    }

    private void ClearDisplay()
    {
        if (_radarTransform == null) return;
        while (_radarTransform.childCount > 0)
        {
            var child = _radarTransform.GetChild(0);
            child.SetParent(null);
            DestroyImmediate(child.gameObject);
        }
    }

    private Transform GetRootTransform(int i)
    {
        if (_targetColliders[i] == null) return null;
        Transform colTransform = _targetColliders[i].transform;
        var ship = colTransform.GetComponentInParent<ShipControl>();
        if (ship != null) return ship.transform;

        Transform root = colTransform;
        int layer = root.gameObject.layer;
        while (root.parent && layer == root.parent.gameObject.layer)
        {
            root = root.parent;
        }

        return root;
    }
}
