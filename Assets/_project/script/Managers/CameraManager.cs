using System.Collections.Generic;
using Sirenix.OdinInspector;
using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.InputSystem;

public class CameraManager : MonoBehaviour
{
    public static CameraManager Instance { get; private set; }

    private enum VirtualCameras
    {
        NoSelection = -1,
        CockpitCamera = 0,
        FollowCamera = 1,
        EnemyFollowCamera = 2,
    }

    [BoxGroup("Virtual cameras")] [SerializeField] [Required]
    private List<GameObject> _virtualCameras;

    [BoxGroup("War Thunder Zoom")]
    [SerializeField] [Range(0.3f, 0.85f)] private float _zoomFovMultiplier = 0.55f;
    [BoxGroup("War Thunder Zoom")]
    [SerializeField] private float _zoomLerpSpeed = 10f;
    [BoxGroup("War Thunder Zoom")]
    [SerializeField] private int _playerCameraCount = 2;

    public Transform ActiveCamera { get; private set; }
    public bool IsCockpitCameraActive => _activeCameraIndex == VirtualCameras.CockpitCamera;
    public bool IsZoomed { get; private set; }
    public UnityEvent ActiveCameraChanged { get; private set; }

    private VirtualCameras _activeCameraIndex = VirtualCameras.CockpitCamera;
    private CinemachineCamera _activeCinemachineCamera;
    private readonly Dictionary<CinemachineCamera, float> _baseFovs = new Dictionary<CinemachineCamera, float>();

    private VirtualCameras CameraKeyPressed
    {
        get
        {
            Keyboard keyboard = Keyboard.current;
            if (keyboard != null)
            {
                for (int i = 0; i < _virtualCameras.Count; ++i)
                {
                    if (keyboard[Key.Digit1 + i].wasPressedThisFrame) return (VirtualCameras)i;
                }
            }

            Gamepad gamepad = Gamepad.current;
            if (gamepad != null && _virtualCameras.Count > 0 &&
                (gamepad.buttonNorth.wasPressedThisFrame || gamepad.dpad.right.wasPressedThisFrame))
            {
                int nextIndex = ((int)_activeCameraIndex + 1) % _virtualCameras.Count;
                return (VirtualCameras)nextIndex;
            }

            return VirtualCameras.NoSelection;
        }
    }

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
        ActiveCameraChanged = new UnityEvent();
    }

    private void Start()
    {
        CacheBaseFovs();
        SetActiveCamera(VirtualCameras.CockpitCamera);
    }

    private void Update()
    {
        SetActiveCamera(CameraKeyPressed);
        UpdateZoomFov();
    }

    public void TogglePlayerCamera()
    {
        if (_virtualCameras == null || _virtualCameras.Count == 0) return;
        int count = Mathf.Clamp(_playerCameraCount, 1, _virtualCameras.Count);
        int nextIndex = ((int)_activeCameraIndex + 1) % count;
        SetActiveCamera((VirtualCameras)nextIndex);
    }

    public void ApplyPreferredPlayerCamera(int index)
    {
        if (_virtualCameras == null || _virtualCameras.Count == 0) return;
        int count = Mathf.Clamp(_playerCameraCount, 1, _virtualCameras.Count);
        int clamped = Mathf.Clamp(index, 0, count - 1);
        SetActiveCamera((VirtualCameras)clamped);
    }

    public void ToggleZoom()
    {
        SetZoomed(!IsZoomed);
    }

    public void SetZoomed(bool zoomed)
    {
        IsZoomed = zoomed;
    }

    private void CacheBaseFovs()
    {
        if (_virtualCameras == null) return;
        foreach (GameObject cam in _virtualCameras)
        {
            if (cam == null) continue;
            CinemachineCamera vcam = cam.GetComponentInChildren<CinemachineCamera>(true);
            if (vcam != null && !_baseFovs.ContainsKey(vcam))
            {
                _baseFovs[vcam] = vcam.Lens.FieldOfView;
            }
        }
    }

    private void UpdateZoomFov()
    {
        if (_activeCinemachineCamera == null) return;
        if (!_baseFovs.TryGetValue(_activeCinemachineCamera, out float baseFov))
        {
            baseFov = _activeCinemachineCamera.Lens.FieldOfView;
            _baseFovs[_activeCinemachineCamera] = baseFov;
        }

        float targetFov = IsZoomed ? baseFov * _zoomFovMultiplier : baseFov;
        var lens = _activeCinemachineCamera.Lens;
        lens.FieldOfView = Mathf.Lerp(lens.FieldOfView, targetFov, _zoomLerpSpeed * Time.unscaledDeltaTime);
        _activeCinemachineCamera.Lens = lens;
    }

    private void SetActiveCamera(VirtualCameras selectedCamera)
    {
        if (selectedCamera == VirtualCameras.NoSelection)
        {
            return;
        }

        _activeCameraIndex = selectedCamera;

        VirtualCameras camIndex = VirtualCameras.CockpitCamera;
        foreach (GameObject cam in _virtualCameras)
        {
            if (cam == null)
            {
                camIndex++;
                continue;
            }

            if (camIndex++ == selectedCamera)
            {
                cam.SetActive(true);
                var cinemachineCam = cam.GetComponentInChildren<CinemachineCamera>(true);
                if (cinemachineCam != null && !_baseFovs.ContainsKey(cinemachineCam))
                {
                    _baseFovs[cinemachineCam] = cinemachineCam.Lens.FieldOfView;
                }
                _activeCinemachineCamera = cinemachineCam;
                ActiveCamera = cinemachineCam != null ? cinemachineCam.transform : cam.transform;
                ActiveCameraChanged?.Invoke();
            }
            else
            {
                if (cam.TryGetComponent<CinemachineCamera>(out var offVcam) ||
                    (offVcam = cam.GetComponentInChildren<CinemachineCamera>(true)) != null)
                {
                    if (_baseFovs.TryGetValue(offVcam, out float baseFov))
                    {
                        var lens = offVcam.Lens;
                        lens.FieldOfView = baseFov;
                        offVcam.Lens = lens;
                    }
                }
                cam.SetActive(false);
            }
        }
    }
}
