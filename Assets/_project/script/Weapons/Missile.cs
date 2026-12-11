using System;
using System.Collections.Generic;
using UnityEngine;

[RequireComponent(typeof(AudioSource))]
public class Missile : MonoBehaviour
{
    public static event Action<bool> PlayerHitTarget;
    public static readonly List<Missile> ActiveMissiles = new List<Missile>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStaticState()
    {
        PlayerHitTarget = null;
        ActiveMissiles.Clear();
    }

    [Header("Flight & Guidance")]
    [SerializeField] private float _speed = 150f;
    [SerializeField] private float _rotateSpeed = 150f;
    [SerializeField] private float _range = 10f;
    [SerializeField] private float _armingTime = 0.5f;
    [SerializeField] private float _ejectDuration = 0.18f;
    [SerializeField] private float _ejectSpeed = 24f;
    [SerializeField] private float _ejectDownSpeed = 8f;
    [SerializeField] private float _terminalPursuitDistance = 25f;
    [SerializeField] private int _damage = 1000;

    [Header("VFX & Audio")]
    [SerializeField] private GameObject _explosionPrefab;
    [SerializeField] private GameObject _plumeVfxOverride;
    [SerializeField] private AudioClip _impactSound;

    public Transform Target => _target;
    public bool IsPlayerMissile => _isPlayerMissile;

    private Transform _transform, _target;
    private Rigidbody _rigidbody, _targetRigidbody;
    private float _duration, _armDelay, _ejectTimer;
    private Collider _collider;
    private TrailRenderer _trailRenderer;
    private AudioSource _audioSource;
    private GameObject _ownerRoot;
    private Collider[] _ownerColliders;
    private bool _isPlayerMissile;
    private bool _motorIgnited;
    private ShipVisualProfile _visualProfile;
    private GameObject _activePlumeInstance;
    private SC_DetachableTrail _detachableTrail;
    private AudioSource _thrustLoopSource;
    private Light _thrustLight;
    private SC_CameraJuice _cameraJuice;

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

    public void Init(Transform target, GameObject ownerRoot = null, Collider[] ownerColliders = null, bool isPlayerMissile = false, ShipVisualProfile visualProfile = null)
    {
        _target = target;
        _targetRigidbody = _target != null ? _target.GetComponent<Rigidbody>() : null;
        _ownerRoot = ownerRoot;
        _ownerColliders = ownerColliders;
        _isPlayerMissile = isPlayerMissile;
        IgnoreOwnerCollisions(true);
        _visualProfile = visualProfile;
        if (_visualProfile == null && _ownerRoot != null && _ownerRoot.TryGetComponent<ShipControl>(out var sc))
        {
            _visualProfile = sc.VisualProfile;
        }
        _cameraJuice = FindAnyObjectByType<SC_CameraJuice>();
    }

    private void OnEnable()
    {
        if (!ActiveMissiles.Contains(this)) ActiveMissiles.Add(this);
        _duration = _range;
        _armDelay = _armingTime;
        _ejectTimer = _ejectDuration;
        _motorIgnited = false;

        if (_collider != null) _collider.enabled = false;
        IgnoreOwnerCollisions(true);
        if (_trailRenderer != null)
        {
            _trailRenderer.Clear();
            _trailRenderer.emitting = false;
        }

        // Play cold-gas rack eject SFX
        if (_visualProfile != null && _visualProfile.missileEjectSFX != null)
        {
            AudioPoolManager.Instance.PlayOneShot(_transform.position, _visualProfile.missileEjectSFX, 0.75f, 1f, 0.05f, 0.05f);
        }
    }

    private void OnDisable()
    {
        ActiveMissiles.Remove(this);
        IgnoreOwnerCollisions(false);
        if (_trailRenderer != null) _trailRenderer.Clear();
        CleanupThrustEffects();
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
            DestroyMissile();
            return;
        }

        if (!_motorIgnited)
        {
            _ejectTimer -= Time.deltaTime;
            if (_ejectTimer <= 0f)
            {
                IgniteMotor();
            }
        }

        if (_thrustLight != null)
        {
            _thrustLight.transform.position = _transform.position - (_transform.forward * 1.2f);
        }

