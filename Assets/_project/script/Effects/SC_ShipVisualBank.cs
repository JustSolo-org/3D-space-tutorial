using UnityEngine;

/// <summary>
/// Adds subtle visual banking, pitch response, and boost nose-lift on the hull mesh
/// in third-person view without altering Rigidbody physics or weapon bore alignment.
/// </summary>
public class SC_ShipVisualBank : MonoBehaviour
{
    [SerializeField] private float _maxYawBankDeg = 16f;
    [SerializeField] private float _maxPitchTiltDeg = 6f;
    [SerializeField] private float _bankSpeed = 6.5f;

    private Rigidbody _rb;
    private Transform _shipRoot;
    private Vector3 _baseLocalPos;
    private Quaternion _baseLocalRot;
    private float _currentBank;
    private float _currentPitch;

    private void Awake()
    {
        _shipRoot = transform.parent;
        _rb = GetComponentInParent<Rigidbody>();
        _baseLocalPos = transform.localPosition;
        _baseLocalRot = transform.localRotation;
    }

    private void LateUpdate()
    {
        if (_shipRoot == null || _rb == null) return;

        bool isCockpit = CameraManager.Instance != null && CameraManager.Instance.IsCockpitCameraActive;
        if (isCockpit)
        {
            transform.localRotation = Quaternion.Slerp(transform.localRotation, _baseLocalRot, Time.deltaTime * _bankSpeed);
            transform.localPosition = Vector3.Lerp(transform.localPosition, _baseLocalPos, Time.deltaTime * _bankSpeed);
            return;
        }

        Vector3 localAngVel = _shipRoot.InverseTransformDirection(_rb.angularVelocity);
        float targetBank = Mathf.Clamp(-localAngVel.y * 14f, -_maxYawBankDeg, _maxYawBankDeg);
        float targetPitch = Mathf.Clamp(localAngVel.x * 5f, -_maxPitchTiltDeg, _maxPitchTiltDeg);

        float dt = Mathf.Max(Time.deltaTime, 0.0001f);
        _currentBank = Mathf.Lerp(_currentBank, targetBank, dt * _bankSpeed);
        _currentPitch = Mathf.Lerp(_currentPitch, targetPitch, dt * _bankSpeed);

        transform.localRotation = _baseLocalRot * Quaternion.Euler(_currentPitch, 0f, _currentBank);
    }
}
