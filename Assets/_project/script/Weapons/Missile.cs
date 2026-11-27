using UnityEngine;

[RequireComponent(typeof(AudioSource))]
public class Missile : MonoBehaviour
{
    [SerializeField] private float _speed = 150f, _rotateSpeed = 150f, _range = 10f, _armingTime = 0.5f;
    [SerializeField] private int _damage = 1000;
    [SerializeField] private GameObject _explosionPrefab;
    [SerializeField] private AudioClip _impactSound;

    private Transform _transform, _target;
    private Rigidbody _rigidbody;
    private float _duration, _armDelay;
    private Collider _collider;
    private AudioSource _audioSource;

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
        _audioSource = SoundManager.Configure3DAudioSource(GetComponent<AudioSource>());
    }

    public void Init(Transform target)
    {
        _target = target;
    }

    private void OnEnable()
    {
        _duration = _range;
        _armDelay = _armingTime;
        if (_collider != null) _collider.enabled = false;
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
            Vector3 direction = _target.position - _transform.position;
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
            damageable.TakeDamage(_damage, hitPoint);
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