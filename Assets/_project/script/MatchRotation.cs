using UnityEngine;

public class MatchRotation : MonoBehaviour
{
    [SerializeField] Transform _target;

    void LateUpdate()
    {
        if (_target != null)
        {
            transform.rotation = _target.rotation;
        }
    }
}
