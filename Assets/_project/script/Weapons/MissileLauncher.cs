using UnityEngine;
using UnityEngine.Events;

[RequireComponent(typeof(AudioSource))]
public class MissileLauncher : MonoBehaviour
{
    [SerializeField] private GameObject _missilePrefab;
    [SerializeField] private int _missiles = 4, _reloads = 2;
    [SerializeField] private float _coolDown = 2f, _reloadTime = 10f;
    [SerializeField] private AudioClip _launchSound;
    [SerializeField] private bool _requireLockToFire = true;

    public int MissileCapacity => _missiles;
    public int Missiles => _missilesRemaining;
    public float ReloadPercent => _reloadTime > 0f ? 1f - (_reloadDelay / _reloadTime) : 1f;
    public int Reloads => _reloadsRemaining;
    public bool Reloading => _missilesRemaining < 1 && _reloadsRemaining > 0 && _reloadDelay > 0f;
    public float SeekerLockProgress => _radarScreen != null ? _radarScreen.LockProgress : 0f;
    public bool IsSeekerLocked => _radarScreen != null && _radarScreen.IsLocked;

    public UnityEvent MissileFired = new UnityEvent();
    public UnityEvent MissilesReloaded = new UnityEvent();

    private Transform _transform, _target, _ownerRoot;
    private Collider[] _ownerColliders;
    private RadarScreen _radarScreen;
    private bool _isPlayerWeapon;
    private int _missilesRemaining, _reloadsRemaining;
    private float _fireDelay, _reloadDelay;
    private AudioSource _audioSource;
    private IWeaponControls _weaponInput;

    private bool CanFire
    {
        get
        {
            if (_missilesRemaining < 1) return false;
            _fireDelay -= Time.deltaTime;
            return _fireDelay <= 0f;
        }
    }

    private bool CanReload
    {
        get
        {
            if (_missilesRemaining > 0 || _reloadsRemaining < 1) return false;
            _reloadDelay -= Time.deltaTime;
            return _reloadDelay <= 0f;
        }
    }

    private void Awake()
    {
        _transform = transform;
        _radarScreen = FindAnyObjectByType<RadarScreen>();
        _audioSource = SoundManager.Configure3DAudioSource(GetComponent<AudioSource>());
        _missilesRemaining = _missiles;
        _reloadsRemaining = _reloads;
    }

    private void OnEnable()
    {
        _missilesRemaining = _missiles;
        _reloadsRemaining = _reloads;
        _fireDelay = 0f;
        _reloadDelay = _reloadTime;
    }

    private void Update()
    {
        if (CanReload)
        {
            ReloadMissiles();
        }

        if (CanFire && _weaponInput is { SecondaryFired: true })
        {
            FireMissile();
        }
    }

    private void FireMissile()
    {
        if (_missilePrefab == null) return;

        Transform target = _target;
        if (target == null && _radarScreen != null)
        {
            target = _radarScreen.LockedOnTarget;
            if (_requireLockToFire && target == null)
            {
                _fireDelay = 0.2f;
                return;
            }
        }

        if (_launchSound != null && _audioSource != null)
        {
            _audioSource.PlayOneShot(_launchSound);
        }

        GameObject missileObj = Instantiate(_missilePrefab, _transform.position, _transform.rotation);
        Missile missile = missileObj.GetComponent<Missile>();
        if (missile != null)
        {
            GameObject ownerGo = _ownerRoot != null ? _ownerRoot.gameObject : transform.root.gameObject;
            missile.Init(target, ownerGo, _ownerColliders, _isPlayerWeapon);
        }

        missileObj.SetActive(true);
        _missilesRemaining--;
        _fireDelay = _coolDown;
        MissileFired?.Invoke();
    }

    private void ReloadMissiles()
    {
        _reloadsRemaining--;
        _missilesRemaining = _missiles;
        _reloadDelay = _reloadTime;
        _fireDelay = 0f;
        MissilesReloaded?.Invoke();
    }

    public void Init(IWeaponControls weaponInput, Transform ownerRoot = null)
    {
        _weaponInput = weaponInput;
        _ownerRoot = ownerRoot != null ? ownerRoot : transform.root;
        _isPlayerWeapon = _ownerRoot != null && _ownerRoot.CompareTag("Player");
        _ownerColliders = _ownerRoot != null ? _ownerRoot.GetComponentsInChildren<Collider>(true) : null;
        if (_isPlayerWeapon && _ownerRoot != null)
        {
            RadarScreen[] localRadars = _ownerRoot.GetComponentsInChildren<RadarScreen>(true);
            for (int i = 0; i < localRadars.Length; i++)
            {
                if (localRadars[i] != null && localRadars[i].IsConfigured)
                {
                    _radarScreen = localRadars[i];
                    break;
                }
            }
        }
    }

    public void SetTarget(Transform target)
    {
        _target = target;
    }
}