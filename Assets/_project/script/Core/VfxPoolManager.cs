using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.VFX;

/// <summary>
/// Generic object pool for VFX prefabs (Particle System or VFX Graph).
/// Zero-GC during sustained combat. Pre-warms on first request.
/// </summary>
[AddComponentMenu("3D Space Shooter/VFX Pool Manager")]
public class VfxPoolManager : MonoBehaviour
{
    private static VfxPoolManager s_instance;
    public static bool HasInstance => s_instance != null;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStaticState()
    {
        s_instance = null;
    }
    public static VfxPoolManager Instance
    {
        get
        {
            if (s_instance == null)
            {
                s_instance = FindAnyObjectByType<VfxPoolManager>();
                if (s_instance == null)
                {
                    var go = new GameObject("VFXPoolManager");
                    s_instance = go.AddComponent<VfxPoolManager>();
                    DontDestroyOnLoad(go);
                }
            }
            return s_instance;
        }
    }

    private class Pool
    {
        public GameObject prefab;
        public Queue<GameObject> available = new Queue<GameObject>();
        public List<GameObject> active = new List<GameObject>();
        public int prewarmCount = 5;
        public int maxSize = 64; // Cap pool size to prevent memory bloat

        public Pool(GameObject prefab, int prewarm)
        {
            this.prefab = prefab;
            this.prewarmCount = prewarm;
        }
    }

    private readonly Dictionary<string, Pool> m_pools = new Dictionary<string, Pool>();

    private const string k_ContainerName = "VFX Pools";

    private void Awake()
    {
        if (s_instance != null && s_instance != this)
        {
            Destroy(gameObject);
            return;
        }
        s_instance = this;
        DontDestroyOnLoad(gameObject);
    }

    private void OnEnable()
    {
        SceneManager.sceneUnloaded += OnSceneUnloaded;
    }

    private void OnDisable()
    {
        SceneManager.sceneUnloaded -= OnSceneUnloaded;
    }

    private void OnSceneUnloaded(Scene unloadedScene)
    {
        foreach (var kvp in m_pools)
        {
            Pool pool = kvp.Value;
            for (int i = pool.active.Count - 1; i >= 0; i--)
            {
                GameObject obj = pool.active[i];
                if (obj == null)
                {
                    pool.active.RemoveAt(i);
                    continue;
                }
                if (obj.scene == unloadedScene)
                {
                    obj.SetActive(false);
                    obj.transform.SetParent(GetPoolContainer(kvp.Key), true);
                    pool.active.RemoveAt(i);
                    pool.available.Enqueue(obj);
                }
            }
        }
    }

    /// <summary>
    /// Get a pooled VFX instance. Activates and returns it.
    /// If pool doesn't exist, creates it with default prewarm.
    /// </summary>
    public GameObject Get(string poolKey, GameObject prefab, Vector3 position, Quaternion rotation, Transform parent = null)
    {
        if (prefab == null) return null;

        if (!m_pools.TryGetValue(poolKey, out var pool))
        {
            pool = new Pool(prefab, 5);
            m_pools[poolKey] = pool;
            Prewarm(pool, poolKey);
        }

        GameObject instance = null;
        while (pool.available.Count > 0 && instance == null)
        {
            instance = pool.available.Dequeue();
        }

        if (instance != null)
        {
            instance.transform.SetParent(parent != null ? parent : GetPoolContainer(poolKey), false);
            instance.transform.SetPositionAndRotation(position, rotation);
            instance.SetActive(true);
        }
        else if (pool.active.Count < pool.maxSize)
        {
            instance = Instantiate(prefab, position, rotation, parent);
            instance.name = $"{prefab.name} (Pooled)";
        }
        else
        {
            // Pool exhausted: purge destroyed entries and reuse oldest live active instance
            for (int i = pool.active.Count - 1; i >= 0; i--)
            {
                if (pool.active[i] == null) pool.active.RemoveAt(i);
            }
            if (pool.active.Count > 0)
            {
                instance = pool.active[0];
                pool.active.RemoveAt(0);
                instance.transform.SetParent(parent != null ? parent : GetPoolContainer(poolKey), false);
                instance.transform.SetPositionAndRotation(position, rotation);
                instance.SetActive(true);
            }
            else
            {
                instance = Instantiate(prefab, position, rotation, parent);
                instance.name = $"{prefab.name} (Pooled)";
            }
        }

        pool.active.Add(instance);
        return instance;
    }

