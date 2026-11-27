using UnityEngine;
using UnityEngine.UI;

public class HealthBar : MonoBehaviour
{
    [SerializeField] private Image _healthBarImage;
    [SerializeField] private float _updateRate = 1f;
    [SerializeField] private DamageHandler _damageHandler;

    private CameraManager _cameraManager;
    private Transform _transform;
    private Transform _activeCamera;
    private float _targetFillAmount = 1f;

    private void Awake()
    {
        _transform = transform;
        _cameraManager = FindAnyObjectByType<CameraManager>();
        if (_damageHandler == null)
        {
            _damageHandler = GetComponentInParent<DamageHandler>();
        }
        if (_healthBarImage == null)
        {
            var fg = transform.Find("Foreground");
            if (fg != null) _healthBarImage = fg.GetComponent<Image>();
        }
    }

    private void OnEnable()
    {
        if (_damageHandler == null)
        {
            _damageHandler = GetComponentInParent<DamageHandler>();
        }

        if (_damageHandler != null)
        {
            _damageHandler.HealthChanged.AddListener(UpdateHealthBar);
            _damageHandler.ObjectDestroyed.AddListener(DisableHealthBar);
            _targetFillAmount = 1f;
        }

        if (_cameraManager == null)
        {
            _cameraManager = FindAnyObjectByType<CameraManager>();
        }

        if (_cameraManager != null)
        {
            _activeCamera = _cameraManager.ActiveCamera;
            _cameraManager.ActiveCameraChanged.AddListener(OnCameraChanged);
        }
    }

    private void OnDisable()
    {
        if (_damageHandler != null)
        {
            _damageHandler.HealthChanged.RemoveListener(UpdateHealthBar);
            _damageHandler.ObjectDestroyed.RemoveListener(DisableHealthBar);
        }

        if (_cameraManager != null)
        {
            _cameraManager.ActiveCameraChanged.RemoveListener(OnCameraChanged);
        }
    }

    private void LateUpdate()
    {
        Transform lookTarget = _activeCamera != null ? _activeCamera : (Camera.main != null ? Camera.main.transform : null);
        if (lookTarget != null)
        {
            _transform.LookAt(lookTarget);
        }

        if (_damageHandler == null || _healthBarImage == null) return;
        if (Mathf.Approximately(_healthBarImage.fillAmount, _targetFillAmount)) return;
        _healthBarImage.fillAmount =
            Mathf.MoveTowards(_healthBarImage.fillAmount, _targetFillAmount, _updateRate * Time.deltaTime);
    }

    private void UpdateHealthBar()
    {
        if (_damageHandler == null) return;
        if (_damageHandler.Health == 0)
        {
            _targetFillAmount = 0f;
            return;
        }

        _targetFillAmount = (float)_damageHandler.Health / _damageHandler.MaxHealth;
    }

    private void DisableHealthBar()
    {
        gameObject.SetActive(false);
    }

    private void OnCameraChanged()
    {
        if (_cameraManager != null)
        {
            _activeCamera = _cameraManager.ActiveCamera;
        }
    }
}
