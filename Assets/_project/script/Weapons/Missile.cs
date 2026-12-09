using System;
using UnityEngine;

[RequireComponent(typeof(AudioSource))]
public class Missile : MonoBehaviour
{
    public static event Action<bool> PlayerHitTarget;

    [SerializeField] private float _speed = 150f, _rotateSpeed = 150f, _range = 10f, _armingTime = 0.5f;
    [SerializeField] private float _terminalPursuitDistance = 25f;
    [SerializeField] private int _damage = 1000;
    [SerializeField] private GameObject _explosionPrefab;
    [SerializeField] private AudioClip _impactSound;

    private Transform _transform, _target;
    private Rigidbody _rigidbody, _targetRigidbody;
    private float _duration, _armDelay;
    private Collider _collider;
    private TrailRenderer _trailRenderer;
    private AudioSource _audioSource;
    private GameObject _ownerRoot;
    private Collider[] _ownerColliders;
    private bool _isPlayerMissile;

    private static int _playerLayer = -1;
    private static int _playerShieldLayer = -1;
    private static int _enemyLayer = -1;
    private static int _enemyShieldLayer = -1;

    private bool OutOfFuel
    {
        get
        {
            _duration -= Time.deltaTime;
            return _duration <= 0f;
        }
    }

    private bool Armed
    {
        get
        {
            _armDelay -= Time.deltaTime;
            return _armDelay <= 0f;
        }
    }

    private void Awake()
    {
        _transform = transform;
        _collider = GetComponent<Collider>();
        _rigidbody = GetComponent<Rigidbody>();
        _trailRenderer = GetComponent<TrailRenderer>();
        _audioSource = SoundManager.Configure3DAudioSource(GetComponent<AudioSource>());

        if (_playerLayer == -1)
        {
            _playerLayer = LayerMask.NameToLayer("Player");
            _playerShieldLayer = LayerMask.NameToLayer("PlayerShield");
            _enemyLayer = LayerMask.NameToLayer("Enemy");
            _enemyShieldLayer = LayerMask.NameToLayer("EnemyShield");
        }
    }

    public void Init(Transform target, GameObject ownerRoot = null, Collider[] ownerColliders = null, bool isPlayerMissile = false)
    {
        _target = target;
        _targetRigidbody = _target != null ? _target.GetComponent<Rigidbody>() : null;
        _ownerRoot = ownerRoot;
        _ownerColliders = ownerColliders;
        _isPlayerMissile = isPlayerMissile;
    }

    private void OnEnable()
    {
        _duration = _range;
        _armDelay = _armingTime;
        if (_collider != null) _collider.enabled = false;
        IgnoreOwnerCollisions(true);
        if (_trailRenderer != null) _trailRenderer.Clear();
    }

    private void OnDisable()
    {
        IgnoreOwnerCollisions(false);
        if (_trailRenderer != null) _trailRenderer.Clear();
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
        if (OutOfFuel)
        {
            DestroyMissile();
            return;
        }

        if (_collider != null && !_collider.enabled && Armed)
        {
            _collider.enabled = true;
        }
    }

    private void FixedUpdate()
    {
        if (_target != null && _target.gameObject.activeInHierarchy)
        {
            Vector3 aimPoint = _target.position;
            float distance = Vector3.Distance(_transform.position, aimPoint);

            if (_targetRigidbody != null && distance > _terminalPursuitDistance &&
                TargetIndicator.TryCalculateInterceptPosition(
                    _transform.position,
                    Vector3.zero,
                    _target.position,
                    _targetRigidbody.linearVelocity,
                    _speed,
                    out Vector3 interceptPosition))
            {
                aimPoint = interceptPosition;
            }

            Vector3 direction = aimPoint - _transform.position;
            if (direction.sqrMagnitude > 0.001f)
            {
                Quaternion rotation = Quaternion.LookRotation(direction);
                _rigidbody.MoveRotation(Quaternion.RotateTowards(_transform.rotation, rotation, _rotateSpeed * Time.fixedDeltaTime));
            }
        }

        _rigidbody.linearVelocity = _transform.forward * _speed;
    }

    private void OnCollisionEnter(Collision other)
    {
        if (_ownerRoot != null && other.transform.IsChildOf(_ownerRoot.transform))
        {
            if (other.contacts.Length > 0)
            {
                Physics.IgnoreCollision(other.collider, other.contacts[0].thisCollider, true);
            }
            return;
        }

        int layer = other.gameObject.layer;
        if (_isPlayerMissile && (layer == _playerLayer || layer == _playerShieldLayer))
        {
            if (other.contacts.Length > 0)
            {
                Physics.IgnoreCollision(other.collider, other.contacts[0].thisCollider, true);
            }
            return;
        }
        if (!_isPlayerMissile && _ownerRoot != null && (layer == _enemyLayer || layer == _enemyShieldLayer))
        {
            if (other.contacts.Length > 0)
            {
                Physics.IgnoreCollision(other.collider, other.contacts[0].thisCollider, true);
            }
            return;
        }

        if (_impactSound != null)
        {
            AudioSource.PlayClipAtPoint(_impactSound, _transform.position);
        }

        IDamageable damageable = other.collider.GetComponentInParent<IDamageable>();
        if (damageable == null)
        {
            damageable = other.collider.GetComponent<IDamageable>();
        }

        if (damageable != null)
        {
            Vector3 hitPoint = other.contacts.Length > 0 ? other.GetContact(0).point : _transform.position;
            bool isAsteroid = damageable is Asteroid;
            DamageHandler rootHealth = null;
            if (!isAsteroid && _isPlayerMissile)
            {
                Transform targetRoot = (damageable as Component)?.transform.root;
                if (targetRoot != null)
                {
                    rootHealth = targetRoot.GetComponent<DamageHandler>();
                }
            }

            damageable.TakeDamage(_damage, hitPoint);

            if (_isPlayerMissile)
            {
                bool destroyed = isAsteroid || (rootHealth != null && rootHealth.Health <= 0);
                PlayerHitTarget?.Invoke(destroyed);
            }
        }

        DestroyMissile();
    }

    private void DestroyMissile()
    {
        if (_explosionPrefab != null)
        {
            Instantiate(_explosionPrefab, _transform.position, Quaternion.identity);
        }
        Destroy(gameObject);
    }
}