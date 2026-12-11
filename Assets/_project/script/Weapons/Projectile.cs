using System;
using UnityEngine;

[RequireComponent(typeof(Rigidbody), typeof(AudioSource))]
public class Projectile : MonoBehaviour
{
    public const float ReferenceFixedDelta = 0.02f;

    public static event Action<bool> PlayerHitTarget;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStaticState()
    {
        PlayerHitTarget = null;
    }

    [SerializeField] private GameObject _hitEffect;
    [SerializeField] private GameObject _shieldImpactVfxOverride;
    [SerializeField] private GameObject _hullImpactVfxOverride;
    [SerializeField] private AudioClip _impactSound;
    [SerializeField] private AudioClip _shieldImpactSoundOverride;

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
    private string _poolKey;
    private ShipVisualProfile _visualProfile;
    private bool _initialized;
    private bool _launched;
    private bool _returned;
    private Vector3 _lastSweepPos;
    private bool _hasSweepPos;
    private readonly RaycastHit[] _sweepHits = new RaycastHit[16];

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
        if (_collider != null)
        {
            // Keep blaster bolts non-kinetic so impacts never push or spin ships.
            _collider.isTrigger = true;
        }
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
        // Impulse applies force * dt, so velocity = (force/mass) * dt
        // Since Launch uses ForceMode.Impulse with launchForce * mass, velocity = launchForce * dt
        return launchForce * ReferenceFixedDelta;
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
        Collider[] ownerColliders = null,
        string poolKey = null,
        ShipVisualProfile visualProfile = null)
    {
        _launchForce = launchForce;
        _damage = damage;
        _range = range;
        _initialVelocity = velocity;
        _ownerRoot = ownerRoot;
        _isPlayerShot = isPlayerShot;
        _isTracer = isTracer;
        _ownerColliders = ownerColliders;
        _poolKey = poolKey;
        _visualProfile = visualProfile;
        _initialized = true;
        _returned = false;

        if (gameObject.activeInHierarchy && !_launched)
        {
            Launch();
        }
    }

    private void OnEnable()
    {
        _returned = false;
        _launched = false;
        if (_rigidbody == null) _rigidbody = GetComponent<Rigidbody>();
        if (_collider == null) _collider = GetComponent<Collider>();

        if (_initialized)
        {
            Launch();
        }
    }

    private void Launch()
    {
        _launched = true;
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
        _rigidbody.angularVelocity = Vector3.zero;

        float mass = _rigidbody.mass > 0f ? _rigidbody.mass : 1f;
        float muzzleSpeed = CalculateSpeed(_launchForce, mass);
        _rigidbody.AddForce(transform.forward * (muzzleSpeed * mass), ForceMode.Impulse);

        _duration = _range;
        _lastSweepPos = transform.position;
        _hasSweepPos = true;
    }

    private void OnDisable()
    {
        IgnoreOwnerCollisions(false);
        _hasSweepPos = false;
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
        _initialized = false;
        _launched = false;
    }

    private void IgnoreOwnerCollisions(bool ignore)
    {
        if (_collider == null || _ownerColliders == null || !_collider.gameObject.scene.IsValid()) return;
        for (int i = 0; i < _ownerColliders.Length; i++)
        {
            Collider ownerCol = _ownerColliders[i];
            if (ownerCol != null && ownerCol != _collider && ownerCol.gameObject.scene.IsValid())
            {
                Physics.IgnoreCollision(_collider, ownerCol, ignore);
            }
        }
    }

    private void Update()
    {
        if (OutOfFuel)
        {
            RecycleOrDestroy();
        }
    }

    private void FixedUpdate()
    {
        if (_returned || !_launched || !_hasSweepPos) return;

        Vector3 currentPos = transform.position;
        Vector3 delta = currentPos - _lastSweepPos;
        float distance = delta.magnitude;
        if (distance > 0.01f)
        {
            int hitCount = Physics.RaycastNonAlloc(
                _lastSweepPos,
                delta / distance,
                _sweepHits,
                distance,
                Physics.DefaultRaycastLayers,
                QueryTriggerInteraction.Collide);

            if (hitCount > 0)
            {
                int nearestIndex = -1;
                float nearestDist = float.MaxValue;
                for (int i = 0; i < hitCount; i++)
                {
                    Collider hitCollider = _sweepHits[i].collider;
                    if (hitCollider == null || hitCollider == _collider || ShouldIgnoreCollider(hitCollider))
                    {
                        continue;
                    }
                    if (_sweepHits[i].distance < nearestDist)
                    {
                        nearestDist = _sweepHits[i].distance;
                        nearestIndex = i;
                    }
                }

                if (nearestIndex >= 0)
                {
                    RaycastHit hit = _sweepHits[nearestIndex];
                    Vector3 normal = hit.normal.sqrMagnitude > 0.001f ? hit.normal : -transform.forward;
                    HandleColliderHit(hit.collider, hit.point, normal);
                    return;
                }
            }
        }

        _lastSweepPos = currentPos;
    }

    private void OnTriggerEnter(Collider other)
    {
        if (_returned || other == null || ShouldIgnoreCollider(other)) return;

        Vector3 hitPos = other.ClosestPoint(transform.position);
        Vector3 hitNormal = -transform.forward;
        HandleColliderHit(other, hitPos, hitNormal);
    }

    private void OnCollisionEnter(Collision collision)
    {
        if (_returned || collision == null || collision.collider == null) return;
        if (ShouldIgnoreCollider(collision.collider))
        {
            if (collision.contacts.Length > 0)
            {
                Physics.IgnoreCollision(collision.collider, collision.contacts[0].thisCollider, true);
            }
            return;
        }

        Vector3 hitPosition = collision.contacts.Length > 0 ? collision.GetContact(0).point : transform.position;
        Vector3 hitNormal = collision.contacts.Length > 0 ? collision.GetContact(0).normal : -transform.forward;
        if (hitNormal.sqrMagnitude < 0.001f) hitNormal = -transform.forward;

        HandleColliderHit(collision.collider, hitPosition, hitNormal);
    }

    private bool ShouldIgnoreCollider(Collider other)
    {
        if (other == null || !other.enabled) return true;
        if (_ownerRoot != null && other.transform.IsChildOf(_ownerRoot.transform)) return true;

        int layer = other.gameObject.layer;
        if (layer == _playerProjectileLayer || layer == _enemyProjectileLayer) return true;
        if (gameObject.layer == _playerProjectileLayer && (layer == _playerLayer || layer == _playerShieldLayer)) return true;
        if (gameObject.layer == _enemyProjectileLayer && (layer == _enemyLayer || layer == _enemyShieldLayer)) return true;
        return false;
    }

    private void HandleColliderHit(Collider other, Vector3 hitPosition, Vector3 hitNormal)
    {
        if (_returned || other == null) return;
        if (hitNormal.sqrMagnitude < 0.001f) hitNormal = -transform.forward;

        int layer = other.gameObject.layer;
        Shield hitShield = other.GetComponentInParent<Shield>();
        bool isShieldHit = hitShield != null || layer == _playerShieldLayer || layer == _enemyShieldLayer;

        IDamageable damageable = other.GetComponentInParent<IDamageable>();
        if (damageable == null)
        {
            damageable = other.GetComponent<IDamageable>();
        }

        if (damageable != null)
        {
            bool isAsteroid = damageable is Asteroid;
            DamageHandler rootHealth = null;
            if (!isAsteroid && _isPlayerShot)
            {
                Transform targetRoot = EntityRootUtility.ResolveEntityRoot((damageable as Component)?.transform);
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

        SpawnImpactFeedback(hitPosition, hitNormal, isShieldHit);
        RecycleOrDestroy();
    }

    private void SpawnImpactFeedback(Vector3 hitPosition, Vector3 hitNormal, bool isShieldHit)
    {
        Quaternion rot = Quaternion.LookRotation(hitNormal);

        if (isShieldHit)
        {
            GameObject shieldVfx = _shieldImpactVfxOverride != null
                ? _shieldImpactVfxOverride
                : (_visualProfile != null ? _visualProfile.blasterImpactShieldVFX : null);
            if (shieldVfx != null)
            {
                VfxPoolManager.Instance.SpawnTimed($"ImpShield_{shieldVfx.name}", shieldVfx, hitPosition, rot, 1.0f);
            }
            if (_shieldImpactSoundOverride != null)
            {
                AudioPoolManager.Instance.PlayOneShot(hitPosition, _shieldImpactSoundOverride, 0.75f, 1f, 0.08f, 0.08f);
            }
            DynamicCombatLighting.Instance.ScheduleLight(hitPosition, new Color(0.2f, 0.9f, 1f, 1f), 6f, 14f, 0.12f,
                AnimationCurve.EaseInOut(0f, 1f, 1f, 0f));
        }
        else
        {
            GameObject hullVfx = _hullImpactVfxOverride != null
                ? _hullImpactVfxOverride
                : (_visualProfile != null ? _visualProfile.blasterImpactHullVFX : null);

            if (hullVfx != null)
            {
                VfxPoolManager.Instance.SpawnTimed($"ImpHull_{hullVfx.name}", hullVfx, hitPosition, rot, 1.2f);
            }
            else if (_hitEffect != null)
            {
                VfxPoolManager.Instance.SpawnTimed($"ImpHit_{_hitEffect.name}", _hitEffect, hitPosition, Quaternion.identity, 2f);
            }

            if (_impactSound != null)
            {
                AudioPoolManager.Instance.PlayOneShot(hitPosition, _impactSound, 0.75f, 1f, 0.08f, 0.08f);
            }

            DynamicCombatLighting.Instance.ScheduleLight(hitPosition, new Color(1f, 0.55f, 0.15f, 1f), 7f, 14f, 0.14f,
                AnimationCurve.EaseInOut(0f, 1f, 1f, 0f));
        }
    }

    private void RecycleOrDestroy()
    {
        if (_returned) return;
        _returned = true;

        if (!string.IsNullOrEmpty(_poolKey))
        {
            VfxPoolManager.Instance.Return(_poolKey, gameObject);
        }
        else
        {
            Destroy(gameObject);
        }
    }
}
