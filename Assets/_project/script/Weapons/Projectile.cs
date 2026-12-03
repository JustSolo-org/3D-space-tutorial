using System;
using UnityEngine;

[RequireComponent(typeof(Rigidbody), typeof(AudioSource))]
public class Projectile : MonoBehaviour
{
    public const float ReferenceFixedDelta = 0.02f;

    public static event Action<bool> PlayerHitTarget;

    [SerializeField] private Detonator _hitEffect;
    [SerializeField] private AudioClip _impactSound;

    private float _launchForce = 10000f;
    private int _damage = 100;
    private float _range = 2f;
    private Rigidbody _rigidbody;
    private Collider _collider;
    private TrailRenderer _trailRenderer;
    private AudioSource _audioSource;
    private float _duration;
    private Vector3 _initialVelocity;
    private GameObject _ownerRoot;
    private Collider[] _ownerColliders;
    private bool _isPlayerShot;
    private bool _isTracer;
    private Vector3 _baseScale;
    private float _baseTrailWidth = 1f;

    private static int _playerLayer = -1;
    private static int _playerShieldLayer = -1;
    private static int _playerProjectileLayer = -1;
    private static int _enemyLayer = -1;
    private static int _enemyShieldLayer = -1;
    private static int _enemyProjectileLayer = -1;

    private bool OutOfFuel
    {
        get
        {
            _duration -= Time.deltaTime;
            return _duration <= 0f;
        }
    }

    private void Awake()
    {
        _rigidbody = GetComponent<Rigidbody>();
        _collider = GetComponent<Collider>();
        _trailRenderer = GetComponent<TrailRenderer>();
        _audioSource = SoundManager.Configure3DAudioSource(GetComponent<AudioSource>());
        _baseScale = transform.localScale;
        if (_trailRenderer != null)
        {
            _baseTrailWidth = _trailRenderer.widthMultiplier;
        }

        if (_playerLayer == -1)
        {
            _playerLayer = LayerMask.NameToLayer("Player");
            _playerShieldLayer = LayerMask.NameToLayer("PlayerShield");
            _playerProjectileLayer = LayerMask.NameToLayer("Playerprojectile");
            _enemyLayer = LayerMask.NameToLayer("Enemy");
            _enemyShieldLayer = LayerMask.NameToLayer("EnemyShield");
            _enemyProjectileLayer = LayerMask.NameToLayer("EnemyProjectile");
        }
    }

    public static float CalculateSpeed(float launchForce, float mass)
    {
        float safeMass = mass > 0f ? mass : 1f;
        return (launchForce / safeMass) * ReferenceFixedDelta;
    }

    public void Init(
        int launchForce,
        int damage,
        float range,
        Vector3 velocity = default,
        Vector3 angularVelocity = default,
        GameObject ownerRoot = null,
        bool isPlayerShot = false,
        bool isTracer = false,
        Collider[] ownerColliders = null)
    {
        _launchForce = launchForce;
        _damage = damage;
        _range = range;
        _initialVelocity = velocity;
        _ownerRoot = ownerRoot;
        _isPlayerShot = isPlayerShot;
        _isTracer = isTracer;
        _ownerColliders = ownerColliders;
    }

    private void OnEnable()
    {
        if (_rigidbody == null) _rigidbody = GetComponent<Rigidbody>();
        if (_collider == null) _collider = GetComponent<Collider>();

        IgnoreOwnerCollisions(true);

        if (_trailRenderer != null)
        {
            _trailRenderer.Clear();
            _trailRenderer.widthMultiplier = _isTracer ? _baseTrailWidth * 1.45f : _baseTrailWidth;
        }

        transform.localScale = _isTracer
            ? new Vector3(_baseScale.x * 1.3f, _baseScale.y * 1.3f, _baseScale.z * 1.45f)
            : _baseScale;

        _rigidbody.linearVelocity = _initialVelocity;
        // Keep bolts non-spinning so sharp ship turns never cause capsule tumbling or cockpit clipping.
        _rigidbody.angularVelocity = Vector3.zero;

        float mass = _rigidbody.mass > 0f ? _rigidbody.mass : 1f;
        float muzzleSpeed = CalculateSpeed(_launchForce, mass);
        _rigidbody.AddForce(transform.forward * (muzzleSpeed * mass), ForceMode.Impulse);

        _duration = _range;
    }

    private void OnDisable()
    {
        IgnoreOwnerCollisions(false);
        if (_trailRenderer != null)
        {
            _trailRenderer.Clear();
            _trailRenderer.widthMultiplier = _baseTrailWidth;
        }
        transform.localScale = _baseScale;

        if (_rigidbody != null)
        {
            _rigidbody.linearVelocity = Vector3.zero;
            _rigidbody.angularVelocity = Vector3.zero;
        }
    }

    private void IgnoreOwnerCollisions(bool ignore)
    {
        if (_collider == null || _ownerColliders == null) return;
        for (int i = 0; i < _ownerColliders.Length; i++)
        {
            Collider ownerCol = _ownerColliders[i];
            if (ownerCol != null && ownerCol != _collider)
            {
                Physics.IgnoreCollision(_collider, ownerCol, ignore);
            }
        }
    }

    private void Update()
    {
        if (OutOfFuel) Destroy(gameObject);
    }

    private void OnCollisionEnter(Collision collision)
    {
        if (_ownerRoot != null && collision.transform.IsChildOf(_ownerRoot.transform))
        {
            if (collision.contacts.Length > 0)
            {
                Physics.IgnoreCollision(collision.collider, collision.contacts[0].thisCollider, true);
            }
            return;
        }

        int layer = collision.gameObject.layer;
        if (gameObject.layer == _playerProjectileLayer && (layer == _playerLayer || layer == _playerShieldLayer))
        {
            if (collision.contacts.Length > 0)
            {
                Physics.IgnoreCollision(collision.collider, collision.contacts[0].thisCollider, true);
            }
            return;
        }

        if (gameObject.layer == _enemyProjectileLayer && (layer == _enemyLayer || layer == _enemyShieldLayer))
        {
            if (collision.contacts.Length > 0)
            {
                Physics.IgnoreCollision(collision.collider, collision.contacts[0].thisCollider, true);
            }
            return;
        }

        if (_impactSound != null && _audioSource != null && _audioSource.isActiveAndEnabled)
        {
            AudioSource.PlayClipAtPoint(_impactSound, transform.position);
        }

        IDamageable damageable = collision.collider.GetComponentInParent<IDamageable>();
        if (damageable == null)
        {
            damageable = collision.collider.GetComponent<IDamageable>();
        }
        if (damageable != null)
        {
            Vector3 hitPosition = collision.contacts.Length > 0 ? collision.GetContact(0).point : transform.position;
            bool isAsteroid = damageable is Asteroid;
            DamageHandler rootHealth = null;
            if (!isAsteroid && _isPlayerShot)
            {
                Transform targetRoot = (damageable as Component)?.transform.root;
                if (targetRoot != null)
                {
                    rootHealth = targetRoot.GetComponent<DamageHandler>();
                }
            }

            damageable.TakeDamage(_damage, hitPosition);

            if (_isPlayerShot)
            {
                bool destroyed = isAsteroid || (rootHealth != null && rootHealth.Health <= 0);
                PlayerHitTarget?.Invoke(destroyed);
            }
        }

        if (_hitEffect != null)
        {
            Instantiate(_hitEffect, transform.position, Quaternion.identity);
        }

        Destroy(gameObject);
    }
}