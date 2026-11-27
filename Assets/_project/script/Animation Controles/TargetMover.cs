using UnityEngine;

public class TargetMover : MonoBehaviour
{
    [SerializeField] private float _horizontalRange = 20f, _verticalRange = 10f, _frequency = 0.5f;

    Transform _transform;
    Vector3 _movement;
    Vector3 _startPosition;
    
    void Start()
    {
        _transform = transform;
        _movement = Vector3.zero;
        _startPosition = _transform.position;
    }

    void Update()
    {
        var sin = Mathf.Sin(Time.time * _frequency);
        _movement.x = sin * _horizontalRange;
        _movement.y = sin * _verticalRange;
        _transform.position = _startPosition + _movement;
    }
}
