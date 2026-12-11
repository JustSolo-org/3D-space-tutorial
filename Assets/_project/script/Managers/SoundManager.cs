using UnityEngine;
using UnityEngine.Audio;

[RequireComponent(typeof(AudioSource))]
public class SoundManager : MonoBehaviour
{
    public static SoundManager Instance;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStaticState()
    {
        Instance = null;
    }

    [SerializeField] private AudioMixerGroup _soundEffectsGroup;

    private AudioSource _audioSource;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        _audioSource = GetComponent<AudioSource>();
    }

    public static AudioSource Configure3DAudioSource(AudioSource audioSource)
    {
        if (audioSource == null) return null;
        audioSource.spatialize = true;
        audioSource.spatialBlend = 1.0f;
        audioSource.rolloffMode = AudioRolloffMode.Linear;
        audioSource.maxDistance = 500f;
        if (Instance != null && Instance._soundEffectsGroup != null)
        {
            audioSource.outputAudioMixerGroup = Instance._soundEffectsGroup;
        }
        return audioSource;
    }

    public void PlayClip(AudioClip clip, float volume = 1f)
    {
        if (_audioSource != null && clip != null)
        {
            _audioSource.PlayOneShot(clip, volume);
        }
    }
}