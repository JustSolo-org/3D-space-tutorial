using UnityEngine;

public class CollisionAvoidance : MonoBehaviour
{
    [SerializeField] private LayerMask _layerMask = (1 << 6) | (1 << 9) | (1 << 12);
    [SerializeField] private Transform _topProbe, _bottomProbe;
    [SerializeField] private Transform[] _leftProbes, _rightProbes;
    [SerializeField] private float _detectionRange = 100f;
    [SerializeField] private bool _displayRays = true;

    private const int AvoidLeft = 1, AvoidUp = -1, AvoidRight = -1, AvoidDown = 1, NoAvoidance = 0;

    public bool OnCollisionCourse => VerticalAvoidance != NoAvoidance || HorizontalAvoidance != NoAvoidance;

    public int VerticalAvoidance { get; private set; }
    public int HorizontalAvoidance { get; private set; }

    private Transform _transform;

    public string _verticalCollision, _horizontalCollision;

    private void Awake()
    {
        _transform = transform;
        AutoFindProbes();
    }

    private void OnEnable()
    {
        VerticalAvoidance = HorizontalAvoidance = NoAvoidance;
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
        VerticalAvoidance = GetVerticalAvoidance();
        HorizontalAvoidance = GetHorizontalAvoidance();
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

    private int GetVerticalAvoidance()
    {
        if (_topProbe != null)
        {
            var hits = Physics.SphereCastAll(_topProbe.position, 2f, _topProbe.forward, _detectionRange, _layerMask);
            System.Array.Sort(hits, (x, y) => x.distance.CompareTo(y.distance));
            foreach (var hit in hits)
            {
                if (hit.collider != null && hit.collider.transform.root != transform.root)
                {
                    _verticalCollision = $"{_topProbe.name} detected {hit.collider.name}";
                    return AvoidDown;
                }
            }
        }

        if (_bottomProbe != null)
        {
            var hits = Physics.SphereCastAll(_bottomProbe.position, 2f, _bottomProbe.forward, _detectionRange, _layerMask);
            System.Array.Sort(hits, (x, y) => x.distance.CompareTo(y.distance));
            foreach (var hit in hits)
            {
                if (hit.collider != null && hit.collider.transform.root != transform.root)
                {
                    _verticalCollision = $"{_bottomProbe.name} detected {hit.collider.name}";
                    return AvoidUp;
                }
            }
        }
        _verticalCollision = string.Empty;
        return NoAvoidance;
    }

    private int GetHorizontalAvoidance()
    {
        if (_leftProbes != null)
        {
            foreach (var leftProbe in _leftProbes)
            {
                if (leftProbe != null)
                {
                    var hits = Physics.RaycastAll(leftProbe.position, leftProbe.forward, _detectionRange, _layerMask);
                    System.Array.Sort(hits, (x, y) => x.distance.CompareTo(y.distance));
                    foreach (var hit in hits)
                    {
                        if (hit.collider != null && hit.collider.transform.root != transform.root)
                        {
                            _horizontalCollision = $"{leftProbe.name} detected {hit.collider.name}";
                            return AvoidRight;
                        }
                    }
                }
            }
        }
        if (_rightProbes != null)
        {
            foreach (var rightProbe in _rightProbes)
            {
                if (rightProbe != null)
                {
                    var hits = Physics.RaycastAll(rightProbe.position, rightProbe.forward, _detectionRange, _layerMask);
                    System.Array.Sort(hits, (x, y) => x.distance.CompareTo(y.distance));
                    foreach (var hit in hits)
                    {
                        if (hit.collider != null && hit.collider.transform.root != transform.root)
                        {
                            _horizontalCollision = $"{rightProbe.name} detected {hit.collider.name}";
                            return AvoidLeft;
                        }
                    }
                }
            }
        }
        _horizontalCollision = string.Empty;
        return NoAvoidance;
    }
}