        if (_collider != null && !_collider.enabled && Armed)
        {
            _collider.enabled = true;
        }
    }

    private void IgniteMotor()
    {
        _motorIgnited = true;

        if (_trailRenderer != null) _trailRenderer.emitting = true;

        GameObject plumePrefab = _plumeVfxOverride != null
            ? _plumeVfxOverride
            : (_visualProfile != null ? _visualProfile.missilePlumeVFX : null);

        if (plumePrefab != null)
        {
            _activePlumeInstance = Instantiate(plumePrefab, _transform);
            _activePlumeInstance.transform.localPosition = new Vector3(0f, 0f, -0.8f);
            _activePlumeInstance.transform.localRotation = Quaternion.identity;
            _detachableTrail = _activePlumeInstance.GetComponent<SC_DetachableTrail>();
        }

        if (_visualProfile != null)
        {
            if (_visualProfile.missileIgnitionSFX != null)
            {
                AudioPoolManager.Instance.PlayOneShot(_transform.position, _visualProfile.missileIgnitionSFX, 0.9f, 1f, 0.05f, 0.05f);
            }
            if (_visualProfile.missileThrustLoopSFX != null)
            {
                _thrustLoopSource = AudioPoolManager.Instance.PlayLoop(_transform.position, _visualProfile.missileThrustLoopSFX, 0.7f, 1.05f);
                if (_thrustLoopSource != null) _thrustLoopSource.transform.SetParent(_transform, false);
            }
        }

        Color plumeCol = _visualProfile != null ? _visualProfile.missileColor : new Color(1f, 0.5f, 0.15f, 1f);
        _thrustLight = DynamicCombatLighting.Instance.MissileThrust(_transform.position, plumeCol, 6f, 16f);

        if (_isPlayerMissile && _cameraJuice != null)
        {
            _cameraJuice.TriggerMissileLaunchImpulse(-_transform.forward);
        }
    }

    private void FixedUpdate()
    {
        if (!_motorIgnited)
        {
            Vector3 ownerVel = (_ownerRoot != null && _ownerRoot.TryGetComponent<Rigidbody>(out var orb)) ? orb.linearVelocity : Vector3.zero;
            _rigidbody.linearVelocity = ownerVel + (_transform.forward * _ejectSpeed) - (_transform.up * _ejectDownSpeed);
            return;
        }

        if (_target != null && _target.gameObject.activeInHierarchy)
        {
            Vector3 aimPoint = _target.position;
            float distance = Vector3.Distance(_transform.position, aimPoint);

            if (_targetRigidbody != null && distance > _terminalPursuitDistance &&
                TargetIndicator.TryCalculateInterceptPosition(
                    _transform.position,
                    _rigidbody.linearVelocity,  // FIX: Use actual missile velocity, not zero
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
                Transform targetRoot = EntityRootUtility.ResolveEntityRoot((damageable as Component)?.transform);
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
        Vector3 pos = _transform.position;

        if (_detachableTrail != null)
        {
            _detachableTrail.DetachAndFade();
            _detachableTrail = null;
            _activePlumeInstance = null;
        }

        CleanupThrustEffects();

        // Layered explosion audio
        bool playedLayered = false;
        if (_visualProfile != null)
        {
            if (_visualProfile.missileExplosionSub != null)
            {
                AudioPoolManager.Instance.PlayOneShot(pos, _visualProfile.missileExplosionSub, 1f, 1f, 0.04f, 0.04f);
                playedLayered = true;
            }
            if (_visualProfile.missileExplosionBody != null)
            {
                AudioPoolManager.Instance.PlayOneShot(pos, _visualProfile.missileExplosionBody, 0.9f, 1f, 0.06f, 0.06f);
                playedLayered = true;
            }
            if (_visualProfile.missileExplosionCrackle != null)
            {
                AudioPoolManager.Instance.PlayOneShot(pos, _visualProfile.missileExplosionCrackle, 0.75f, 1f, 0.08f, 0.08f);
            }
        }
        if (!playedLayered && _impactSound != null)
        {
            AudioPoolManager.Instance.PlayOneShot(pos, _impactSound, 1f, 1f, 0.05f, 0.05f);
        }

        // Explosion VFX + HDR flash + impulse
        GameObject expPrefab = (_visualProfile != null && _visualProfile.missileExplosionVFX != null)
            ? _visualProfile.missileExplosionVFX
            : _explosionPrefab;

        if (expPrefab != null)
        {
            VfxPoolManager.Instance.SpawnTimed($"MissileExp_{expPrefab.name}", expPrefab, pos, Quaternion.identity, 4.5f);
        }

        DynamicCombatLighting.Instance.Explosion(pos, new Color(1f, 0.6f, 0.25f, 1f), 1.6f, 1.5f);
        if (_cameraJuice != null)
        {
            _cameraJuice.TriggerExplosionImpulse(pos, 180f);
        }

        Destroy(gameObject);
    }

    private void CleanupThrustEffects()
    {
        if (_thrustLoopSource != null)
        {
            if (AudioPoolManager.HasInstance)
            {
                AudioPoolManager.Instance.StopLoop(_thrustLoopSource, 0.15f);
            }
            _thrustLoopSource = null;
        }

        if (_thrustLight != null)
        {
            if (DynamicCombatLighting.HasInstance)
            {
                DynamicCombatLighting.Instance.ReturnLight(_thrustLight);
            }
            _thrustLight = null;
        }
    }
}
