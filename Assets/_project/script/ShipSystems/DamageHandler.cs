using UnityEngine;
using UnityEngine.Events;

public class DamageHandler : MonoBehaviour, IDamageable
{
    [SerializeField] GameObject _explosionPrefab;
    [SerializeField] AudioClip _explosionSound;
    UnityEvent _healthChangedEvent;
    UnityEvent _objectDestroyedEvent;
    public int MaxHealth { get; private set; }
    public int Health { get; private set; }

    public UnityEvent HealthChanged => _healthChangedEvent ??= new UnityEvent();
    public UnityEvent ObjectDestroyed => _objectDestroyedEvent ??= new UnityEvent();

    // Awake removed - Init must be called explicitly by ShipControl, MissionManager, etc.
    // to avoid double-initialization conflicts.

    public void Init(int maxHealth)
    {
        Health = MaxHealth = maxHealth;
        HealthChanged.Invoke();
    }

    public void SetHealthSilent(int health, int maxHealth)
    {
        MaxHealth = Mathf.Max(1, maxHealth);
        Health = Mathf.Clamp(health, 0, MaxHealth);
        HealthChanged.Invoke();
    }

    public void TakeDamage(int damage, Vector3 hitPosition)
    {
        Health = Mathf.Max(0, Health - damage);
        HealthChanged.Invoke();
        if (Health > 0) return;
        if (_explosionPrefab != null)
        {
            float lifetime = _explosionPrefab.TryGetComponent<SC_ExplosionFeedback>(out var prefabFeedback)
                ? prefabFeedback.DefaultLifetime
                : 4.5f;

            GameObject explosion = VfxPoolManager.Instance.SpawnTimed(
                $"HullExp_{_explosionPrefab.name}",
                _explosionPrefab,
                transform.position,
                Quaternion.identity,
                lifetime);

            if (explosion != null && explosion.TryGetComponent<SC_ExplosionFeedback>(out var feedback))
            {
                feedback.Configure(1f, managedByPool: true);
            }
        }
        if (_explosionSound != null)
        {
            AudioPoolManager.Instance.PlayOneShot(transform.position, _explosionSound, 1f, 1f, 0.06f, 0.08f);
        }
        ObjectDestroyed.Invoke();
    }
}
