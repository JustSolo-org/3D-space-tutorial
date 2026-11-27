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

        // Fallback: if no delegates assigned or found, delegate directly to the root object's IDamageable
        if (_damageReceivers.Count == 0)
        {
            var rootDamageable = transform.root.GetComponent<IDamageable>();
            if (rootDamageable != null && (rootDamageable as MonoBehaviour) != this)
            {
                _damageReceivers.Add(rootDamageable);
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
