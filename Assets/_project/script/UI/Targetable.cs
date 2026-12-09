using System.Collections;
using UnityEngine;

public class Targetable : MonoBehaviour
{
    private void OnEnable()
    {
        // Defer registration to next frame to ensure UIManager is ready
        StartCoroutine(RegisterNextFrame());
    }

    private IEnumerator RegisterNextFrame()
    {
        yield return null;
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
