using System;
using UnityEngine;

public class Turret : MonoBehaviour
{
    [SerializeField] private Transform _base, _guns, _target;
    [SerializeField] private float _rotateSpeed = 100f;

    private Vector3 TargetPosition => _target != null ? _target.position : Vector3.zero;
    private Quaternion _baseTargetDirection;
    private Vector3 _gunsTargetElevation;

    private void Update()
    {
        if (_target == null || _base == null || _guns == null) return;
        HorizontalRotation();
        VerticalRotation();
    }

    private void LateUpdate()
    {
        if (_target == null || _base == null || _guns == null) return;
        if (_base.forward.sqrMagnitude > 0.0001f)
        {
            Quaternion from = Quaternion.LookRotation(_base.forward, _base.up);
            _base.rotation = Quaternion.RotateTowards(from, _baseTargetDirection, _rotateSpeed * Time.deltaTime);
        }
        _guns.localEulerAngles = _gunsTargetElevation;
    }

    private void HorizontalRotation()
    {
        Vector3 up = _base.up;
        Vector3 directionToTarget = Vector3.ProjectOnPlane(TargetPosition - _base.position, up);
        if (directionToTarget.sqrMagnitude > 0.0001f)
        {
            _baseTargetDirection = Quaternion.LookRotation(directionToTarget, up);
        }
    }

    private void VerticalRotation()
    {
        Vector3 targetPosition = _guns.InverseTransformDirection(_target.position - _guns.position);
        Vector3 projectedAngle = Vector3.ProjectOnPlane(targetPosition, Vector3.up);
        float elevation = Vector3.Angle(projectedAngle, targetPosition) * Math.Sign(targetPosition.y);
        if (Mathf.Abs(elevation) > Mathf.Epsilon)
        {
            _gunsTargetElevation = Vector3.right * -elevation;
        }
        else
        {
            _gunsTargetElevation = Vector3.zero;
        }
    }
}