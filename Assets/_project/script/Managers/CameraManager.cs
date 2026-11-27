using System.Collections.Generic;
using Sirenix.OdinInspector;
using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.InputSystem;

public class CameraManager : MonoBehaviour
{
    private enum VirtualCameras
    {
        NoSelection = -1,
        CockpitCamera = 0,
        FollowCamera = 1,
        EnemyFollowCamera = 2,
    }

    [BoxGroup("Virtual cameras")] [SerializeField] [Required]
    private List<GameObject> _virtualCameras;

    public Transform ActiveCamera { get; private set; }
    public UnityEvent ActiveCameraChanged { get; private set; }

    private VirtualCameras _activeCameraIndex = VirtualCameras.CockpitCamera;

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
        ActiveCameraChanged = new UnityEvent();
    }

    private void Start()
    {
        SetActiveCamera(VirtualCameras.CockpitCamera);
    }

    private void Update()
    {
        SetActiveCamera(CameraKeyPressed);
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
                ActiveCamera = cinemachineCam != null ? cinemachineCam.transform : cam.transform;
                ActiveCameraChanged?.Invoke();
            }
            else
            {
                cam.SetActive(false);
            }
        }
    }
}
