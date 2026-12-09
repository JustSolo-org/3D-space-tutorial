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
            SyncFromActiveScene(MissionManager.Instance.CurrentMission.MissionNumber);
        }
        else
        {
            SyncFromActiveScene(0);
        }
    }

    private void OnDisable()
    {
        MissionManager.AnyMissionStarted -= OnMissionStarted;
    }

    private void OnMissionStarted(MissionDefinition mission)
    {
        if (mission == null) return;
        SyncFromActiveScene(mission.MissionNumber);
    }

    /// <summary>
    /// Aligns Background Camera's Skybox component with the active mission scene's RenderSettings.skybox,
    /// falling back to the indexed material list when an additive scene has none configured.
    /// </summary>
    public void SyncFromActiveScene(int missionNumber = 0)
    {
        Material sceneSky = RenderSettings.skybox;
        if (sceneSky != null && sceneSky.name != "Default-Skybox")
        {
            if (_skybox != null)
            {
                _skybox.material = sceneSky;
            }
            return;
        }

        if (_skyboxMaterials != null && _skyboxMaterials.Count > 0)
        {
            int index = missionNumber > 0 ? Mathf.Abs(missionNumber - 1) % _skyboxMaterials.Count : 0;
            ChangeSkybox(index);
        }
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