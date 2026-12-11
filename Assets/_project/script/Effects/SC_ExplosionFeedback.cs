using UnityEngine;

/// <summary>
/// Plays layered 3D explosion SFX, dynamic combat light, camera impulse, and URP particle replay
/// for pooled or directly instantiated hull/asteroid explosion prefabs.
/// </summary>
public class SC_ExplosionFeedback : MonoBehaviour
{
    [Header("Layered Explosion Audio")]
    [SerializeField] private AudioClip _primaryClip;
    [SerializeField] private AudioClip _secondaryClip;
    [SerializeField] private AudioClip _debrisClip;
    [SerializeField] [Range(0f, 1.5f)] private float _volume = 1f;

    [Header("Lighting & Camera Impulse")]
    [SerializeField] private Color _flashColor = new Color(1f, 0.55f, 0.2f, 1f);
    [SerializeField] private float _lightIntensity = 2f;
    [SerializeField] private float _lightRangeScale = 1.6f;
    [SerializeField] private float _impulseRadius = 240f;

    [Header("Lifecycle")]
    [SerializeField] private float _lifetime = 4.5f;

    private static SC_CameraJuice s_cachedCameraJuice;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStaticState()
    {
        s_cachedCameraJuice = null;
    }

    private ParticleSystem[] _particleSystems;
    private bool _managedByPool;
    private bool _pendingTrigger;
    private float _age;

    public float DefaultLifetime => _lifetime;

    private void Awake()
    {
        _particleSystems = GetComponentsInChildren<ParticleSystem>(true);
    }

    private void OnEnable()
    {
        _age = 0f;
        _pendingTrigger = true;
    }

    private void OnDisable()
    {
        transform.localScale = Vector3.one;
        _pendingTrigger = false;
        _managedByPool = false;
    }

    /// <summary>
    /// Configures explosion scale and pool ownership immediately after spawning via VfxPoolManager.
    /// </summary>
    public void Configure(float scale, bool managedByPool)
    {
        float safeScale = Mathf.Max(0.1f, scale);
        transform.localScale = Vector3.one * safeScale;
        _managedByPool = managedByPool;
        _pendingTrigger = false;
        PlayEffects(safeScale);
    }

    private void Update()
    {
        if (_pendingTrigger)
        {
            _pendingTrigger = false;
            PlayEffects(Mathf.Max(0.1f, transform.localScale.x));
        }

        if (_managedByPool) return;

        _age += Time.deltaTime;
        if (_age >= _lifetime)
        {
            Destroy(gameObject);
        }
    }

    private void PlayEffects(float scale)
    {
        if (!Application.isPlaying) return;

        if (_particleSystems == null)
        {
            _particleSystems = GetComponentsInChildren<ParticleSystem>(true);
        }

        for (int i = 0; i < _particleSystems.Length; i++)
        {
            ParticleSystem ps = _particleSystems[i];
            if (ps == null) continue;
            ps.Clear(true);
            ps.Play(true);
        }

        Vector3 pos = transform.position;
        if (_primaryClip != null)
        {
            AudioPoolManager.Instance.PlayOneShot(pos, _primaryClip, _volume, 1f, 0.06f, 0.08f);
        }
        if (_secondaryClip != null)
        {
            AudioPoolManager.Instance.PlayOneShot(pos, _secondaryClip, _volume * 0.85f, 1f, 0.08f, 0.08f);
        }
        if (_debrisClip != null)
        {
            AudioPoolManager.Instance.PlayOneShot(pos, _debrisClip, _volume * 0.7f, 1f, 0.1f, 0.08f);
        }

        DynamicCombatLighting.Instance.Explosion(pos, _flashColor, _lightIntensity, _lightRangeScale * Mathf.Max(0.5f, scale));

        if (s_cachedCameraJuice == null)
        {
            s_cachedCameraJuice = FindAnyObjectByType<SC_CameraJuice>();
        }
        if (s_cachedCameraJuice != null)
        {
            s_cachedCameraJuice.TriggerExplosionImpulse(pos, _impulseRadius);
        }
    }
}