    /// <summary>
    /// Get a pooled VFX instance at world position with identity rotation.
    /// </summary>
    public GameObject Get(string poolKey, GameObject prefab, Vector3 position)
    {
        return Get(poolKey, prefab, position, Quaternion.identity, null);
    }

    /// <summary>
    /// Return a VFX instance to the pool.
    /// </summary>
    public void Return(string poolKey, GameObject instance)
    {
        if (m_pools.TryGetValue(poolKey, out var pool))
        {
            pool.active.Remove(instance);
            if (instance == null) return;
            if (!pool.available.Contains(instance))
            {
                instance.SetActive(false);
                instance.transform.SetParent(GetPoolContainer(poolKey), true);
                pool.available.Enqueue(instance);
            }
        }
        else if (instance != null)
        {
            // Pool doesn't exist (maybe cleared), just destroy
            Destroy(instance);
        }
    }

    /// <summary>
    /// Spawn a one-shot VFX and auto-return after duration.
    /// </summary>
    public GameObject SpawnTimed(string poolKey, GameObject prefab, Vector3 position, Quaternion rotation, float lifetime, Transform parent = null)
    {
        var instance = Get(poolKey, prefab, position, rotation, parent);
        if (instance != null)
        {
            StartCoroutine(ReturnAfterDelay(poolKey, instance, lifetime));
        }
        return instance;
    }

    /// <summary>
    /// Spawn a VFX Graph instance and trigger a GPU Event (for plasma bolts, etc.).
    /// </summary>
    public VisualEffect SpawnVFXGraph(string poolKey, GameObject prefab, Vector3 position, Quaternion rotation, string gpuEventName = "", Transform parent = null)
    {
        var instance = Get(poolKey, prefab, position, rotation, parent);
        if (instance == null) return null;
        var vfx = instance.GetComponent<VisualEffect>();
        if (vfx != null && !string.IsNullOrEmpty(gpuEventName))
        {
            vfx.SendEvent(gpuEventName);
        }
        return vfx;
    }

    private System.Collections.IEnumerator ReturnAfterDelay(string poolKey, GameObject instance, float delay)
    {
        yield return new WaitForSeconds(delay);
        if (instance != null) Return(poolKey, instance);
    }

    private void Prewarm(Pool pool, string poolKey)
    {
        if (pool.prefab == null) return;
        var container = GetPoolContainer(poolKey);
        for (int i = 0; i < pool.prewarmCount; i++)
        {
            var instance = Instantiate(pool.prefab, container);
            instance.SetActive(false);
            instance.name = $"{pool.prefab.name} (Prewarmed {i})";
            pool.available.Enqueue(instance);
        }
    }

    private Transform GetPoolContainer(string poolKey)
    {
        var container = transform.Find(k_ContainerName);
        if (container == null)
        {
            container = new GameObject(k_ContainerName).transform;
            container.SetParent(transform, false);
        }

        var poolContainer = container.Find(poolKey);
        if (poolContainer == null)
        {
            poolContainer = new GameObject(poolKey).transform;
            poolContainer.SetParent(container, false);
        }
        return poolContainer;
    }

    /// <summary>
    /// Clear all pools (editor/playmode transition).
    /// </summary>
    [ContextMenu("Clear All Pools")]
    public void ClearAll()
    {
        foreach (var kvp in m_pools)
        {
            foreach (var obj in kvp.Value.available) if (obj) Destroy(obj);
            foreach (var obj in kvp.Value.active) if (obj) Destroy(obj);
            kvp.Value.available.Clear();
            kvp.Value.active.Clear();
        }
        m_pools.Clear();

        var container = transform.Find(k_ContainerName);
        if (container) DestroyImmediate(container.gameObject);
    }

#if UNITY_EDITOR
    private void OnValidate()
    {
        if (!Application.isPlaying) return;
    }
#endif
}

