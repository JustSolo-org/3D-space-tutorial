using UnityEngine;

public class RadarBlip : MonoBehaviour
{
    [SerializeField] private GameObject _lineAbove, _lineBelow;

    public GameObject LineAbove => _lineAbove;
    public GameObject LineBelow => _lineBelow;
}
