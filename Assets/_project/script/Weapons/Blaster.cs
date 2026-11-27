using Sirenix.OdinInspector;
using UnityEngine;

[RequireComponent(typeof(AudioSource))]
public class Blaster : MonoBehaviour
{
    [SerializeField] [Required] private Projectile _projectilePrefab;
    [SerializeField] private Projectile _weakProjectilePrefab;
    [SerializeField] private AudioClip _fireSound;
    [SerializeField] private Transform _muzzle;

    public float CapacitorChargePercentage => _maxCapacitor > 0f ? _capacitor / _maxCapacitor : 1f;
    public float CoolDownPercent => _coolDownTime > 0f ? Mathf.Clamp(_coolDown / _coolDownTime, 0f, 1f) : 0f;

    public float ProjectileSpeed
    {
        get
        {
            float mass = 1f;
            if (_projectilePrefab != null && _projectilePrefab.TryGetComponent<Rigidbody>(out var rb) && rb.mass > 0f)
            {
                mass = rb.mass;
            }
            return (_launchForce / mass) * Time.fixedDeltaTime;
        }
    }

    private float _capacitor, _maxCapacitor = 1000f, _costPerShot = 50f, _rechargeRate = 20f;
    private float _coolDownTime;
    private int _launchForce;
    private int _damage;
    private float _duration;
    private IWeaponControls _weaponInput;
    private float _coolDown;
    private Rigidbody _rigidBody;
    private AudioSource _audioSource;

    private bool CanFire
    {
        get
        {
            _coolDown -= Time.deltaTime;
            return _coolDown <= 0f;
        }
    }

    private void Awake()
    {
        _audioSource = SoundManager.Configure3DAudioSource(GetComponent<AudioSource>());
    }

    private void Update()
    {
        _capacitor = Mathf.Min(_maxCapacitor, _capacitor + (_rechargeRate * Time.deltaTime));
        if (_weaponInput == null) return;
        if (CanFire && _weaponInput.PrimaryFired)
        {
            FireProjectile();
        }
    }

    public void Init(
        IWeaponControls weaponInput,
        float coolDown,
        int launchForce,
        float duration,
        int damage,
        Rigidbody rigidBody = null,
        float maxCapacitor = 1000f,
        float costPerShot = 50f,
        float rechargeRate = 20f)
    {
        _weaponInput = weaponInput;
        _coolDownTime = coolDown;
        _launchForce = launchForce;
        _duration = duration;
        _damage = damage;
        _rigidBody = rigidBody;
        _capacitor = _maxCapacitor = maxCapacitor;
        _costPerShot = costPerShot;
        _rechargeRate = rechargeRate;
    }

    private void FireProjectile()
    {
        if (_fireSound != null && _audioSource != null)
        {
            _audioSource.PlayOneShot(_fireSound);
        }
        _coolDown = _coolDownTime;
        bool fullCharge = _capacitor >= _costPerShot;
        _capacitor = Mathf.Max(_capacitor - _costPerShot, 0f);
        Projectile prefab = (fullCharge || _weakProjectilePrefab == null) ? _projectilePrefab : _weakProjectilePrefab;
        if (prefab == null) return;
        Projectile projectile = Instantiate(prefab, _muzzle.position, transform.rotation);
        projectile.gameObject.SetActive(false);
        Vector3 velocity = _rigidBody != null ? _rigidBody.linearVelocity : Vector3.zero;
        Vector3 angularVelocity = _rigidBody != null ? _rigidBody.angularVelocity : Vector3.zero;
        int shotDamage = fullCharge ? _damage : Mathf.Max(1, (int)(_damage * 0.1f));
        projectile.Init(_launchForce, shotDamage, _duration, velocity, angularVelocity);
        projectile.gameObject.SetActive(true);
    }
}