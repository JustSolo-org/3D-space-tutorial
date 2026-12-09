using UnityEngine;

/// <summary>
/// Detaches trails/particles from a projectile or missile upon detonation so smoke and ion wakes
/// linger and dissipate cleanly instead of disappearing instantaneously.
/// </summary>
public class SC_DetachableTrail : MonoBehaviour
{
    [SerializeField] private float _cleanupDelay = 2.5f;

    private TrailRenderer[] _trails;
    private ParticleSystem[] _particles;
    private Transform _originalParent;
    private Vector3 _originalLocalPos;
    private Quaternion _originalLocalRot;
    private bool _detached;

    private void Awake()
    {
        _trails = GetComponentsInChildren<TrailRenderer>(true);
        _particles = GetComponentsInChildren<ParticleSystem>(true);
        _originalParent = transform.parent;
        _originalLocalPos = transform.localPosition;
        _originalLocalRot = transform.localRotation;
    }

    public void ResetForReuse(Transform parent)
    {
        CancelInvoke(nameof(ReclaimOrDestroy));
        _detached = false;
        if (parent != null)
        {
            transform.SetParent(parent, false);
            transform.localPosition = _originalLocalPos;
            transform.localRotation = _originalLocalRot;
        }
        gameObject.SetActive(true);

        if (_trails != null)
        {
            for (int i = 0; i < _trails.Length; i++)
            {
                if (_trails[i] != null)
                {
                    _trails[i].Clear();
                    _trails[i].emitting = true;
                }
            }
        }

        if (_particles != null)
        {
            for (int i = 0; i < _particles.Length; i++)
            {
                if (_particles[i] != null)
                {
                    _particles[i].Clear();
                    _particles[i].Play(true);
                }
            }
        }
    }

    public void SetEmitting(bool emitting)
    {
        if (_trails != null)
        {
            for (int i = 0; i < _trails.Length; i++)
            {
                if (_trails[i] != null) _trails[i].emitting = emitting;
            }
        }

        if (_particles != null)
        {
            for (int i = 0; i < _particles.Length; i++)
            {
                if (_particles[i] == null) continue;
                var emission = _particles[i].emission;
                emission.enabled = emitting;
            }
        }
    }

    public void DetachAndFade()
    {
        if (_detached) return;
        _detached = true;

        transform.SetParent(null, true);
        SetEmitting(false);
        Invoke(nameof(ReclaimOrDestroy), _cleanupDelay);
    }

    private void ReclaimOrDestroy()
    {
        Destroy(gameObject);
    }
}
