using System.Collections.Generic;
using UnityEngine;

public class DamageDelegator : MonoBehaviour, IDamageable
{
    [SerializeField] GameObject[] _damageDelegates;

    List<IDamageable> _damageReceivers;

    void Awake()
    {
        _damageReceivers = new List<IDamageable>();
        if (_damageDelegates != null && _damageDelegates.Length > 0)
        {
            foreach (GameObject damageDelegate in _damageDelegates)
            {
                if (damageDelegate != null && damageDelegate.TryGetComponent<IDamageable>(out var damageable))
                {
                    _damageReceivers.Add(damageable);
                }
            }
        }

        // Fallback: if no delegates assigned or found, walk parent chain to nearest ancestor IDamageable
        if (_damageReceivers.Count == 0)
        {
            Transform p = transform.parent;
            while (p != null)
            {
                if (p.TryGetComponent<IDamageable>(out var parentDamageable) && (parentDamageable as MonoBehaviour) != this)
                {
                    _damageReceivers.Add(parentDamageable);
                    break;
                }
                p = p.parent;
            }
        }
    }

    public void TakeDamage(int damage, Vector3 hitPosition)
    {
        if (_damageReceivers == null) return;
        foreach (IDamageable damageable in _damageReceivers)
        {
            damageable.TakeDamage(damage, hitPosition);
        }
    }
}
