using System.Collections.Generic;
using UnityEngine;

[RequireComponent(typeof(Skybox))]
public class SkyboxSetter : MonoBehaviour
{
    [SerializeField] private List<Material> _skyboxMaterials;

    private Skybox _skybox;

    private void Awake()
    {
        _skybox = GetComponent<Skybox>();
    }

    private void OnEnable()
    {
        MissionManager.AnyMissionStarted += OnMissionStarted;

        if (MissionManager.Instance != null && MissionManager.Instance.CurrentMission != null)
        {
            ApplyMissionSkybox(MissionManager.Instance.CurrentMission.MissionNumber);
        }
        else
        {
            ChangeSkybox(0);
        }
    }

    private void OnDisable()
    {
        MissionManager.AnyMissionStarted -= OnMissionStarted;
    }

    private void OnMissionStarted(MissionDefinition mission)
    {
        if (mission == null) return;
        ApplyMissionSkybox(mission.MissionNumber);
    }

    private void ApplyMissionSkybox(int missionNumber)
    {
        if (_skyboxMaterials == null || _skyboxMaterials.Count == 0) return;
        int index = Mathf.Abs(missionNumber - 1) % _skyboxMaterials.Count;
        ChangeSkybox(index);
    }

    public void ChangeSkybox(int skyBox)
    {
        if (_skyboxMaterials == null || skyBox < 0 || skyBox >= _skyboxMaterials.Count) return;

        Material mat = _skyboxMaterials[skyBox];
        if (mat == null) return;

        if (_skybox != null)
        {
            _skybox.material = mat;
        }
        RenderSettings.skybox = mat;
    }
}