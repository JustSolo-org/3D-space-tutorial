
using System.Collections.Generic;
using UnityEngine;

public class AnimateCocpitcontroles : MonoBehaviour
{
    [SerializeField] Transform _joystick;

    [SerializeField] Vector3 _joysticRange = Vector3.zero;

    [SerializeField] List<Transform> _throttles;

    [SerializeField] float _throttleRange = 35f;

    IMovementControls _movementControls;
    // Update is called once per frame
    void Update()
    {
        if (_movementControls == null) return;
        if (_joystick != null)
        {
            _joystick.localRotation = Quaternion.Euler(
                _movementControls.PitchAmount * _joysticRange.x,
                _movementControls.YawAmount * _joysticRange.y,
                _movementControls.RollAmount * _joysticRange.z
            );
        }
        if (_throttles == null || _throttles.Count == 0 || _throttles[0] == null) return;
        Vector3 throttleRotation = _throttles[0].localRotation.eulerAngles;
        throttleRotation.x = _movementControls.ThrustAmount * _throttleRange;
        foreach (Transform throttle in _throttles)
        {
            if (throttle != null) throttle.localRotation = Quaternion.Euler(throttleRotation);
        }
    }

    public void Init (IMovementControls movementControls)
    {
        _movementControls = movementControls;
    }
}