/// <summary>
/// Pooled 3D audio sources with pitch/volume randomization for layered SFX.
/// </summary>
[AddComponentMenu("3D Space Shooter/Audio Pool Manager")]
public class AudioPoolManager : MonoBehaviour
{
    private static AudioPoolManager s_instance;
    public static bool HasInstance => s_instance != null;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStaticState()
    {
        s_instance = null;
    }
    public static AudioPoolManager Instance
    {
        get
        {
            if (s_instance == null)
            {
                s_instance = FindAnyObjectByType<AudioPoolManager>();
                if (s_instance == null)
                {
                    var go = new GameObject("AudioPoolManager");
                    s_instance = go.AddComponent<AudioPoolManager>();
                    DontDestroyOnLoad(go);
                }
            }
            return s_instance;
        }
    }

    private readonly Queue<AudioSource> m_available = new Queue<AudioSource>();
    private readonly List<AudioSource> m_active = new List<AudioSource>();
    private readonly Dictionary<AudioSource, Coroutine> m_coroutines = new Dictionary<AudioSource, Coroutine>();

    [SerializeField] private int m_prewarmCount = 16;
    [SerializeField] private float m_maxDistance = 500f;
    [SerializeField] private AnimationCurve m_spatialBlendCurve = AnimationCurve.Linear(0f, 0f, 1f, 1f);

    private const string k_ContainerName = "Audio Pool";

    private void Awake()
    {
        if (s_instance != null && s_instance != this)
        {
            Destroy(gameObject);
            return;
        }
        s_instance = this;
        DontDestroyOnLoad(gameObject);
        Prewarm();
    }

    private void OnEnable()
    {
        SceneManager.sceneUnloaded += OnSceneUnloaded;
    }

    private void OnDisable()
    {
        SceneManager.sceneUnloaded -= OnSceneUnloaded;
    }

    private void OnSceneUnloaded(Scene unloadedScene)
    {
        Transform container = GetAudioContainer();
        for (int i = m_active.Count - 1; i >= 0; i--)
        {
            AudioSource source = m_active[i];
            if (source == null)
            {
                m_active.RemoveAt(i);
                continue;
            }
            if (source.gameObject.scene == unloadedScene)
            {
                StopTrackedCoroutine(source);
                source.Stop();
                source.clip = null;
                source.transform.SetParent(container, true);
                source.gameObject.SetActive(true);
                source.enabled = true;
                m_active.RemoveAt(i);
                if (!m_available.Contains(source)) m_available.Enqueue(source);
            }
        }
    }

    private Transform GetAudioContainer()
    {
        return transform.Find(k_ContainerName) ?? transform;
    }

    private void StopTrackedCoroutine(AudioSource source)
    {
        if (source != null && m_coroutines.TryGetValue(source, out Coroutine co))
        {
            if (co != null) StopCoroutine(co);
            m_coroutines.Remove(source);
        }
    }

    private void Prewarm()
    {
        var container = new GameObject(k_ContainerName).transform;
        container.SetParent(transform, false);

        for (int i = 0; i < m_prewarmCount; i++)
        {
            var source = CreateSource(container);
            m_available.Enqueue(source);
        }
    }

    private AudioSource CreateSource(Transform parent)
    {
        var go = new GameObject("PooledAudioSource", typeof(AudioSource));
        go.transform.SetParent(parent, false);
        var source = go.GetComponent<AudioSource>();
        source.playOnAwake = false;
        source.spatialBlend = 1f; // 3D
        source.rolloffMode = AudioRolloffMode.Custom;
        source.maxDistance = m_maxDistance;
        source.SetCustomCurve(AudioSourceCurveType.CustomRolloff, m_spatialBlendCurve);
        source.dopplerLevel = 1f;
        source.spread = 180f;
        return source;
    }

