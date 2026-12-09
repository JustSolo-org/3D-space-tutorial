using UnityEngine;

public class CollisionAvoidance : MonoBehaviour
{
    [SerializeField] private LayerMask _layerMask = (1 << 6) | (1 << 9) | (1 << 12);
    [SerializeField] private Transform _topProbe, _bottomProbe;
    [SerializeField] private Transform[] _leftProbes, _rightProbes;
    [SerializeField] private float _detectionRange = 100f;
    [SerializeField] private bool _displayRays = true;
    [SerializeField] private float _probeRadius = 2f;

    private const int AvoidLeft = -1, AvoidRight = 1, AvoidUp = -1, AvoidDown = 1, NoAvoidance = 0;
    private const float TargetGraceDistance = 35f;
    private const float ShipAvoidRange = 45f;
    private const float EmergencyRange = 38f;

    public bool OnCollisionCourse => VerticalAvoidance != NoAvoidance || HorizontalAvoidance != NoAvoidance;
    public bool IsEmergencyAvoidance { get; private set; }

    public int VerticalAvoidance { get; private set; }
    public int HorizontalAvoidance { get; private set; }
    public float VerticalAvoidanceStrength { get; private set; }
    public float HorizontalAvoidanceStrength { get; private set; }

    private Transform _rootTransform;
    private Transform _ignoredTargetRoot;
    private int _enemyLayer = -1;
    private int _playerLayer = -1;
    private readonly RaycastHit[] _hitBuffer = new RaycastHit[16];

    public string _verticalCollision, _horizontalCollision;

    public void SetIgnoredTarget(Transform target)
    {
        if (target == null)
        {
            _ignoredTargetRoot = null;
            return;
        }
        var ship = target.GetComponentInParent<ShipControl>();
        _ignoredTargetRoot = ship != null ? ship.transform : target;
    }

    private void Awake()
    {
        var ship = GetComponentInParent<ShipControl>();
        var rb = GetComponentInParent<Rigidbody>();
        _rootTransform = ship != null ? ship.transform : (rb != null ? rb.transform : transform);
        _enemyLayer = LayerMask.NameToLayer("Enemy");
        _playerLayer = LayerMask.NameToLayer("Player");
        AutoFindProbes();
        // Scale probe radius to ship size
        var rig = GetComponentInParent<ShipMountRig>();
        if (rig != null) _probeRadius = Mathf.Max(2f, rig.ShipRadius * 0.15f);
    }

    private void OnEnable()
    {
        VerticalAvoidance = HorizontalAvoidance = NoAvoidance;
        VerticalAvoidanceStrength = HorizontalAvoidanceStrength = 0f;
        IsEmergencyAvoidance = false;
    }

    private void AutoFindProbes()
    {
        if (_topProbe == null) _topProbe = transform.Find("ProbeTop");
        if (_bottomProbe == null) _bottomProbe = transform.Find("ProbeBottom");
        if (_leftProbes == null || _leftProbes.Length == 0)
        {
            var l1 = transform.Find("ProbeLeft");
            var l2 = transform.Find("ProbeLeftInner");
            if (l1 != null && l2 != null) _leftProbes = new[] { l1, l2 };
            else if (l1 != null) _leftProbes = new[] { l1 };
        }
        if (_rightProbes == null || _rightProbes.Length == 0)
        {
            var r1 = transform.Find("ProbeRight");
            var r2 = transform.Find("ProbeRightInner");
            if (r1 != null && r2 != null) _rightProbes = new[] { r1, r2 };
            else if (r1 != null) _rightProbes = new[] { r1 };
        }
    }

    private void Update()
    {
        bool emergency = false;
        VerticalAvoidanceStrength = ComputeVerticalAvoidance(ref emergency);
        HorizontalAvoidanceStrength = ComputeHorizontalAvoidance(ref emergency);
        IsEmergencyAvoidance = emergency;

        VerticalAvoidance = Mathf.Abs(VerticalAvoidanceStrength) > 0.01f
            ? (VerticalAvoidanceStrength > 0f ? AvoidDown : AvoidUp)
            : NoAvoidance;
        HorizontalAvoidance = Mathf.Abs(HorizontalAvoidanceStrength) > 0.01f
            ? (HorizontalAvoidanceStrength > 0f ? AvoidRight : AvoidLeft)
            : NoAvoidance;
    }

    private void LateUpdate()
    {
        if (!_displayRays) return;
        if (_topProbe != null) Debug.DrawRay(_topProbe.position, _topProbe.forward * _detectionRange, Color.cyan);
        if (_bottomProbe != null) Debug.DrawRay(_bottomProbe.position, _bottomProbe.forward * _detectionRange, Color.yellow);
        if (_leftProbes != null)
        {
            foreach (var leftProbe in _leftProbes)
            {
                if (leftProbe != null) Debug.DrawRay(leftProbe.position, leftProbe.forward * _detectionRange, Color.red);
            }
        }

        if (_rightProbes != null)
        {
            foreach (var rightProbe in _rightProbes)
            {
                if (rightProbe != null) Debug.DrawRay(rightProbe.position, rightProbe.forward * _detectionRange, Color.green);
            }
        }
    }

