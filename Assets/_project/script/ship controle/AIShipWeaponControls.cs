using UnityEngine;

public class AIShipWeaponControls : WeaponControlsBase
{
    public override bool PrimaryFired => _firePrimary;
    public override bool SecondaryFired => _fireSecondary;

    private bool _firePrimary, _fireSecondary;
    private Transform _transform, _target;
    private float _attackRange;
    private int _layerMask;

    private void Awake()
    {
        _transform = transform;
    }

    private void Update()
    {
        _firePrimary = CanFirePrimary();
        _fireSecondary = CanFireSecondary();
    }

    private bool CanFirePrimary()
    {
        if (_target == null) return false;
        Vector3 toTarget = _target.position - _transform.position;
        float maxGunRange = Mathf.Max(300f, _attackRange * 0.65f);
        if (toTarget.sqrMagnitude > maxGunRange * maxGunRange) return false;

        float angle = Vector3.Angle(_transform.forward, toTarget);
        if (angle <= 7f) return true;
        return Physics.Raycast(_transform.position, _transform.forward, out _, maxGunRange, _layerMask);
    }

    private bool CanFireSecondary()
    {
        if (_target == null) return false;
        if (!Physics.SphereCast(_transform.position, 3f, _transform.forward, out _, _attackRange, _layerMask))
        {
            return false;
        }
        return (_target.forward - _transform.forward).magnitude < 0.5f;
    }

    public void SetTarget(Transform target, float attackRange, int targetMask)
    {
        _target = target;
        _attackRange = attackRange;
        _layerMask = targetMask;
    }
}