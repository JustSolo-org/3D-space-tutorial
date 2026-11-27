using UnityEditor;
using UnityEngine;

[CustomEditor(typeof(Asteroid_Field))]
public class AsteroidFieldEditor : Editor
{
    private static readonly Color FieldColor = new Color(1f, 0f, 0f, 0.1f);

    [DrawGizmo(GizmoType.InSelectionHierarchy)]
    private static void DrawGizmos(Asteroid_Field asteroidField, GizmoType gizmoType)
    {
        Gizmos.color = FieldColor;
        Gizmos.DrawSphere(asteroidField.transform.position, asteroidField.Radius);
    }
}