    private bool TryGetClosestRelevantHit(Transform probe, bool sphereCast, out RaycastHit closestHit)
    {
        closestHit = default;
        if (probe == null) return false;

        int count = sphereCast
            ? Physics.SphereCastNonAlloc(probe.position, _probeRadius, probe.forward, _hitBuffer, _detectionRange, _layerMask, QueryTriggerInteraction.Ignore)
            : Physics.RaycastNonAlloc(probe.position, probe.forward, _hitBuffer, _detectionRange, _layerMask, QueryTriggerInteraction.Ignore);

        float bestDist = float.MaxValue;
        bool found = false;
        for (int i = 0; i < count; i++)
        {
            RaycastHit hit = _hitBuffer[i];
            if (hit.collider == null) continue;
            if (hit.collider.transform.IsChildOf(_rootTransform)) continue;

            // Don't swerve away from the active combat target until close collision-safety distance
            if (_ignoredTargetRoot != null && hit.collider.transform.IsChildOf(_ignoredTargetRoot) && hit.distance > TargetGraceDistance)
                continue;

            int hitLayer = hit.collider.gameObject.layer;
            bool isShip = hitLayer == _enemyLayer || hitLayer == _playerLayer;
            if (isShip && hit.distance > ShipAvoidRange) continue;

            if (hit.distance < bestDist)
            {
                bestDist = hit.distance;
                closestHit = hit;
                found = true;
            }
        }
        return found;
    }

    private float ComputeVerticalAvoidance(ref bool emergency)
    {
        float bestDownWeight = 0f;
        float bestUpWeight = 0f;
        string collisionDesc = string.Empty;

        if (TryGetClosestRelevantHit(_topProbe, true, out RaycastHit topHit))
        {
            bestDownWeight = Mathf.Clamp01(1f - (topHit.distance / Mathf.Max(1f, _detectionRange)));
            if (topHit.distance < EmergencyRange) emergency = true;
            collisionDesc = $"{_topProbe.name} detected {topHit.collider.name} ({topHit.distance:0}m)";
        }

        if (TryGetClosestRelevantHit(_bottomProbe, true, out RaycastHit bottomHit))
        {
            bestUpWeight = Mathf.Clamp01(1f - (bottomHit.distance / Mathf.Max(1f, _detectionRange)));
            if (bottomHit.distance < EmergencyRange) emergency = true;
            if (bestUpWeight > bestDownWeight)
                collisionDesc = $"{_bottomProbe.name} detected {bottomHit.collider.name} ({bottomHit.distance:0}m)";
        }

        _verticalCollision = collisionDesc;
        // Net sign: +AvoidDown, -AvoidUp (cancels out cleanly instead of oscillating if bracketed)
        if (bestDownWeight <= 0f && bestUpWeight <= 0f) return 0f;
        return bestDownWeight >= bestUpWeight ? bestDownWeight : -bestUpWeight;
    }

    private float ComputeHorizontalAvoidance(ref bool emergency)
    {
        float bestRightWeight = 0f;
        float bestLeftWeight = 0f;
        string collisionDesc = string.Empty;

        if (_leftProbes != null)
        {
            foreach (var leftProbe in _leftProbes)
            {
                if (TryGetClosestRelevantHit(leftProbe, false, out RaycastHit hit))
                {
                    float w = Mathf.Clamp01(1f - (hit.distance / Mathf.Max(1f, _detectionRange)));
                    if (hit.distance < EmergencyRange) emergency = true;
                    if (w > bestRightWeight)
                    {
                        bestRightWeight = w;
                        collisionDesc = $"{leftProbe.name} detected {hit.collider.name} ({hit.distance:0}m)";
                    }
                }
            }
        }

        if (_rightProbes != null)
        {
            foreach (var rightProbe in _rightProbes)
            {
                if (TryGetClosestRelevantHit(rightProbe, false, out RaycastHit hit))
                {
                    float w = Mathf.Clamp01(1f - (hit.distance / Mathf.Max(1f, _detectionRange)));
                    if (hit.distance < EmergencyRange) emergency = true;
                    if (w > bestLeftWeight)
                    {
                        bestLeftWeight = w;
                        if (w >= bestRightWeight)
                            collisionDesc = $"{rightProbe.name} detected {hit.collider.name} ({hit.distance:0}m)";
                    }
                }
            }
        }

        _horizontalCollision = collisionDesc;
        if (bestRightWeight <= 0f && bestLeftWeight <= 0f) return 0f;
        return bestRightWeight >= bestLeftWeight ? bestRightWeight : -bestLeftWeight;
    }
}
