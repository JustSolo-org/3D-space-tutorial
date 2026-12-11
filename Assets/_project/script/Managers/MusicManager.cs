using UnityEngine;
using UnityEngine.Audio;

public class MusicManager : MonoBehaviour
{
    public static MusicManager Instance;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStaticState()
    {
        Instance = null;
    }

    [SerializeField] private AudioMixerSnapshot _patrolSnapshot;
    [SerializeField] private AudioMixerSnapshot _combatSnapshot;
    [SerializeField] private AudioMixerSnapshot _gameOverSnapshot;
    [SerializeField] private AudioClip[] _patrolMusic;
    [SerializeField] private AudioClip[] _combatMusic;
    [SerializeField] private AudioSource _patrolAudioSource;
    [SerializeField] private AudioSource _combatAudioSource;
    [SerializeField] private AudioSource _gameOverAudioSource;

    private int _patrolMusicIndex, _combatMusicIndex;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
    }

    public void PlayCombatMusic()
    {
        if (_combatMusic == null || _combatMusic.Length == 0 || _combatAudioSource == null) return;
        _combatAudioSource.Stop();
        _combatAudioSource.clip = _combatMusic[_combatMusicIndex];
        _combatAudioSource.Play();
        if (_combatSnapshot != null) _combatSnapshot.TransitionTo(1f);
        _combatMusicIndex = (_combatMusicIndex + 1) % _combatMusic.Length;
    }

    public void PlayPatrolMusic()
    {
        if (_patrolMusic == null || _patrolMusic.Length == 0 || _patrolAudioSource == null) return;
        _patrolAudioSource.Stop();
        _patrolAudioSource.clip = _patrolMusic[_patrolMusicIndex];
        _patrolAudioSource.Play();
        if (_patrolSnapshot != null) _patrolSnapshot.TransitionTo(1f);
        _patrolMusicIndex = (_patrolMusicIndex + 1) % _patrolMusic.Length;
    }

    public void PlayGameOverMusic()
    {
        if (_gameOverAudioSource != null) _gameOverAudioSource.Play();
        if (_gameOverSnapshot != null) _gameOverSnapshot.TransitionTo(1f);
    }
}