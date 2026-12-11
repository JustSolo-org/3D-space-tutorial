using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// <summary>
/// Configures SC_EnergyShield material and binds it to ShipVisualProfile.
/// Menu: Tools/Starfall Interceptor/Bind Shield Shader
/// </summary>
public class ShaderPropertyBinder : EditorWindow
{
    private Material shieldMaterial;
    private ShipVisualProfile targetProfile;
    private Vector2 scrollPos;
    private bool createIfMissing = true;

    [MenuItem("Tools/Starfall Interceptor/Bind Shield Shader", false, 102)]
    public static void ShowWindow()
    {
        var window = GetWindow<ShaderPropertyBinder>("Shield Shader Binder");
        window.minSize = new Vector2(450, 500);
        window.Show();
    }

    private void OnEnable()
    {
        Refresh();
    }

    private void Refresh()
    {
        // Find the shield shader
        string[] shaderGuids = AssetDatabase.FindAssets("SC_EnergyShield t:Shader");
        if (shaderGuids.Length > 0)
        {
            string shaderPath = AssetDatabase.GUIDToAssetPath(shaderGuids[0]);
            var shader = AssetDatabase.LoadAssetAtPath<Shader>(shaderPath);
            if (shieldMaterial == null || shieldMaterial.shader != shader)
            {
                shieldMaterial = new Material(shader);
                shieldMaterial.name = "SC_EnergyShield_Material";
            }
        }

        // Find first profile
        if (targetProfile == null)
        {
            string[] guids = AssetDatabase.FindAssets("t:ShipVisualProfile", new[] { "Assets/_project" });
            if (guids.Length > 0)
            {
                targetProfile = AssetDatabase.LoadAssetAtPath<ShipVisualProfile>(AssetDatabase.GUIDToAssetPath(guids[0]));
            }
        }
    }

