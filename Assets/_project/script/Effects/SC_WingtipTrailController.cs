using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Emits high-G condensation / ion wingtip ribbons during aggressive turns or boost.
/// Automatically attaches to ShipMountRig.WingtipTrails on any ship model.
/// </summary>
public class SC_WingtipTrailController : MonoBehaviour
{
    [SerializeField] private GameObject _wingtipTrailPrefab;
    [SerializeField] private float _minSpeed = 35f;
    [SerializeField] private float _minTurnRateDegPerSec = 22f;
    [SerializeField] private Color _trailColor = new Color(0.55f, 0.88f, 1f, 0.55f);

    private ShipMountRig _rig;
    private Rigidbody _rb;
    private readonly List<TrailRenderer> _trails = new List<TrailRenderer>();
    private bool _initialized;

    public void Initialize(ShipMountRig rig, Rigidbody rb, GameObject prefabOverride = null, Color? colorOverride = null)
    {
        _rig = rig != null ? rig : GetComponent<ShipMountRig>();
        _rb = rb != null ? rb : GetComponent<Rigidbody>();
        if (prefabOverride != null) _wingtipTrailPrefab = prefabOverride;
        if (colorOverride.HasValue) _trailColor = new Color(colorOverride.Value.r, colorOverride.Value.g, colorOverride.Value.b, 0.55f);

        RebuildTrails();
    }

    private void Start()
    {
        if (!_initialized)
        {
            Initialize(_rig, _rb);
        }
    }

    private void RebuildTrails()
    {
        _trails.Clear();
        _initialized = true;
        if (_rig == null || _rig.WingtipTrails == null || _rig.WingtipTrails.Count == 0) return;

        for (int i = 0; i < _rig.WingtipTrails.Count; i++)
        {
            Transform socket = _rig.WingtipTrails[i];
            if (socket == null) continue;

            TrailRenderer existing = socket.GetComponentInChildren<TrailRenderer>(true);
            if (existing == null && _wingtipTrailPrefab != null)
            {
                GameObject instance = Instantiate(_wingtipTrailPrefab, socket);
                instance.transform.localPosition = Vector3.zero;
                instance.transform.localRotation = Quaternion.identity;
                existing = instance.GetComponentInChildren<TrailRenderer>(true);
            }

            if (existing != null)
            {
                existing.emitting = false;
                existing.Clear();
                _trails.Add(existing);
            }
        }
    }

    private void OnEnable()
    {
        for (int i = 0; i < _trails.Count; i++)
        {
            if (_trails[i] != null) _trails[i].Clear();
        }
    }

    private void LateUpdate()
    {
        if (_trails.Count == 0 || _rb == null) return;

        float speed = _rb.linearVelocity.magnitude;
        float turnRate = _rb.angularVelocity.magnitude * Mathf.Rad2Deg;
        bool shouldEmit = speed >= _minSpeed && turnRate >= _minTurnRateDegPerSec;
        float intensity = Mathf.Clamp01((turnRate - _minTurnRateDegPerSec) / 60f) * Mathf.Clamp01(speed / 120f);

        for (int i = 0; i < _trails.Count; i++)
        {
            TrailRenderer tr = _trails[i];
            if (tr == null) continue;
            tr.emitting = shouldEmit;
            if (shouldEmit)
            {
                Color c = _trailColor;
                c.a = Mathf.Lerp(0.15f, 0.65f, intensity);
                tr.startColor = c;
            }
        }
    }
}
