using UnityEngine;
using UnityEngine.UI;

public class TargetIndicator : MonoBehaviour
{
    [SerializeField] private Image _targetBox, _lockOnImage, _offScreenImage, _leadIndicator;
    [SerializeField] private float _offScreenMargin = 45f;
    [SerializeField] private float _defaultProjectileSpeed = 200f;
    [SerializeField] private float _minLeadRelativeSpeed = 0.5f;

    private Transform _target;
    private Rigidbody _targetRigidbody;
    private Transform _player;
    private Rigidbody _playerRigidbody;
    private ShipControl _playerShipControl;
    private Canvas _mainCanvas;
    private Camera _mainCamera;
    private RectTransform _rectTransform, _canvasRect, _leadRectTransform;
    private Vector3 _screenCenter = Vector3.zero;
    private float _projectileSpeed;
    private float _lockProgress;
    private Vector3 _baseLockOnScale = Vector3.one;
    private Color _baseLockOnColor = Color.red;

    private Vector3 ScreenCenter
    {
        get
        {
            var rect = _canvasRect.rect;
            _screenCenter.x = rect.width * 0.5f;
            _screenCenter.y = rect.height * 0.5f;
            _screenCenter.z = 0f;
            return _screenCenter * _canvasRect.localScale.x;
        }
    }

    public EntityId Key { get; private set; }
    public bool LockedOn { get; set; }

    private void Awake()
    {
        _rectTransform = GetComponent<RectTransform>();
        if (_leadIndicator != null)
        {
            _leadRectTransform = _leadIndicator.GetComponent<RectTransform>();
        }
        if (_lockOnImage != null)
        {
            _baseLockOnScale = _lockOnImage.rectTransform.localScale;
            _baseLockOnColor = _lockOnImage.color;
        }
    }

    public void SetLockProgress(float progress)
    {
        _lockProgress = Mathf.Clamp01(progress);
    }

    private void LateUpdate()
    {
        if (_target == null)
        {
            Destroy(gameObject);
            return;
        }

        if (_mainCamera == null) _mainCamera = Camera.main;
        if (_mainCamera == null || _canvasRect == null) return;

        // Get normalized position of target
        Vector3 targetViewportPos = _mainCamera.WorldToViewportPoint(_target.position);

        if (SC_FlightHUD.HasActiveInstance)
        {
            // Unified SC_FlightHUD owns lead pipper, off-screen bogey chevrons, and primary lock bracket.
            if (_leadIndicator != null) _leadIndicator.enabled = false;
            if (_offScreenImage != null) _offScreenImage.enabled = false;

            if (TargetIsVisible(targetViewportPos) && !LockedOn)
            {
                Vector3 position = _mainCamera.ViewportToScreenPoint(targetViewportPos);
                position.z = 0f;
                _rectTransform.position = position;
                _rectTransform.rotation = Quaternion.identity;
                if (_targetBox != null) _targetBox.enabled = true;
                if (_lockOnImage != null) _lockOnImage.enabled = false;
            }
            else
            {
                if (_targetBox != null) _targetBox.enabled = false;
                if (_lockOnImage != null) _lockOnImage.enabled = false;
            }
            return;
        }

        // Display target reticle on target (legacy fallback)
        if (TargetIsVisible(targetViewportPos))
        {
            DisplayOnScreenReticle(targetViewportPos);
            UpdateLeadReticle();
            return;
        }

        if (_leadIndicator != null) _leadIndicator.enabled = false;
        DisplayOffScreenReticle(targetViewportPos);
    }

    public void Init(Transform target, Canvas mainCanvas, Transform player = null, float projectileSpeed = 0f)
    {
        _target = target;
        _targetRigidbody = _target != null ? _target.GetComponent<Rigidbody>() : null;
        Key = _target.GetEntityId();
        _mainCanvas = mainCanvas;
        _canvasRect = _mainCanvas.GetComponent<RectTransform>();
        _mainCamera = Camera.main;
        _projectileSpeed = projectileSpeed > 0f ? projectileSpeed : _defaultProjectileSpeed;
        ResolvePlayer(player);
        if (_leadIndicator != null && _leadRectTransform == null)
        {
            _leadRectTransform = _leadIndicator.GetComponent<RectTransform>();
        }
    }

