using UnityEngine;

/// <summary>
/// Full 3D Planet controller: slow axial rotation, PlanetaryRing eclipse shadow sync,
/// and upper-atmosphere proximity warning / gentle buoyancy cushion for fly-near immersion.
/// </summary>
public class PlanetController : MonoBehaviour
{
    [Header("Planet Visuals")]
    [SerializeField] private string _planetName = "TERRA";
    [SerializeField] private float _axialSpinSpeed = 0.45f;
    [SerializeField] private Renderer _ringRenderer;
    [SerializeField] private float _surfaceRadius = 600f;
    [SerializeField] private float _atmosphereThickness = 110f;

    [Header("Atmosphere Cushion")]
    [SerializeField] private float _repelForce = 45f;

    private static readonly int PropPlanetCenter = Shader.PropertyToID("_PlanetCenter");
    private static readonly int PropPlanetRadius = Shader.PropertyToID("_PlanetRadius");

    private Material _ringMatInstance;
    public bool PlayerInAtmosphere { get; private set; }
    public string PlanetName => _planetName;

    public static string ActiveAtmosphericWarning { get; private set; }

    private void Awake()
    {
        if (_ringRenderer != null)
        {
            _ringMatInstance = _ringRenderer.material;
            UpdateRingShadowUniforms();
        }
    }

    private void OnDisable()
    {
        if (PlayerInAtmosphere)
        {
            PlayerInAtmosphere = false;
            if (ActiveAtmosphericWarning == $"ATMOSPHERIC ENTRY: {_planetName}")
            {
                ActiveAtmosphericWarning = null;
            }
        }
    }

    private void OnDestroy()
    {
        if (_ringMatInstance != null)
        {
            Destroy(_ringMatInstance);
            _ringMatInstance = null;
        }
    }

    private void Update()
    {
        transform.Rotate(Vector3.up, _axialSpinSpeed * Time.deltaTime, Space.Self);
        if (_ringMatInstance != null)
        {
            UpdateRingShadowUniforms();
        }

        CheckPlayerProximity();
    }

    private void UpdateRingShadowUniforms()
    {
        _ringMatInstance.SetVector(PropPlanetCenter, transform.position);
        _ringMatInstance.SetFloat(PropPlanetRadius, _surfaceRadius);
    }

    private void CheckPlayerProximity()
    {
        if (!(PlayerShipRegistry.ActiveTelemetry is ShipControl sc) || sc == null)
        {
            PlayerInAtmosphere = false;
            return;
        }

        Vector3 toPlayer = sc.transform.position - transform.position;
        float dist = toPlayer.magnitude;
        float entryDist = _surfaceRadius + _atmosphereThickness;

        if (dist < entryDist)
        {
            PlayerInAtmosphere = true;
            ActiveAtmosphericWarning = $"ATMOSPHERIC ENTRY: {_planetName}";

            // Gentle upper-atmosphere thermal cushion pushing away from planet core so ships can skim clouds
            if (dist < _surfaceRadius + (_atmosphereThickness * 0.45f))
            {
                Rigidbody rb = sc.GetComponent<Rigidbody>();
                if (rb != null)
                {
                    float depthRatio = Mathf.Clamp01(1f - (dist - _surfaceRadius) / Mathf.Max(1f, _atmosphereThickness * 0.45f));
                    rb.AddForce(toPlayer.normalized * (_repelForce * (0.4f + depthRatio)), ForceMode.Acceleration);
                }
            }
        }
        else if (PlayerInAtmosphere)
        {
            PlayerInAtmosphere = false;
            if (ActiveAtmosphericWarning == $"ATMOSPHERIC ENTRY: {_planetName}")
            {
                ActiveAtmosphericWarning = null;
            }
        }
    }
}