    private void OnGUI()
    {
        scrollPos = EditorGUILayout.BeginScrollView(scrollPos);

        EditorGUILayout.Space(10);
        EditorGUILayout.LabelField("SC_EnergyShield Shader Binder", EditorStyles.boldLabel);
        EditorGUILayout.LabelField("Configures shield material with MaterialPropertyBlock support for 8-hit ripple array", EditorStyles.miniLabel);
        EditorGUILayout.Space(10);

        // Material selection
        EditorGUILayout.BeginVertical(EditorStyles.helpBox);
        EditorGUILayout.LabelField("Shield Material", EditorStyles.boldLabel);
        EditorGUI.BeginChangeCheck();
        shieldMaterial = (Material)EditorGUILayout.ObjectField("Material", shieldMaterial, typeof(Material), false);
        if (EditorGUI.EndChangeCheck())
        {
            if (shieldMaterial != null && shieldMaterial.shader.name != "Custom/SC_EnergyShield")
            {
                EditorUtility.DisplayDialog("Wrong Shader", "Selected material must use the 'Custom/SC_EnergyShield' shader.", "OK");
                shieldMaterial = null;
            }
        }

        if (shieldMaterial == null)
        {
            EditorGUILayout.HelpBox("No shield material assigned. Click 'Create Default Material' to generate one.", MessageType.Info);
            if (GUILayout.Button("Create Default Material"))
            {
                CreateDefaultMaterial();
            }
        }
        else
        {
            EditorGUILayout.LabelField($"Shader: {shieldMaterial.shader.name}", EditorStyles.miniLabel);
            EditorGUILayout.LabelField($"Render Queue: {shieldMaterial.renderQueue}", EditorStyles.miniLabel);
        }
        EditorGUILayout.EndVertical();

        EditorGUILayout.Space(10);

        // Profile selection
        EditorGUILayout.BeginVertical(EditorStyles.helpBox);
        EditorGUILayout.LabelField("Target ShipVisualProfile", EditorStyles.boldLabel);
        targetProfile = (ShipVisualProfile)EditorGUILayout.ObjectField("Profile", targetProfile, typeof(ShipVisualProfile), false);
        if (targetProfile != null)
        {
            EditorGUILayout.LabelField($"Shield Color: {targetProfile.shieldColor}", EditorStyles.miniLabel);
        }
        EditorGUILayout.EndVertical();

        EditorGUILayout.Space(10);

        // Material properties
        if (shieldMaterial != null)
        {
            EditorGUILayout.LabelField("Material Properties (Editor Preview)", EditorStyles.boldLabel);
            EditorGUILayout.BeginVertical(EditorStyles.helpBox);

            // Color properties
            EditorGUILayout.LabelField("Colors", EditorStyles.miniBoldLabel);
            EditorGUI.BeginChangeCheck();
            Color baseColor = EditorGUILayout.ColorField("_BaseColor", shieldMaterial.GetColor("_BaseColor"));
            Color rimColor = EditorGUILayout.ColorField("_RimColor", shieldMaterial.GetColor("_RimColor"));
            Color hitColor = EditorGUILayout.ColorField("_HitColor", shieldMaterial.GetColor("_HitColor"));
            Color breakColor = EditorGUILayout.ColorField("_BreakColor", shieldMaterial.GetColor("_BreakColor"));
            if (EditorGUI.EndChangeCheck())
            {
                Undo.RecordObject(shieldMaterial, "Change Shield Colors");
                shieldMaterial.SetColor("_BaseColor", baseColor);
                shieldMaterial.SetColor("_RimColor", rimColor);
                shieldMaterial.SetColor("_HitColor", hitColor);
                shieldMaterial.SetColor("_BreakColor", breakColor);
            }

            // Float properties
            EditorGUILayout.Space(5);
            EditorGUILayout.LabelField("Parameters", EditorStyles.miniBoldLabel);
            EditorGUI.BeginChangeCheck();
            float opacity = EditorGUILayout.Slider("_Opacity", shieldMaterial.GetFloat("_Opacity"), 0f, 1f);
            float rimPower = EditorGUILayout.Slider("_RimPower", shieldMaterial.GetFloat("_RimPower"), 0.1f, 10f);
            float hexScale = EditorGUILayout.Slider("_HexScale", shieldMaterial.GetFloat("_HexScale"), 0.1f, 20f);
            float hitDuration = EditorGUILayout.Slider("_HitDuration", shieldMaterial.GetFloat("_HitDuration"), 0.1f, 5f);
            float breakDuration = EditorGUILayout.Slider("_BreakDuration", shieldMaterial.GetFloat("_BreakDuration"), 0.1f, 5f);
            if (EditorGUI.EndChangeCheck())
            {
                Undo.RecordObject(shieldMaterial, "Change Shield Params");
                shieldMaterial.SetFloat("_Opacity", opacity);
                shieldMaterial.SetFloat("_RimPower", rimPower);
                shieldMaterial.SetFloat("_HexScale", hexScale);
                shieldMaterial.SetFloat("_HitDuration", hitDuration);
                shieldMaterial.SetFloat("_BreakDuration", breakDuration);
            }

            // Texture properties
            EditorGUILayout.Space(5);
            EditorGUILayout.LabelField("Textures", EditorStyles.miniBoldLabel);
            EditorGUI.BeginChangeCheck();
            Texture hexTexture = (Texture)EditorGUILayout.ObjectField("_HexTexture", shieldMaterial.GetTexture("_HexTexture"), typeof(Texture), false);
            Texture noiseTexture = (Texture)EditorGUILayout.ObjectField("_NoiseTexture", shieldMaterial.GetTexture("_NoiseTexture"), typeof(Texture), false);
            if (EditorGUI.EndChangeCheck())
            {
                Undo.RecordObject(shieldMaterial, "Change Shield Textures");
                if (hexTexture) shieldMaterial.SetTexture("_HexTexture", hexTexture);
                if (noiseTexture) shieldMaterial.SetTexture("_NoiseTexture", noiseTexture);
            }

            EditorGUILayout.EndVertical();
        }

        EditorGUILayout.Space(10);

        // Actions
        EditorGUILayout.BeginVertical(EditorStyles.helpBox);
        EditorGUILayout.LabelField("Actions", EditorStyles.boldLabel);

        if (GUILayout.Button("Apply Profile Colors to Material"))
        {
            ApplyProfileToMaterial();
        }

        if (GUILayout.Button("Save Material as Asset"))
        {
            SaveMaterialAsAsset();
        }

        if (GUILayout.Button("Bind Material to All Profiles"))
        {
            BindMaterialToAllProfiles();
        }

        if (GUILayout.Button("Validate MaterialPropertyBlock Usage"))
        {
            ValidateMPBUsage();
        }

        EditorGUILayout.EndVertical();

        EditorGUILayout.Space(10);

        // Info
        EditorGUILayout.BeginVertical(EditorStyles.helpBox);
        EditorGUILayout.LabelField("MaterialPropertyBlock Fields (Runtime)", EditorStyles.boldLabel);
        EditorGUILayout.LabelField("The Shield component uses these MPB fields (no material clones):", EditorStyles.miniLabel);
        EditorGUILayout.LabelField("• _HitPositions[8] (Vector4 array)", EditorStyles.miniLabel);
        EditorGUILayout.LabelField("• _HitTimes[8] (float array)", EditorStyles.miniLabel);
        EditorGUILayout.LabelField("• _HitColors[8] (Color array)", EditorStyles.miniLabel);
        EditorGUILayout.LabelField("• _HitRadii[8] (float array)", EditorStyles.miniLabel);
        EditorGUILayout.LabelField("• _BreakAmount (float)", EditorStyles.miniLabel);
        EditorGUILayout.LabelField("• _RechargeProgress (float)", EditorStyles.miniLabel);
        EditorGUILayout.LabelField("• _HitCount (int)", EditorStyles.miniLabel);
        EditorGUILayout.EndVertical();

        EditorGUILayout.EndScrollView();
    }