    /// <summary>
    /// Get a pooled AudioSource, configure it, and play the clip.
    /// Returns the AudioSource for further control (e.g., loop management).
    /// </summary>
    public AudioSource Play(Vector3 position, AudioClip clip, float volume = 1f, float pitch = 1f,
                            float pitchRandomization = 0f, float volumeRandomization = 0f,
                            bool loop = false, float spatialBlend = 1f)
    {
        if (clip == null) return null;

        AudioSource source = null;
        while (m_available.Count > 0 && source == null)
        {
            source = m_available.Dequeue();
        }
        if (source == null)
        {
            source = CreateSource(GetAudioContainer());
        }

        StopTrackedCoroutine(source);
        source.transform.SetParent(GetAudioContainer(), false);
        if (!source.gameObject.activeSelf) source.gameObject.SetActive(true);
        if (!source.enabled) source.enabled = true;
        if (!source.gameObject.activeInHierarchy) return null;
        source.transform.position = position;
        source.clip = clip;
        source.volume = volume * Random.Range(1f - volumeRandomization, 1f + volumeRandomization);
        source.pitch = pitch * Random.Range(1f - pitchRandomization, 1f + pitchRandomization);
        source.loop = loop;
        source.spatialBlend = spatialBlend;
        source.Play();

        if (!m_active.Contains(source)) m_active.Add(source);

        if (!loop)
        {
            m_coroutines[source] = StartCoroutine(ReturnAfterPlay(source, clip.length / Mathf.Max(0.01f, source.pitch)));
        }

        return source;
    }

    /// <summary>
    /// Play a one-shot clip with automatic return.
    /// </summary>
    public void PlayOneShot(Vector3 position, AudioClip clip, float volume = 1f, float pitch = 1f,
                            float pitchRandomization = 0.06f, float volumeRandomization = 0.1f)
    {
        Play(position, clip, volume, pitch, pitchRandomization, volumeRandomization, false, 1f);
    }

    /// <summary>
    /// Play a looped clip (engine, missile thrust). Call StopLoop(source) to end.
    /// </summary>
    public AudioSource PlayLoop(Vector3 position, AudioClip clip, float volume = 1f, float pitch = 1f)
    {
        return Play(position, clip, volume, pitch, 0f, 0f, true, 1f);
    }

    /// <summary>
    /// Stop a looped source and return to pool.
    /// </summary>
    public void StopLoop(AudioSource source, float fadeTime = 0.5f)
    {
        if (source == null || !m_active.Contains(source)) return;

        // Immediately detach from the caller's hierarchy when safe; defer if parent is currently deactivating.
        if (CanSafelyReparent(source))
        {
            source.transform.SetParent(GetAudioContainer(), true);
        }
        StopTrackedCoroutine(source);
        if (fadeTime <= 0.001f || !gameObject.activeInHierarchy)
        {
            ReturnToPool(source);
            return;
        }
        m_coroutines[source] = StartCoroutine(FadeAndReturn(source, fadeTime));
    }

    private static bool CanSafelyReparent(AudioSource source)
    {
        if (source == null) return false;
        Transform parent = source.transform.parent;
        return parent == null || parent.gameObject.activeInHierarchy;
    }

    private System.Collections.IEnumerator ReturnAfterPlay(AudioSource source, float delay)
    {
        yield return new WaitForSeconds(delay);
        if (source != null) m_coroutines.Remove(source);
        ReturnToPool(source);
    }

    private System.Collections.IEnumerator FadeAndReturn(AudioSource source, float fadeTime)
    {
        if (source == null) yield break;
        float startVol = source.volume;
        float t = 0f;
        while (t < fadeTime)
        {
            if (source == null) yield break;
            t += Time.deltaTime;
            source.volume = Mathf.Lerp(startVol, 0f, t / fadeTime);
            yield return null;
        }
        m_coroutines.Remove(source);
        ReturnToPool(source);
    }

    private void ReturnToPool(AudioSource source)
    {
        m_active.Remove(source);
        if (source == null) return;
        m_coroutines.Remove(source);
        source.Stop();
        source.clip = null;
        if (CanSafelyReparent(source))
        {
            source.transform.SetParent(GetAudioContainer(), true);
        }
        if (!source.gameObject.activeSelf) source.gameObject.SetActive(true);
        if (!source.enabled) source.enabled = true;
        if (!m_available.Contains(source)) m_available.Enqueue(source);
    }

