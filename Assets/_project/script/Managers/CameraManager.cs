using System.Collections.Generic;
using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.InputSystem;

public class CameraManager : MonoBehaviour
{
    public static CameraManager Instance { get; private set; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStaticState()
    {
        Instance = null;
    }

    private enum VirtualCameras
    {
        NoSelection = -1,
        CockpitCamera = 0,
        FollowCamera = 1,
        EnemyFollowCamera = 2,
    }

    [Header("Virtual Cameras")]
    [SerializeField]
    private List<GameObject> _virtualCameras;

    [Header("Target Zoom")]
    [SerializeField] [Range(0.3f, 0.85f)] private float _zoomFovMultiplier = 0.55f;
    [SerializeField] private float _zoomLerpSpeed = 10f;
    [SerializeField] private int _playerCameraCount = 2;
    [SerializeField] private InputActionAsset _inputActions;

    public Transform ActiveCamera { get; private set; }
    public bool IsCockpitCameraActive => _activeCameraIndex == VirtualCameras.CockpitCamera;
    public bool IsZoomed { get; private set; }
    public UnityEvent ActiveCameraChanged { get; private set; }

    private VirtualCameras _activeCameraIndex = VirtualCameras.CockpitCamera;
    private CinemachineCamera _activeCinemachineCamera;
    private readonly Dictionary<CinemachineCamera, float> _baseFovs = new Dictionary<CinemachineCamera, float>();
    private InputActionAsset _runtimeActions;
    private InputAction _zoomAction;
    private InputAction _switchCameraAction;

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

    private void OnEnable()
    {
        SetupDesktopActions();
        DesktopKeybindStore.BindingsChanged += ReloadKeybinds;
        InputActionHelper.SetActionsEnabled(true, _zoomAction, _switchCameraAction);
        PlayerShipRegistry.OnShipSwapped += BindCamerasToActiveShip;
    }

    private void OnDisable()
    {
        DesktopKeybindStore.BindingsChanged -= ReloadKeybinds;
        InputActionHelper.SetActionsEnabled(false, _zoomAction, _switchCameraAction);
        PlayerShipRegistry.OnShipSwapped -= BindCamerasToActiveShip;
    }

    private void OnDestroy()
    {
        InputActionHelper.DestroyClone(ref _runtimeActions);
    }

    private void SetupDesktopActions()
    {
        if (_zoomAction != null && _switchCameraAction != null) return;

        InputActionAsset source = _inputActions;
        if (source == null)
        {
            var desktopMove = FindAnyObjectByType<DesktopMovementControls>();
            if (desktopMove != null) source = desktopMove.InputActionsAsset;
        }

        _runtimeActions = InputActionHelper.CloneAsset(source);
        if (_runtimeActions != null)
        {
            DesktopKeybindStore.ApplyOverrides(_runtimeActions);
            _zoomAction = _runtimeActions.FindAction("Ship/Zoom", throwIfNotFound: false);
            _switchCameraAction = _runtimeActions.FindAction("Ship/SwitchCamera", throwIfNotFound: false);
        }

        if (_zoomAction == null)
        {
            _zoomAction = new InputAction("Zoom", InputActionType.Button, "<Keyboard>/z");
        }
        if (_switchCameraAction == null)
        {
            _switchCameraAction = new InputAction("SwitchCamera", InputActionType.Button, "<Keyboard>/v");
        }
    }

    private void ReloadKeybinds()
    {
        if (_runtimeActions != null)
        {
            DesktopKeybindStore.ApplyOverrides(_runtimeActions);
        }
    }

    private void Start()
    {
        // Defer initial bind to next frame to ensure PlayerShipRegistry is ready
        StartCoroutine(BindCamerasNextFrame());
        CacheBaseFovs();
        SetActiveCamera(VirtualCameras.CockpitCamera);
    }

    private System.Collections.IEnumerator BindCamerasNextFrame()
    {
        yield return null;
        BindCamerasToActiveShip();
    }

    public void BindCamerasToActiveShip()
    {
        Transform shipTf = PlayerShipRegistry.PlayerTransform;
        if (shipTf == null || _virtualCameras == null) return;

        var rig = PlayerShipRegistry.ActiveRig != null ? PlayerShipRegistry.ActiveRig : shipTf.GetComponent<ShipMountRig>();

        // 0: CockpitCamera - preserve or attach under ship's CockpitAnchor cleanly
        if (_virtualCameras.Count > 0)
        {
            Transform targetAnchor = rig != null && rig.CockpitAnchor != null
                ? rig.CockpitAnchor
                : shipTf.Find("CockpitAnchor");

            GameObject cockpitObj = _virtualCameras[0];
            if (cockpitObj == null)
            {
                Transform existingCam = shipTf.GetComponentInChildren<CinemachineCamera>(true)?.gameObject.transform;
                cockpitObj = existingCam != null ? existingCam.gameObject : null;
                if (cockpitObj == null)
                {
                    cockpitObj = new GameObject("CockpitCamera");
                    var vcam = new GameObject("CM vcam1");
                    vcam.transform.SetParent(cockpitObj.transform, false);
                    var cmCam = vcam.AddComponent<CinemachineCamera>();
                    cmCam.Lens.FieldOfView = 68.5f;
                    cmCam.Lens.NearClipPlane = 0.25f;
                    cmCam.Lens.FarClipPlane = 25000f;
                }
                _virtualCameras[0] = cockpitObj;
            }

            if (targetAnchor != null && cockpitObj.transform.parent != targetAnchor)
            {
                cockpitObj.transform.SetParent(targetAnchor, false);
                cockpitObj.transform.localPosition = Vector3.zero;
                cockpitObj.transform.localRotation = Quaternion.identity;
            }
            else if (targetAnchor == null && !cockpitObj.transform.IsChildOf(shipTf))
            {
                cockpitObj.transform.SetParent(shipTf, false);
                Vector3 ext = rig != null ? rig.CombinedBounds.extents : new Vector3(4f, 2f, 5f);
                cockpitObj.transform.localPosition = new Vector3(0f, ext.y * 0.45f, ext.z * 0.2f);
                cockpitObj.transform.localRotation = Quaternion.identity;
            }
        }

        // 1: FollowCamera - retarget Follow / LookAt and frame distance to ship size
        if (_virtualCameras.Count > 1 && _virtualCameras[1] != null)
        {
            var vcam = _virtualCameras[1].GetComponentInChildren<CinemachineCamera>(true);
            if (vcam != null)
            {
                vcam.Follow = shipTf;
                vcam.LookAt = shipTf;
                var follow = vcam.GetComponent<CinemachineFollow>();
                if (follow != null && rig != null)
                {
                    float dist = Mathf.Max(13f, rig.ShipLength * 1.35f + rig.ShipRadius * 0.4f);
                    float height = Mathf.Max(2.5f, rig.CombinedBounds.extents.y * 0.9f);
                    follow.FollowOffset = new Vector3(0f, height, -dist);
                }
            }
        }
    }

    private void Update()
    {
        if (!GameManager.IsGameplayBlocked && !MobileControlSettings.IsMobileInputActive)
        {
            if (_zoomAction != null && _zoomAction.WasPressedThisFrame())
            {
                ToggleZoom();
            }
            if (_switchCameraAction != null && _switchCameraAction.WasPressedThisFrame())
            {
                TogglePlayerCamera();
            }
        }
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