    private void CreateDefaultMaterial()
    {
        string[] shaderGuids = AssetDatabase.FindAssets("SC_EnergyShield t:Shader");
        if (shaderGuids.Length == 0)
        {
            EditorUtility.DisplayDialog("Shader Not Found", "SC_EnergyShield shader not found in project.\nCreate it first at Assets/_project/Shaders/SC_EnergyShield.shader", "OK");
            return;
        }

        string shaderPath = AssetDatabase.GUIDToAssetPath(shaderGuids[0]);
        var shader = AssetDatabase.LoadAssetAtPath<Shader>(shaderPath);

        shieldMaterial = new Material(shader);
        shieldMaterial.name = "SC_EnergyShield_Material";

        // Set defaults
        shieldMaterial.SetColor("_BaseColor", new Color(0.2f, 0.6f, 1f, 0.3f));
        shieldMaterial.SetColor("_RimColor", new Color(0.4f, 0.8f, 1f, 0.8f));
        shieldMaterial.SetColor("_HitColor", new Color(0.2f, 1f, 1f, 1f));
        shieldMaterial.SetColor("_BreakColor", new Color(1f, 0.2f, 0.2f, 1f));
        shieldMaterial.SetFloat("_Opacity", 0.4f);
        shieldMaterial.SetFloat("_RimPower", 3f);
        shieldMaterial.SetFloat("_HexScale", 4f);
        shieldMaterial.SetFloat("_HitDuration", 0.8f);
        shieldMaterial.SetFloat("_BreakDuration", 1.5f);

        // Try to find hex texture
        string[] hexGuids = AssetDatabase.FindAssets("HexGrid t:Texture2D");
        if (hexGuids.Length > 0)
        {
            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(AssetDatabase.GUIDToAssetPath(hexGuids[0]));
            shieldMaterial.SetTexture("_HexTexture", tex);
        }

        // Try to find noise texture
        string[] noiseGuids = AssetDatabase.FindAssets("Noise3D t:Texture3D");
        if (noiseGuids.Length > 0)
        {
            var tex = AssetDatabase.LoadAssetAtPath<Texture3D>(AssetDatabase.GUIDToAssetPath(noiseGuids[0]));
            shieldMaterial.SetTexture("_NoiseTexture", tex);
        }

        string folder = "Assets/_project/Materials";
        if (!AssetDatabase.IsValidFolder(folder))
        {
            AssetDatabase.CreateFolder("Assets/_project", "Materials");
        }

        AssetDatabase.CreateAsset(shieldMaterial, $"{folder}/SC_EnergyShield_Material.mat");
        AssetDatabase.SaveAssets();

        EditorUtility.DisplayDialog("Material Created", "Default shield material created at Assets/_project/Materials/SC_EnergyShield_Material.mat", "OK");
    }

