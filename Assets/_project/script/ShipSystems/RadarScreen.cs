using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class RadarScreen : MonoBehaviour
{
    [SerializeField] private GameObject _blipPrefab;
    [SerializeField] private LayerMask _layerMask;
    [SerializeField] [Range(100, 5000)] private float _radarRange = 500f;
    [SerializeField] [Range(0, 1000)] private float _lockOnRange = 1000f;
    [SerializeField] [Range(0, 45)] private float _lockOnRadius = 25f;
    [SerializeField] private float _lockOnDuration = 0.8f;
    [SerializeField] private float _lockDecayRate = 2f;
    [SerializeField] private AudioClip _seekerTickSound;
    [SerializeField] private AudioClip _seekerLockedSound;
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
    private Transform _lockCandidate;
    private Transform _previousLockCandidate;
    private float _lockProgress;
    private float _seekerToneTimer;
    private bool _wasLocked;
    private AudioSource _seekerAudio;

    public Transform LockedOnTarget => _lockedOnTarget;
    public Transform LockCandidate => _lockCandidate;
    public float LockProgress => _lockProgress;
    public bool IsLocking => _lockCandidate != null && _lockProgress > 0f && _lockProgress < 1f;
    public bool IsLocked => _lockedOnTarget != null;
    public bool IsConfigured => _layerMask.value != 0;
    public IReadOnlyList<Transform> TargetsInRangeList => _targetsInRange;
    public float RadarRange => _radarRange;
    public float LockOnRadius => _lockOnRadius;
    public Transform PlayerTransform => _player != null ? _player : _transform;
    private int TargetsInRange => _targetsInRange != null ? _targetsInRange.Count : 0;
    private bool InCombat { get; set; }

    private void Awake()
    {
        if (DisableIfUnconfiguredDuplicate()) return;
        InitComponents();
        EnsureSeekerAudio();
        _lockedOnTarget = null;
        _lockCandidate = null;
        _lockProgress = 0f;
    }

    private bool DisableIfUnconfiguredDuplicate()
    {
        if (_layerMask.value != 0) return false;

        RadarScreen[] peers = GetComponents<RadarScreen>();
        for (int i = 0; i < peers.Length; i++)
        {
            if (peers[i] != null && peers[i] != this && peers[i]._layerMask.value != 0)
            {
                enabled = false;
                return true;
            }
        }
        return false;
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
        if (DisableIfUnconfiguredDuplicate()) return;
        InitComponents();
        _lockedOnTarget = null;
        _lockCandidate = null;
        _previousLockCandidate = null;
        _lockProgress = 0f;
        _wasLocked = false;
        StartCoroutine(nameof(RefreshTargetList));
    }

    private void OnDisable()
    {
        StopCoroutine(nameof(RefreshTargetList));
    }

    private void Update()
    {
        if (_layerMask.value == 0 || GameManager.IsGameplayBlocked) return;
        UpdateSeekerLock();
    }

    private void LateUpdate()
    {
        if (_layerMask.value == 0 || GameManager.IsGameplayBlocked) return;
        DrawTargetBlips();
        if (UIManager.Instance != null)
        {
            EntityId lockedId = _lockedOnTarget != null ? _lockedOnTarget.GetEntityId() : EntityId.None;
            EntityId candidateId = _lockCandidate != null ? _lockCandidate.GetEntityId() : EntityId.None;
            UIManager.Instance.UpdateTargetIndicators(_targetsInRange, lockedId, candidateId, _lockProgress);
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
            if (GameManager.IsGameplayBlocked)
            {
                yield return _waitForSeconds;
                continue;
            }
            InitComponents();
            _targetsInRange.Clear();
            float closest = _lockOnRange;
            Transform bestCandidate = null;
            Vector3 myPosition = _transform.position;

            if (_transform != null && _targetColliders != null)
            {
                size = Physics.OverlapSphereNonAlloc(myPosition, _radarRange, _targetColliders, _layerMask);
                for (int i = 0; i < size; ++i)
                {
                    var target = GetRootTransform(i);
                    if (target == null || !target.gameObject.activeSelf) continue;
                    // Exclude self (player ship's own radar shouldn't detect itself)
                    if (target == _transform) continue;

                    closest = TrySelectLockCandidate(target, myPosition, closest, ref bestCandidate);

                    if (!_targetsInRange.Contains(target))
                    {
                        _targetsInRange.Add(target);
                    }
                }
            }

            _lockCandidate = bestCandidate;
            yield return _waitForSeconds;
        }
    }

    private float TrySelectLockCandidate(Transform target, Vector3 myPosition, float closest, ref Transform bestCandidate)
    {
        Vector3 targetPosition = target.position;
        float distance = Vector3.Distance(targetPosition, myPosition);
        Vector3 direction = targetPosition - myPosition;
        float angle = Vector3.Angle(direction, _transform.forward);
        if (distance < closest && angle < _lockOnRadius)
        {
            closest = distance;
            bestCandidate = target;
        }

        return closest;
    }

    private void UpdateSeekerLock()
    {
        if (_transform == null) return;

        // Validate candidate every frame so lock breaks immediately when target leaves the seeker cone.
        if (_lockCandidate != null && !IsValidLockTarget(_lockCandidate))
        {
            _lockCandidate = null;
        }

        if (_lockCandidate == null && _targetsInRange != null && _targetsInRange.Count > 0)
        {
            float closest = _lockOnRange;
            for (int i = 0; i < _targetsInRange.Count; i++)
            {
                Transform candidate = _targetsInRange[i];
                if (candidate == null || !candidate.gameObject.activeInHierarchy) continue;
                closest = TrySelectLockCandidate(candidate, _transform.position, closest, ref _lockCandidate);
            }
        }

        if (_lockCandidate != _previousLockCandidate)
        {
            _lockProgress = 0f;
            _wasLocked = false;
            _previousLockCandidate = _lockCandidate;
        }

        if (_lockCandidate != null)
        {
            float rate = _lockOnDuration > 0.01f ? 1f / _lockOnDuration : 100f;
            _lockProgress = Mathf.Min(1f, _lockProgress + (rate * Time.deltaTime));
        }
        else
        {
            _lockProgress = Mathf.Max(0f, _lockProgress - (_lockDecayRate * Time.deltaTime));
            _wasLocked = false;
        }

        _lockedOnTarget = (_lockCandidate != null && _lockProgress >= 1f) ? _lockCandidate : null;

        UpdateSeekerAudio();
    }

    private bool IsValidLockTarget(Transform target)
    {
        if (target == null || !target.gameObject.activeInHierarchy) return false;
        Vector3 direction = target.position - _transform.position;
        float distance = direction.magnitude;
        if (distance > _lockOnRange) return false;
        return Vector3.Angle(direction, _transform.forward) < _lockOnRadius;
    }

    private void EnsureSeekerAudio()
    {
        if (_seekerAudio != null) return;
        _seekerAudio = gameObject.AddComponent<AudioSource>();
        _seekerAudio.playOnAwake = false;
        _seekerAudio.spatialBlend = 0f;

        if (_seekerTickSound == null) _seekerTickSound = CreateSeekerClip("SeekerSeek", 660f, 0.055f);
        if (_seekerLockedSound == null) _seekerLockedSound = CreateSeekerClip("SeekerLocked", 1180f, 0.18f);
    }

    private void UpdateSeekerAudio()
    {
        if (_seekerAudio == null) return;

        if (_lockedOnTarget != null)
        {
            if (!_wasLocked)
            {
                _wasLocked = true;
                if (_seekerLockedSound != null) _seekerAudio.PlayOneShot(_seekerLockedSound, 0.35f);
            }
            return;
        }

        _wasLocked = false;
        if (IsLocking && _seekerTickSound != null)
        {
            _seekerToneTimer -= Time.deltaTime;
            if (_seekerToneTimer <= 0f)
            {
                _seekerAudio.pitch = Mathf.Lerp(0.9f, 1.25f, _lockProgress);
                _seekerAudio.PlayOneShot(_seekerTickSound, 0.22f);
                _seekerToneTimer = Mathf.Lerp(0.24f, 0.1f, _lockProgress);
            }
        }
        else
        {
            _seekerToneTimer = 0f;
        }
    }

    private static AudioClip CreateSeekerClip(string clipName, float frequency, float duration)
    {
        const int sampleRate = 22050;
        int samplesLen = Mathf.Max(1, Mathf.RoundToInt(sampleRate * duration));
        float[] samples = new float[samplesLen];
        for (int i = 0; i < samplesLen; i++)
        {
            float t = i / (float)samplesLen;
            float env = Mathf.Sin(t * Mathf.PI);
            samples[i] = Mathf.Sin(2f * Mathf.PI * frequency * (i / (float)sampleRate)) * env * 0.4f;
        }
        AudioClip clip = AudioClip.Create(clipName, samplesLen, 1, sampleRate, false);
        clip.SetData(samples, 0);
        return clip;
    }

    private readonly Queue<GameObject> _blipPool = new Queue<GameObject>();
    private readonly List<GameObject> _activeBlips = new List<GameObject>();

    private void DrawTargetBlips()
    {
        // Return all active blips to pool
        foreach (var blip in _activeBlips)
        {
            if (blip != null)
            {
                blip.SetActive(false);
                _blipPool.Enqueue(blip);
            }
        }
        _activeBlips.Clear();

        if (_blipPrefab == null || _radarTransform == null || _player == null) return;

        foreach (var target in _targetsInRange)
        {
            if (target == null) continue;
            _targetPosition = (target.position - _player.position) / _radarRange;
            CalculateBlipPosition();

            GameObject blip;
            if (_blipPool.Count > 0)
            {
                blip = _blipPool.Dequeue();
                blip.transform.SetParent(_radarTransform, false);
                blip.SetActive(true);
            }
            else
            {
                blip = Instantiate(_blipPrefab, _radarTransform);
            }

            blip.transform.localScale = _blipPrefab.transform.localScale;
            blip.transform.localPosition = _blipPosition;
            _activeBlips.Add(blip);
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

    private void ClearDisplay()
    {
        if (_radarTransform == null) return;
        // Return to pool instead of destroying
        foreach (var blip in _activeBlips)
        {
            if (blip != null)
            {
                blip.SetActive(false);
                _blipPool.Enqueue(blip);
            }
        }
        _activeBlips.Clear();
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