    /// <summary>
    /// Update looped source pitch/volume (call per frame for engine/thrust modulation).
    /// </summary>
    public void ModulateLoop(AudioSource source, float pitch, float volume)
    {
        if (source == null || !m_active.Contains(source)) return;
        source.pitch = pitch;
        source.volume = volume;
    }

    [ContextMenu("Clear Pool")]
    public void Clear()
    {
        foreach (var s in m_available) if (s) Destroy(s.gameObject);
        foreach (var s in m_active) if (s) Destroy(s.gameObject);
        m_available.Clear();
        m_active.Clear();
    }
}

/// <summary>
/// Pooled dynamic point lights for combat lighting (muzzles, bolts, explosions).
/// Respects URP AdditionalLightsPerObjectLimit (default 4).
/// </summary>
[AddComponentMenu("3D Space Shooter/Dynamic Combat Lighting")]
public class DynamicCombatLighting : MonoBehaviour
{
    private static DynamicCombatLighting s_instance;
    public static bool HasInstance => s_instance != null;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStaticState()
    {
        s_instance = null;
    }
    public static DynamicCombatLighting Instance
    {
        get
        {
            if (s_instance == null)
            {
                s_instance = FindAnyObjectByType<DynamicCombatLighting>();
                if (s_instance == null)
                {
                    var go = new GameObject("DynamicCombatLighting");
                    s_instance = go.AddComponent<DynamicCombatLighting>();
                    DontDestroyOnLoad(go);
                }
            }
            return s_instance;
        }
    }

    private class LightPool
    {
        public Queue<Light> available = new Queue<Light>();
        public List<Light> active = new List<Light>();
        public int maxLights = 32;
    }

    private readonly LightPool m_pool = new LightPool();

    [SerializeField] private int m_prewarmCount = 16;
    [SerializeField] private float m_defaultRange = 20f;
    [SerializeField] private float m_defaultIntensity = 10f;
    [SerializeField] private AnimationCurve m_defaultFalloff = AnimationCurve.EaseInOut(0f, 1f, 1f, 0f);

    private const string k_ContainerName = "Combat Lights";

    private void Awake()
    {
        if (s_instance != null && s_instance != this)
        {
            Destroy(gameObject);
            return;
        }
        s_instance = this;
        DontDestroyOnLoad(gameObject);
        Prewarm();
    }

    private void OnEnable()
    {
        SceneManager.sceneUnloaded += OnSceneUnloaded;
    }

    private void OnDisable()
    {
        SceneManager.sceneUnloaded -= OnSceneUnloaded;
    }

    private void OnSceneUnloaded(Scene unloadedScene)
    {
        Transform container = transform.Find(k_ContainerName) ?? transform;
        for (int i = m_pool.active.Count - 1; i >= 0; i--)
        {
            Light light = m_pool.active[i];
            if (light == null)
            {
                m_pool.active.RemoveAt(i);
                continue;
            }
            if (light.gameObject.scene == unloadedScene)
            {
                light.enabled = false;
                light.transform.SetParent(container, true);
                m_pool.active.RemoveAt(i);
                if (!m_pool.available.Contains(light)) m_pool.available.Enqueue(light);
            }
        }
    }

    private void Prewarm()
    {
        var container = new GameObject(k_ContainerName).transform;
        container.SetParent(transform, false);

        for (int i = 0; i < m_prewarmCount; i++)
        {
            var light = CreateLight(container);
            m_pool.available.Enqueue(light);
        }
    }

    private Light CreateLight(Transform parent)
    {
        var go = new GameObject("PooledLight", typeof(Light));
        go.transform.SetParent(parent, false);
        var light = go.GetComponent<Light>();
        light.type = LightType.Point;
        light.enabled = false;
        light.renderMode = LightRenderMode.Auto;
        light.useColorTemperature = false;
        return light;
    }

