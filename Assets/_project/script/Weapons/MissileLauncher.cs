using System.Collections.Generic;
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
    private ShipVisualProfile _visualProfile;
    private bool _isPlayerWeapon;
    private int _missilesRemaining, _reloadsRemaining;
    private float _fireDelay, _reloadDelay;
    private AudioSource _audioSource;
    private IWeaponControls _weaponInput;

    // Coordinates multiple launchers on the same ship so 1 trigger fires 1 alternating missile
    private static readonly Dictionary<Transform, List<MissileLauncher>> OwnerLaunchers = new Dictionary<Transform, List<MissileLauncher>>();
    private static readonly Dictionary<Transform, int> OwnerNextIndex = new Dictionary<Transform, int>();
    private static readonly Dictionary<Transform, float> OwnerLastFireTime = new Dictionary<Transform, float>();
    private const float SharedLaunchMinInterval = 0.25f;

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
        RegisterOwnerLauncher();
    }

    private void OnDisable()
    {
        UnregisterOwnerLauncher();
    }

    private Transform ResolveOwnerKey()
    {
        return _ownerRoot != null ? _ownerRoot : EntityRootUtility.ResolveShipTransform(this);
    }

    private void RegisterOwnerLauncher()
    {
        Transform owner = ResolveOwnerKey();
        if (owner == null) return;
        if (!OwnerLaunchers.TryGetValue(owner, out var list))
        {
            list = new List<MissileLauncher>(2);
            OwnerLaunchers[owner] = list;
        }
        if (!list.Contains(this)) list.Add(this);
    }

    private void UnregisterOwnerLauncher()
    {
        Transform owner = ResolveOwnerKey();
        if (owner == null || !OwnerLaunchers.TryGetValue(owner, out var list)) return;
        list.Remove(this);
        if (list.Count == 0)
        {
            OwnerLaunchers.Remove(owner);
            OwnerNextIndex.Remove(owner);
            OwnerLastFireTime.Remove(owner);
        }
    }

    private bool CanOwnerLauncherFireNow()
    {
        Transform owner = ResolveOwnerKey();
        if (owner == null || !OwnerLaunchers.TryGetValue(owner, out var list) || list.Count <= 1)
            return true;

        if (OwnerLastFireTime.TryGetValue(owner, out float lastTime) && Time.time - lastTime < SharedLaunchMinInterval)
            return false;

        int startIdx = OwnerNextIndex.TryGetValue(owner, out int idx) ? idx % list.Count : 0;
        for (int offset = 0; offset < list.Count; offset++)
        {
            int candidateIdx = (startIdx + offset) % list.Count;
            MissileLauncher candidate = list[candidateIdx];
            if (candidate != null && candidate.isActiveAndEnabled && candidate._missilesRemaining > 0 && candidate._fireDelay <= 0f)
            {
                return candidate == this;
            }
        }
        return false;
    }

    private void AdvanceOwnerTurn()
    {
        Transform owner = ResolveOwnerKey();
        if (owner == null) return;
        OwnerLastFireTime[owner] = Time.time;
        if (OwnerLaunchers.TryGetValue(owner, out var list) && list.Count > 1)
        {
            int myIdx = list.IndexOf(this);
            OwnerNextIndex[owner] = (myIdx + 1) % list.Count;
        }
    }

    private void Update()
    {
        if (CanReload)
        {
            ReloadMissiles();
        }

        if (CanFire && CanOwnerLauncherFireNow() && _weaponInput is { SecondaryFired: true })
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
            // Use LockedOnTarget if fully locked, otherwise fall back to LockCandidate
            // to match HUD behavior (shows "locked" during lock-on progress)
            target = _radarScreen.LockedOnTarget ?? _radarScreen.LockCandidate;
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
            Transform owner = ResolveOwnerKey();
            GameObject ownerGo = owner != null ? owner.gameObject : null;
            missile.Init(target, ownerGo, _ownerColliders, _isPlayerWeapon, _visualProfile);
        }

        missileObj.SetActive(true);
        _missilesRemaining--;
        _fireDelay = _coolDown;
        AdvanceOwnerTurn();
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

    public void Init(IWeaponControls weaponInput, Transform ownerRoot = null, ShipVisualProfile visualProfile = null, RadarScreen radarScreen = null)
    {
        UnregisterOwnerLauncher();
        _weaponInput = weaponInput;
        _ownerRoot = ownerRoot != null ? ownerRoot : EntityRootUtility.ResolveShipTransform(this);
        RegisterOwnerLauncher();
        _visualProfile = visualProfile;
        if (_visualProfile == null && _ownerRoot != null && _ownerRoot.TryGetComponent<ShipControl>(out var sc))
        {
            _visualProfile = sc.VisualProfile;
        }
        _isPlayerWeapon = _ownerRoot != null && _ownerRoot.CompareTag("Player");
        _ownerColliders = _ownerRoot != null ? _ownerRoot.GetComponentsInChildren<Collider>(true) : null;

        // Use provided radar (from ShipControl) or find local one as fallback
        if (radarScreen != null)
        {
            _radarScreen = radarScreen;
        }
        else if (_isPlayerWeapon && _ownerRoot != null)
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