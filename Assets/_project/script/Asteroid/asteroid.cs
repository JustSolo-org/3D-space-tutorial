using System;
using UnityEngine;

public class Asteroid : MonoBehaviour, IDamageable
{
    public event Action<Asteroid> Destroyed;
    public static event Action<Asteroid> AnyAsteroidDestroyed;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStaticState()
    {
        AnyAsteroidDestroyed = null;
    }

    [SerializeField] private FracturedAsteroid _fracturedAsteroidPrefab;
    [SerializeField] private GameObject _explosionPrefab;
    [SerializeField] private AudioClip _explosionSound;

    private Transform _transform;
    private bool _fractured;

    private static int s_playerLayer = -1;
    private static int s_enemyLayer = -1;

    private void Awake()
    {
        _transform = transform;
        if (s_playerLayer == -1)
        {
            s_playerLayer = LayerMask.NameToLayer("Player");
            s_enemyLayer = LayerMask.NameToLayer("Enemy");
        }
    }

    public void TakeDamage(int damage, Vector3 hitPosition)
    {
        FractureAsteroid(hitPosition);
    }

    private void OnCollisionEnter(Collision collision)
    {
        // Check if collision is with the player shield or ship
        Shield shield = collision.collider.GetComponentInParent<Shield>();
        if (shield == null)
        {
            shield = collision.collider.GetComponent<Shield>();
        }

        if (shield == null)
        {
            ShipControl ship = collision.collider.GetComponentInParent<ShipControl>();
            if (ship != null)
            {
                shield = ship.GetComponentInChildren<Shield>();
            }
        }

        Vector3 hitPoint = collision.contacts.Length > 0 ? collision.GetContact(0).point : transform.position;
        float relativeSpeed = collision.relativeVelocity.magnitude;
        // Collision damage scales with impact speed (250 minimum up to 1500)
        int damage = Mathf.Clamp((int)(relativeSpeed * 50f), 250, 1500);

        if (shield != null)
        {
            shield.TakeDamage(damage, hitPoint);
            FractureAsteroid(hitPoint);
            return;
        }

        // Check if collision is with a ship hull (Player or Enemy layer)
        int layer = collision.gameObject.layer;
        int colLayer = collision.collider.gameObject.layer;

        if (layer == s_playerLayer || colLayer == s_playerLayer || layer == s_enemyLayer || colLayer == s_enemyLayer)
        {
            IDamageable damageable = collision.collider.GetComponentInParent<IDamageable>();
            if (damageable != null && (MonoBehaviour)damageable != this)
            {
                damageable.TakeDamage(damage, hitPoint);
            }
            FractureAsteroid(hitPoint);
        }
    }

    private void FractureAsteroid(Vector3 hitPosition)
    {
        if (_fractured) return;
        _fractured = true;

        if (_fracturedAsteroidPrefab != null)
        {
            FracturedAsteroid fractured = Instantiate(_fracturedAsteroidPrefab, _transform.position, _transform.rotation);
            fractured.transform.localScale = _transform.localScale;
            fractured.Scatter(hitPosition);
        }

        if (_explosionPrefab != null)
        {
            float scale = Mathf.Max(0.1f, _transform.localScale.x);
            float lifetime = _explosionPrefab.TryGetComponent<SC_ExplosionFeedback>(out var prefabFeedback)
                ? prefabFeedback.DefaultLifetime
                : 4.5f;

            GameObject explosion = VfxPoolManager.Instance.SpawnTimed(
                $"AstExp_{_explosionPrefab.name}",
                _explosionPrefab,
                _transform.position,
                Quaternion.identity,
                lifetime);

            if (explosion != null)
            {
                if (explosion.TryGetComponent<SC_ExplosionFeedback>(out var feedback))
                {
                    feedback.Configure(scale, managedByPool: true);
                }
                else
                {
                    explosion.transform.localScale = Vector3.one * scale;
                }
            }
        }

        if (_explosionSound != null)
        {
            AudioPoolManager.Instance.PlayOneShot(_transform.position, _explosionSound, 1f, 1f, 0.08f, 0.08f);
        }

        Destroyed?.Invoke(this);
        AnyAsteroidDestroyed?.Invoke(this);
        Destroy(gameObject);
    }
}