    /// <summary>
    /// Schedule a timed point light at position with custom parameters.
    /// Light auto-returns to pool after duration.
    /// </summary>
    public Light ScheduleLight(Vector3 position, Color color, float intensity, float range,
                               float duration, AnimationCurve falloff = null)
    {
        Light light = null;
        while (m_pool.available.Count > 0 && light == null)
        {
            light = m_pool.available.Dequeue();
        }
        if (light == null && m_pool.active.Count < m_pool.maxLights)
        {
            light = CreateLight(transform.Find(k_ContainerName) ?? transform);
        }
        else if (light == null)
        {
            for (int i = m_pool.active.Count - 1; i >= 0; i--)
            {
                if (m_pool.active[i] == null) m_pool.active.RemoveAt(i);
            }
            if (m_pool.active.Count > 0)
            {
                light = m_pool.active[0];
                m_pool.active.RemoveAt(0);
            }
            else
            {
                light = CreateLight(transform.Find(k_ContainerName) ?? transform);
            }
        }

        light.transform.position = position;
        light.color = color;
        light.intensity = intensity;
        light.range = range;
        light.enabled = true;

        m_pool.active.Add(light);
        StartCoroutine(ReturnLightAfter(light, duration, intensity, falloff));
        return light;
    }

    /// <summary>
    /// Convenience: muzzle flash light (short, bright, small range).
    /// </summary>
    public Light MuzzleFlash(Vector3 position, Color color, float intensityMultiplier = 1f)
    {
        return ScheduleLight(position, color,
            m_defaultIntensity * intensityMultiplier,
            m_defaultRange * 0.5f,
            0.05f,
            AnimationCurve.EaseInOut(0f, 1f, 1f, 0f));
    }

    /// <summary>
    /// Convenience: bolt impact light (medium duration).
    /// </summary>
    public Light BoltImpact(Vector3 position, Color color, float intensityMultiplier = 1f)
    {
        return ScheduleLight(position, color,
            m_defaultIntensity * intensityMultiplier * 0.7f,
            m_defaultRange * 0.7f,
            0.15f,
            AnimationCurve.EaseInOut(0f, 1f, 1f, 0f));
    }

    /// <summary>
    /// Convenience: explosion light (long, intense, large range).
    /// </summary>
    public Light Explosion(Vector3 position, Color color, float intensityMultiplier = 1f, float scale = 1f)
    {
        return ScheduleLight(position, color,
            m_defaultIntensity * intensityMultiplier * 2f,
            m_defaultRange * 3f * scale,
            0.5f,
            AnimationCurve.EaseInOut(0f, 1f, 1f, 0f));
    }

    /// <summary>
    /// Convenience: missile thrust light (looping, returns when stopped).
    /// </summary>
    public Light MissileThrust(Vector3 position, Color color, float intensity = 5f, float range = 15f)
    {
        var light = ScheduleLight(position, color, intensity, range, float.MaxValue);
        // Don't auto-return; caller must call ReturnLight(light)
        return light;
    }

    public void ReturnLight(Light light)
    {
        if (light == null || !m_pool.active.Contains(light)) return;
        light.enabled = false;
        m_pool.active.Remove(light);
        m_pool.available.Enqueue(light);
        light.transform.SetParent(transform.Find(k_ContainerName) ?? transform, true);
    }

    private System.Collections.IEnumerator ReturnLightAfter(Light light, float delay, float baseIntensity, AnimationCurve falloff)
    {
        if (float.IsInfinity(delay) || delay >= float.MaxValue * 0.5f) yield break; // Manual return
        if (falloff != null && delay > 0f)
        {
            float elapsed = 0f;
            while (elapsed < delay && light != null && light.enabled)
            {
                light.intensity = baseIntensity * Mathf.Max(0f, falloff.Evaluate(Mathf.Clamp01(elapsed / delay)));
                elapsed += Time.deltaTime;
                yield return null;
            }
        }
        else
        {
            yield return new WaitForSeconds(delay);
        }
        ReturnLight(light);
    }

    [ContextMenu("Clear Pool")]
    public void Clear()
    {
        foreach (var l in m_pool.available) if (l) Destroy(l.gameObject);
        foreach (var l in m_pool.active) if (l) Destroy(l.gameObject);
        m_pool.available.Clear();
        m_pool.active.Clear();
    }
}