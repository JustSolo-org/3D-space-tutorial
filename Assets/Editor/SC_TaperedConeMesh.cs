#if UNITY_EDITOR
using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Generates and saves an open-ended tapered cone mesh asset used for engine plume
/// and heat-haze cones. The cone is open at both ends (zero end-caps), with UVs
/// where V=0 at the narrow nozzle end and V=1 at the wide tapered tail.
/// </summary>
public static class SC_TaperedConeMesh
{
    private const string AssetPath = "Assets/_project/Meshes/SC_EngineTaperedCone.asset";

    [MenuItem("Tools/Starfall Interceptor/Generate Tapered Cone Mesh")]
    public static void Generate()
    {
        if (!Directory.Exists("Assets/_project/Meshes"))
            AssetDatabase.CreateFolder("Assets/_project", "Meshes");

        var mesh = BuildTaperedCone(
            radiusNozzle: 0.18f,   // narrow end (nozzle)
            radiusTail: 0.75f,     // wide end (tail)
            length: 2.6f,          // cone length along +Z
            radialSegments: 24,
            lengthSegments: 4
        );

        var existing = AssetDatabase.LoadAssetAtPath<Mesh>(AssetPath);
        if (existing != null)
        {
            // Overwrite in place
            existing.Clear();
            existing.vertices = mesh.vertices;
            existing.normals = mesh.normals;
            existing.uv = mesh.uv;
            existing.triangles = mesh.triangles;
            existing.RecalculateBounds();
            EditorUtility.SetDirty(existing);
            AssetDatabase.SaveAssets();
            Debug.Log($"[SC_TaperedConeMesh] Overwrote cone mesh at {AssetPath}");
        }
        else
        {
            AssetDatabase.CreateAsset(mesh, AssetPath);
            AssetDatabase.SaveAssets();
            Debug.Log($"[SC_TaperedConeMesh] Created cone mesh at {AssetPath}");
        }
    }

    private static Mesh BuildTaperedCone(float radiusNozzle, float radiusTail, float length,
        int radialSegments, int lengthSegments)
    {
        int rings = lengthSegments + 1;
        int vertsPerRing = radialSegments;
        int vertexCount = rings * vertsPerRing;

        Vector3[] vertices = new Vector3[vertexCount];
        Vector3[] normals = new Vector3[vertexCount];
        Vector2[] uvs = new Vector2[vertexCount];

        for (int ring = 0; ring < rings; ring++)
        {
            float t = ring / (float)lengthSegments; // 0 = nozzle, 1 = tail
            float radius = Mathf.Lerp(radiusNozzle, radiusTail, t);
            float z = t * length;
            float v = t; // V=0 at nozzle, V=1 at tail

            for (int seg = 0; seg < radialSegments; seg++)
            {
                float angle = seg * (2f * Mathf.PI / radialSegments);
                float x = Mathf.Cos(angle) * radius;
                float y = Mathf.Sin(angle) * radius;
                int idx = ring * vertsPerRing + seg;

                vertices[idx] = new Vector3(x, y, z);
                uvs[idx] = new Vector2(seg / (float)radialSegments, v);

                // Surface normal for a tapered cone (points outward, slightly backward)
                float nx = Mathf.Cos(angle);
                float ny = Mathf.Sin(angle);
                // Taper normal: blend radial with -Z based on taper slope
                float taper = (radiusTail - radiusNozzle) / length;
                float nz = taper; // points slightly -Z for widening cone
                Vector3 normal = new Vector3(nx, ny, nz).normalized;
                normals[idx] = normal;
            }
        }

        // Build triangles (open-ended: only side quads, no caps)
        int trisPerRing = (radialSegments - 1) * 2 * 3;
        int[] triangles = new int[(rings - 1) * trisPerRing];
        int triIdx = 0;

        for (int ring = 0; ring < rings - 1; ring++)
        {
            for (int seg = 0; seg < radialSegments - 1; seg++)
            {
                int v00 = ring * vertsPerRing + seg;
                int v01 = ring * vertsPerRing + seg + 1;
                int v10 = (ring + 1) * vertsPerRing + seg;
                int v11 = (ring + 1) * vertsPerRing + seg + 1;

                // Two triangles per quad, winding so normals face outward
                triangles[triIdx++] = v00;
                triangles[triIdx++] = v10;
                triangles[triIdx++] = v01;

                triangles[triIdx++] = v01;
                triangles[triIdx++] = v10;
                triangles[triIdx++] = v11;
            }
            // Close the ring (wrap around last segment to first)
            {
                int v00 = ring * vertsPerRing + (radialSegments - 1);
                int v01 = ring * vertsPerRing + 0;
                int v10 = (ring + 1) * vertsPerRing + (radialSegments - 1);
                int v11 = (ring + 1) * vertsPerRing + 0;

                triangles[triIdx++] = v00;
                triangles[triIdx++] = v10;
                triangles[triIdx++] = v01;

                triangles[triIdx++] = v01;
                triangles[triIdx++] = v10;
                triangles[triIdx++] = v11;
            }
        }

        var mesh = new Mesh
        {
            name = "SC_EngineTaperedCone",
            indexFormat = UnityEngine.Rendering.IndexFormat.UInt32
        };
        mesh.vertices = vertices;
        mesh.normals = normals;
        mesh.uv = uvs;
        mesh.triangles = triangles;
        mesh.RecalculateBounds();
        return mesh;
    }
}
#endif
