using UnityEngine;

public class Targetable : MonoBehaviour
{
    private void OnEnable()
    {
        if (UIManager.Instance != null)
        {
            UIManager.Instance.AddTarget(transform);
        }
    }

    private void OnDisable()
    {
        RemoveTarget();
    }

    private void OnDestroy()
    {
        RemoveTarget();
    }

    private void RemoveTarget()
    {
        if (UIManager.Instance != null)
        {
            UIManager.Instance.RemoveTarget(transform);
        }
    }
}
