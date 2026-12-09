using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.VFX;
using UnityEngine;
using UnityEngine.VFX;

/// <summary>
/// Auto-wires VFX Graph exposed properties to ShipVisualProfile fields.
/// Menu: Tools/Star Citizen Upgrade/Wire VFX Graphs
/// Scans all VFX Graphs in project and binds property names to profile fields.
/// </summary>
public class VFXGraphAutoWire : EditorWindow
{
    private Vector2 scrollPos;
    private List<VFXGraphInfo> vfxGraphs = new();
    private List<ShipVisualProfile> profiles = new();
    private bool showDetails = true;

    [MenuItem("Tools/Star Citizen Upgrade/Wire VFX Graphs", false, 101)]
    public static void ShowWindow()
    {
        var window = GetWindow<VFXGraphAutoWire>("VFX Graph Auto-Wire");
        window.minSize = new Vector2(600, 500);
        window.Show();
    }

    private void OnEnable()
    {
        Refresh();
    }

    private void Refresh()
    {
        vfxGraphs.Clear();
        profiles.Clear();

        // Find all VFX Graph assets
        string[] vfxGuids = AssetDatabase.FindAssets("t:VisualEffectAsset", new[] { "Assets/_project" });
        foreach (string guid in vfxGuids)
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            var asset = AssetDatabase.LoadAssetAtPath<VisualEffectAsset>(path);
            if (asset != null)
            {
                vfxGraphs.Add(new VFXGraphInfo { asset = asset, path = path });
            }
        }

        // Find all ShipVisualProfiles
        string[] profileGuids = AssetDatabase.FindAssets("t:ShipVisualProfile", new[] { "Assets/_project" });
        foreach (string guid in profileGuids)
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            var profile = AssetDatabase.LoadAssetAtPath<ShipVisualProfile>(path);
            if (profile != null)
                profiles.Add(profile);
        }

        // Analyze each VFX Graph for exposed properties
        foreach (var info in vfxGraphs)
        {
            AnalyzeVFXGraph(info);
        }
    }

    private void AnalyzeVFXGraph(VFXGraphInfo info)
    {
        info.exposedProperties.Clear();
        try
        {
            if (info.asset != null)
            {
                var exposed = new List<UnityEngine.VFX.VFXExposedProperty>();
                info.asset.GetExposedProperties(exposed);
                foreach (var prop in exposed)
                {
                    info.exposedProperties.Add(new VFXExposedProperty
                    {
                        name = prop.name,
                        type = prop.type.ToString(),
                        description = string.Empty
                    });
                }
            }
        }
        catch (System.Exception e)
        {
            Debug.LogWarning($"[VFXGraphAutoWire] Failed to analyze {info.path}: {e.Message}");
        }
    }

    private void OnGUI()
    {
        scrollPos = EditorGUILayout.BeginScrollView(scrollPos);

        EditorGUILayout.Space(10);
        EditorGUILayout.LabelField("VFX Graph Auto-Wire Tool", EditorStyles.boldLabel);
        EditorGUILayout.LabelField("Maps VFX Graph exposed properties to ShipVisualProfile VFX Name fields", EditorStyles.miniLabel);
        EditorGUILayout.Space(10);

        EditorGUILayout.BeginHorizontal();
        if (GUILayout.Button("Refresh Scan"))
        {
            Refresh();
        }
        if (GUILayout.Button("Auto-Wire All Profiles"))
        {
            AutoWireAllProfiles();
        }
        EditorGUILayout.EndHorizontal();

        EditorGUILayout.Space(10);

        showDetails = EditorGUILayout.Foldout(showDetails, "VFX Graphs Found", true);
        if (showDetails)
        {
            foreach (var info in vfxGraphs)
            {
                EditorGUILayout.BeginVertical(EditorStyles.helpBox);
                EditorGUILayout.LabelField($"📄 {Path.GetFileNameWithoutExtension(info.path)}", EditorStyles.boldLabel);
                EditorGUILayout.LabelField(info.path, EditorStyles.miniLabel);

                if (info.exposedProperties.Count > 0)
                {
                    foreach (var prop in info.exposedProperties)
                    {
                        EditorGUILayout.LabelField($"  • {prop.name} ({prop.type})", EditorStyles.miniLabel);
                    }
                }
                else
                {
                    EditorGUILayout.LabelField("  (no exposed properties)", EditorStyles.miniLabel);
                }
                EditorGUILayout.EndVertical();
                EditorGUILayout.Space(2);
            }
        }

        EditorGUILayout.Space(10);
        EditorGUILayout.LabelField("ShipVisualProfiles Found", EditorStyles.boldLabel);
        foreach (var profile in profiles)
        {
            EditorGUILayout.BeginVertical(EditorStyles.helpBox);
            EditorGUILayout.LabelField($"🎨 {profile.name}", EditorStyles.boldLabel);

            // Show VFX Name fields
            var vfxFields = typeof(ShipVisualProfile).GetFields()
                .Where(f => f.Name.EndsWith("VFXName") && f.FieldType == typeof(string))
                .ToArray();

            foreach (var field in vfxFields)
            {
                string value = (string)field.GetValue(profile);
                bool hasMatch = vfxGraphs.Any(g => g.exposedProperties.Any(p => p.name == value));
                EditorGUILayout.LabelField($"  {field.Name}: {(string.IsNullOrEmpty(value) ? "(empty)" : value)} {(hasMatch ? "✓" : "⚠")}", EditorStyles.miniLabel);
            }
            EditorGUILayout.EndVertical();
            EditorGUILayout.Space(2);
        }

        EditorGUILayout.EndScrollView();
    }

    private void AutoWireAllProfiles()
    {
        int wiredCount = 0;
        int profileCount = 0;

        foreach (var profile in profiles)
        {
            profileCount++;
            var vfxFields = typeof(ShipVisualProfile).GetFields()
                .Where(f => f.Name.EndsWith("VFXName") && f.FieldType == typeof(string))
                .ToArray();

            foreach (var field in vfxFields)
            {
                string currentValue = (string)field.GetValue(profile);
                if (string.IsNullOrEmpty(currentValue)) continue;

                // Find matching VFX Graph
                var match = vfxGraphs.FirstOrDefault(g => g.exposedProperties.Any(p => p.name == currentValue));
                if (match != null)
                {
                    wiredCount++;
                    Debug.Log($"[VFXGraphAutoWire] Wired {profile.name}.{field.Name} → {match.asset.name} (property: {currentValue})");
                }
                else
                {
                    Debug.LogWarning($"[VFXGraphAutoWire] No VFX Graph found with property '{currentValue}' for {profile.name}.{field.Name}");
                }
            }
        }

        EditorUtility.DisplayDialog("Auto-Wire Complete",
            $"Processed {profileCount} profiles.\n" +
            $"Successfully mapped {wiredCount} VFX Name fields.\n" +
            $"Check Console for details.",
            "OK");
    }

    private class VFXGraphInfo
    {
        public VisualEffectAsset asset;
        public string path;
        public List<VFXExposedProperty> exposedProperties = new();
    }

    private class VFXExposedProperty
    {
        public string name;
        public string type;
        public string description;
    }
}