    private void ResolvePlayer(Transform player)
    {
        if (player != null)
        {
            _player = player;
        }
        else if (_player == null)
        {
            _player = PlayerShipRegistry.PlayerTransform;
        }

        if (_player != null)
        {
            if (_playerRigidbody == null) _playerRigidbody = _player.GetComponent<Rigidbody>();
            if (_playerShipControl == null) _playerShipControl = _player.GetComponent<ShipControl>();
        }
    }

    private void UpdateLeadReticle()
    {
        if (_leadIndicator == null || _leadRectTransform == null) return;

        ResolvePlayer(null);
        if (_player == null)
        {
            _leadIndicator.enabled = false;
            return;
        }

        Vector3 targetVelocity = _targetRigidbody != null ? _targetRigidbody.linearVelocity : Vector3.zero;
        Vector3 shooterVelocity = _playerRigidbody != null ? _playerRigidbody.linearVelocity : Vector3.zero;
        if ((targetVelocity - shooterVelocity).sqrMagnitude < (_minLeadRelativeSpeed * _minLeadRelativeSpeed))
        {
            _leadIndicator.enabled = false;
            return;
        }

        float speed = _playerShipControl != null ? _playerShipControl.PrimaryProjectileSpeed : _projectileSpeed;
        if (!TryCalculateInterceptPosition(_player.position, shooterVelocity, _target.position, targetVelocity, speed, out Vector3 interceptPos))
        {
            _leadIndicator.enabled = false;
            return;
        }

        Vector3 leadViewportPos = _mainCamera.WorldToViewportPoint(interceptPos);
        if (!TargetIsVisible(leadViewportPos))
        {
            _leadIndicator.enabled = false;
            return;
        }

        Vector3 leadScreenPos = _mainCamera.ViewportToScreenPoint(leadViewportPos);
        leadScreenPos.z = 0f;
        _leadRectTransform.position = leadScreenPos;
        _leadRectTransform.rotation = Quaternion.identity;
        _leadIndicator.enabled = true;
    }

    /// <summary>
    /// Solves the quadratic intercept equation for projectile hit point against a moving target.
    /// </summary>
    public static bool TryCalculateInterceptPosition(
        Vector3 shooterPosition,
        Vector3 shooterVelocity,
        Vector3 targetPosition,
        Vector3 targetVelocity,
        float projectileSpeed,
        out Vector3 interceptPosition)
    {
        interceptPosition = targetPosition;
        if (projectileSpeed <= 0.01f) return false;

        Vector3 relativePosition = targetPosition - shooterPosition;
        Vector3 relativeVelocity = targetVelocity - shooterVelocity;

        float a = Vector3.Dot(relativeVelocity, relativeVelocity) - (projectileSpeed * projectileSpeed);
        float b = 2f * Vector3.Dot(relativePosition, relativeVelocity);
        float c = Vector3.Dot(relativePosition, relativePosition);

        float interceptTime = -1f;
        if (Mathf.Abs(a) < 1e-4f)
        {
            if (Mathf.Abs(b) > 1e-4f)
            {
                float t = -c / b;
                if (t > 0f) interceptTime = t;
            }
        }
        else
        {
            float discriminant = (b * b) - (4f * a * c);
            if (discriminant < 0f) return false;

            float sqrtDisc = Mathf.Sqrt(discriminant);
            float t1 = (-b - sqrtDisc) / (2f * a);
            float t2 = (-b + sqrtDisc) / (2f * a);

            if (t1 > 0f && t2 > 0f) interceptTime = Mathf.Min(t1, t2);
            else if (t1 > 0f) interceptTime = t1;
            else if (t2 > 0f) interceptTime = t2;
        }

        if (interceptTime <= 0f) return false;

        interceptPosition = targetPosition + (relativeVelocity * interceptTime);
        return true;
    }