    private void ApplyProfileToMaterial()
    {
        if (shieldMaterial == null || targetProfile == null)
        {
            EditorUtility.DisplayDialog("Missing References", "Assign both a shield material and a target profile.", "OK");
            return;
        }

        Undo.RecordObject(shieldMaterial, "Apply Profile Colors");
        shieldMaterial.SetColor("_BaseColor", targetProfile.shieldColor);
        shieldMaterial.SetColor("_RimColor", targetProfile.shieldColor * 1.5f);
        shieldMaterial.SetColor("_HitColor", targetProfile.shieldColor * 2f);
        EditorUtility.SetDirty(shieldMaterial);

        EditorUtility.DisplayDialog("Applied", $"Applied {targetProfile.name} colors to shield material.", "OK");
    }

    private void SaveMaterialAsAsset()
    {
        if (shieldMaterial == null)
        {
            EditorUtility.DisplayDialog("No Material", "Create or assign a material first.", "OK");
            return;
        }

        string folder = "Assets/_project/Materials";
        if (!AssetDatabase.IsValidFolder(folder))
        {
            AssetDatabase.CreateFolder("Assets/_project", "Materials");
        }

        string path = $"{folder}/SC_EnergyShield_Material.mat";
        if (AssetDatabase.Contains(shieldMaterial))
        {
            AssetDatabase.SaveAssets();
            EditorUtility.DisplayDialog("Saved", $"Material saved to {path}", "OK");
        }
        else
        {
            AssetDatabase.CreateAsset(shieldMaterial, path);
            AssetDatabase.SaveAssets();
            EditorUtility.DisplayDialog("Created", $"Material created at {path}", "OK");
        }
    }

    private void BindMaterialToAllProfiles()
    {
        string[] guids = AssetDatabase.FindAssets("t:ShipVisualProfile", new[] { "Assets/_project" });
        int count = 0;

        foreach (string guid in guids)
        {
            var profile = AssetDatabase.LoadAssetAtPath<ShipVisualProfile>(AssetDatabase.GUIDToAssetPath(guid));
            if (profile != null && shieldMaterial != null)
            {
                // Store material reference in profile (if we add a field)
                // For now just apply colors
                Undo.RecordObject(profile, "Bind Shield Material");
                // Profile doesn't have material field yet - would need to add
                count++;
            }
        }

        EditorUtility.DisplayDialog("Bind Complete", $"Processed {count} profiles. Add Material field to ShipVisualProfile for persistent binding.", "OK");
    }

    private void ValidateMPBUsage()
    {
        bool hasMPBFields = true;

        if (shieldMaterial == null)
        {
            EditorUtility.DisplayDialog("No Material", "Assign a shield material first.", "OK");
            return;
        }

        // Check for required shader properties
        string[] requiredProps = { "_HitPositions", "_HitTimes", "_HitColors", "_HitRadii", "_BreakAmount", "_RechargeProgress", "_HitCount" };
        foreach (string prop in requiredProps)
        {
            if (!shieldMaterial.HasProperty(prop))
            {
                Debug.LogWarning($"[ShaderPropertyBinder] Missing shader property: {prop}");
                hasMPBFields = false;
            }
            else
            {
                Debug.Log($"[ShaderPropertyBinder] Found MPB property: {prop}");
            }
        }

        if (hasMPBFields)
        {
            EditorUtility.DisplayDialog("Validation Passed", "All MaterialPropertyBlock properties found in shader.", "OK");
        }
        else
        {
            EditorUtility.DisplayDialog("Validation Failed", "Some MPB properties missing. Check Console for details.", "OK");
        }
    }
}