    private bool TargetIsVisible(Vector3 position)
    {
        return position.x is >= 0f and <= 1f && position.y is >= 0f and <= 1f && position.z >= 0f;
    }

    private void DisplayOnScreenReticle(Vector3 targetViewportPos)
    {
        Vector3 position = _mainCamera.ViewportToScreenPoint(targetViewportPos);
        position.z = 0f;
        _rectTransform.position = position;
        _rectTransform.rotation = Quaternion.identity;
        _offScreenImage.enabled = false;

        if (LockedOn)
        {
            _targetBox.enabled = false;
            _lockOnImage.enabled = true;
            _lockOnImage.rectTransform.localScale = _baseLockOnScale;
            _lockOnImage.color = _baseLockOnColor;
        }
        else if (_lockProgress > 0f)
        {
            _targetBox.enabled = true;
            _lockOnImage.enabled = true;
            _lockOnImage.rectTransform.localScale = Vector3.Lerp(_baseLockOnScale * 2.2f, _baseLockOnScale, _lockProgress);
            _lockOnImage.color = Color.Lerp(new Color(1f, 0.78f, 0.15f, 0.65f), new Color(1f, 0.32f, 0.1f, 0.95f), _lockProgress);
        }
        else
        {
            _targetBox.enabled = true;
            _lockOnImage.enabled = false;
            _lockOnImage.rectTransform.localScale = _baseLockOnScale;
            _lockOnImage.color = _baseLockOnColor;
        }
    }

    private void DisplayOffScreenReticle(Vector3 targetViewportPos)
    {
        _targetBox.enabled = false;
        _lockOnImage.enabled = false;

        Vector3 center = ScreenCenter;
        float zSign = targetViewportPos.z < 0f ? -1f : 1f;
        Vector3 indicatorPosition = (_mainCamera.ViewportToScreenPoint(targetViewportPos) - center) * zSign;
        indicatorPosition.z = 0f;

        if (Mathf.Approximately(indicatorPosition.x, 0f) && Mathf.Approximately(indicatorPosition.y, 0f))
        {
            indicatorPosition.y = -1f;
        }

        float absX = Mathf.Max(0.0001f, Mathf.Abs(indicatorPosition.x));
        float absY = Mathf.Max(0.0001f, Mathf.Abs(indicatorPosition.y));
        float marginX = _offScreenMargin * _canvasRect.localScale.x;
        float marginY = _offScreenMargin * _canvasRect.localScale.y;

        float x = (center.x - marginX) / absX;
        float y = (center.y - marginY) / absY;

        if (x < y)
        {
            float angle = Vector3.SignedAngle(Vector3.right, indicatorPosition, Vector3.forward);
            indicatorPosition.x = Mathf.Sign(indicatorPosition.x) * (center.x - marginX);
            indicatorPosition.y = Mathf.Tan(Mathf.Deg2Rad * angle) * indicatorPosition.x;
        }
        else
        {
            float angle = Vector3.SignedAngle(Vector3.up, indicatorPosition, Vector3.forward);
            indicatorPosition.y = Mathf.Sign(indicatorPosition.y) * (center.y - marginY);
            indicatorPosition.x = -Mathf.Tan(Mathf.Deg2Rad * angle) * indicatorPosition.y;
        }

        indicatorPosition += center;
        _rectTransform.position = indicatorPosition;

        Vector3 rotation = _rectTransform.eulerAngles;
        rotation.z = Vector3.SignedAngle(Vector3.up, indicatorPosition - center, Vector3.forward);
        _rectTransform.eulerAngles = rotation;
        _offScreenImage.enabled = true;
    }
}
