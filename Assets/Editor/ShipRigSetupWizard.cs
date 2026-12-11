using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

/// <summary>
/// One-click Ship Mount Rig Setup Wizard.
/// Menu: Tools/Starfall Interceptor/Ship Rig Setup Wizard
/// Auto-discovers mounts, creates ShipMountRig, validates bounds, generates ShipVisualProfile template.
/// </summary>
public class ShipRigSetupWizard : EditorWindow
{
    private GameObject targetShip;
    private ShipMountRig existingRig;
    private ShipVisualProfile existingProfile;
    private Vector2 scrollPos;
    private bool autoCreateProfile = true;
    private bool selectAfterCreate = true;

    [MenuItem("Tools/Starfall Interceptor/Ship Rig Setup Wizard", false, 100)]
    public static void ShowWindow()
    {
        var window = GetWindow<ShipRigSetupWizard>("Ship Rig Setup Wizard");
        window.minSize = new Vector2(450, 500);
        window.Show();
    }

    private void OnEnable()
    {
        // Auto-select first valid ship in scene if none assigned
        if (targetShip == null)
        {
            var ships = FindObjectsByType<ShipControl>(FindObjectsInactive.Include);
            if (ships.Length > 0)
                targetShip = ships[0].gameObject;
        }
        RefreshReferences();
    }

    private void RefreshReferences()
    {
        if (targetShip != null)
        {
            existingRig = targetShip.GetComponent<ShipMountRig>();
            existingProfile = targetShip.GetComponent<ShipControl>()?.VisualProfile;
        }
        else
        {
            existingRig = null;
            existingProfile = null;
        }
        Repaint();
    }

    private void OnGUI()
    {
        scrollPos = EditorGUILayout.BeginScrollView(scrollPos);

        EditorGUILayout.Space(10);
        EditorGUILayout.LabelField("Ship Rig Setup Wizard", EditorStyles.boldLabel);
        EditorGUILayout.LabelField("One-click auto-discovery of mount points for any ship model", EditorStyles.miniLabel);
        EditorGUILayout.Space(10);

        // Target ship selection
        EditorGUI.BeginChangeCheck();
        targetShip = (GameObject)EditorGUILayout.ObjectField("Target Ship", targetShip, typeof(GameObject), true);
        if (EditorGUI.EndChangeCheck())
            RefreshReferences();

        if (targetShip == null)
        {
            EditorGUILayout.HelpBox("Select a ship GameObject in the scene or Project window.", MessageType.Info);
            if (GUILayout.Button("Find Ships in Scene"))
            {
                var ships = FindObjectsByType<ShipControl>(FindObjectsInactive.Include);
                if (ships.Length > 0)
                {
                    targetShip = ships[0].gameObject;
                    RefreshReferences();
                }
                else
                {
                    EditorUtility.DisplayDialog("No Ships Found", "No ShipControl components found in scene.", "OK");
                }
            }
            EditorGUILayout.EndScrollView();
            return;
        }

        // Current status
        EditorGUILayout.BeginVertical(EditorStyles.helpBox);
        EditorGUILayout.LabelField($"Selected: {targetShip.name}", EditorStyles.boldLabel);

        if (existingRig != null)
        {
            EditorGUILayout.LabelField("ShipMountRig: ✓ Found", EditorStyles.miniLabel);
            if (GUILayout.Button("Re-Discover Mounts"))
            {
                Undo.RecordObject(existingRig, "Re-discover Mounts");
                existingRig.AutoDiscover();
                EditorUtility.SetDirty(existingRig);
            }
        }
        else
        {
            EditorGUILayout.LabelField("ShipMountRig: ✗ Missing", EditorStyles.miniLabel);
        }

        if (existingProfile != null)
        {
            EditorGUILayout.LabelField($"ShipVisualProfile: ✓ {existingProfile.name}", EditorStyles.miniLabel);
        }
        else
        {
            EditorGUILayout.LabelField("ShipVisualProfile: ✗ Not Assigned", EditorStyles.miniLabel);
        }
        EditorGUILayout.EndVertical();

        EditorGUILayout.Space(10);

        // Options
        EditorGUILayout.BeginVertical(EditorStyles.helpBox);
        EditorGUILayout.LabelField("Options", EditorStyles.boldLabel);
        autoCreateProfile = EditorGUILayout.Toggle("Auto-Create Visual Profile", autoCreateProfile);
        selectAfterCreate = EditorGUILayout.Toggle("Select Created Assets", selectAfterCreate);
        EditorGUILayout.EndVertical();

        EditorGUILayout.Space(10);

        // Action buttons
        EditorGUI.BeginDisabledGroup(targetShip == null);

        if (GUILayout.Button("🚀 Setup Ship Rig (Auto-Discover + Validate)", GUILayout.Height(40)))
        {
            SetupShipRig();
        }

        EditorGUILayout.Space(5);

        EditorGUILayout.BeginHorizontal();
        if (GUILayout.Button("Validate Current Rig"))
        {
            ValidateRig();
        }
        if (GUILayout.Button("Recalculate Bounds"))
        {
            RecalculateBounds();
        }
        EditorGUILayout.EndHorizontal();

        EditorGUILayout.Space(5);

        if (GUILayout.Button("Create Default Visual Profile"))
        {
            CreateDefaultProfile();
        }

        EditorGUI.EndDisabledGroup();

        EditorGUILayout.Space(10);

        // Multi-ship batch setup
        EditorGUILayout.LabelField("Batch Setup", EditorStyles.boldLabel);
        if (GUILayout.Button("Setup All Ships in Scene"))
        {
            SetupAllShipsInScene();
        }
        if (GUILayout.Button("Setup All Ship Prefabs in Project"))
        {
            SetupAllShipPrefabsInProject();
        }

        EditorGUILayout.EndScrollView();
    }

    private void SetupShipRig()
    {
        if (targetShip == null) return;

        // Get or add ShipMountRig
        ShipMountRig rig = targetShip.GetComponent<ShipMountRig>();
        bool rigCreated = false;
        if (rig == null)
        {
            rig = Undo.AddComponent<ShipMountRig>(targetShip);
            rigCreated = true;
        }

        // Auto-discover
        Undo.RecordObject(rig, "Auto Discover Mounts");
        rig.AutoDiscover();
        EditorUtility.SetDirty(rig);

        // Create Visual Profile if requested
        ShipVisualProfile profile = null;
        if (autoCreateProfile)
        {
            profile = CreateDefaultProfileForShip(targetShip.name);
            if (profile != null)
            {
                var shipControl = targetShip.GetComponent<ShipControl>();
                if (shipControl != null)
                {
                    var so = new SerializedObject(shipControl);
                    var prop = so.FindProperty("_visualProfile");
                    if (prop != null)
                    {
                        prop.objectReferenceValue = profile;
                        so.ApplyModifiedProperties();
                    }
                    EditorUtility.SetDirty(shipControl);
                }
            }
        }

        // Select created objects
        if (selectAfterCreate)
        {
            var selection = new List<Object> { rig };
            if (profile != null) selection.Add(profile);
            Selection.objects = selection.ToArray();
        }

        EditorUtility.DisplayDialog("Setup Complete",
            $"Ship '{targetShip.name}' rigged successfully!\n" +
            $"• Mount Rig: {(rigCreated ? "Created" : "Updated")}\n" +
            $"• Engines: {rig.EngineNozzles.Count}\n" +
            $"• Muzzles: {rig.BlasterMuzzles.Count}\n" +
            $"• Hardpoints: {rig.MissileHardpoints.Count}\n" +
            $"• Wingtips: {rig.WingtipTrails.Count}\n" +
            $"• Ship Radius: {rig.ShipRadius:F1}m\n" +
            $"• Visual Profile: {(profile != null ? profile.name : "Unchanged")}",
            "OK");
    }

    private ShipVisualProfile CreateDefaultProfileForShip(string shipName)
    {
        string folder = "Assets/_project/Resources/VisualProfiles";
        if (!AssetDatabase.IsValidFolder(folder))
        {
            string parent = "Assets/_project/Resources";
            if (!AssetDatabase.IsValidFolder(parent))
            {
                AssetDatabase.CreateFolder("Assets/_project", "Resources");
            }
            AssetDatabase.CreateFolder(parent, "VisualProfiles");
        }

        string assetPath = $"{folder}/{shipName}_VisualProfile.asset";

        // Check if already exists
        var existing = AssetDatabase.LoadAssetAtPath<ShipVisualProfile>(assetPath);
        if (existing != null)
        {
            return existing;
        }

        var profile = CreateInstance<ShipVisualProfile>();
        profile.name = $"{shipName}_VisualProfile";

        // Set default colors
        profile.blasterColor = new Color(1f, 0.8f, 0.2f, 1f);      // Orange-gold
        profile.missileColor = new Color(1f, 0.4f, 0.1f, 1f);       // Orange-red
        profile.engineColor = new Color(0.2f, 0.8f, 1f, 1f);        // Cyan-blue
        profile.shieldColor = new Color(0.2f, 0.8f, 1f, 0.5f);      // Transparent cyan

        AssetDatabase.CreateAsset(profile, assetPath);
        AssetDatabase.SaveAssets();
        Debug.Log($"[ShipRigSetupWizard] Created Visual Profile: {assetPath}");

        return profile;
    }

    private void CreateDefaultProfile()
    {
        if (targetShip == null) return;
        var profile = CreateDefaultProfileForShip(targetShip.name);
        if (profile != null && selectAfterCreate)
        {
            Selection.activeObject = profile;
        }
        EditorUtility.DisplayDialog("Profile Created", $"Created Visual Profile for {targetShip.name}", "OK");
    }

    private void ValidateRig()
    {
        if (targetShip == null) return;
        var rig = targetShip.GetComponent<ShipMountRig>();
        if (rig != null)
        {
            rig.Validate();
            EditorUtility.DisplayDialog("Validation Complete", "Check Console for validation results.", "OK");
        }
        else
        {
            EditorUtility.DisplayDialog("No Rig", "No ShipMountRig found on target ship.", "OK");
        }
    }

    private void RecalculateBounds()
    {
        if (targetShip == null) return;
        var rig = targetShip.GetComponent<ShipMountRig>();
        if (rig != null)
        {
            Undo.RecordObject(rig, "Recalculate Bounds");
            rig.RecalculateBounds();
            EditorUtility.SetDirty(rig);
            EditorUtility.DisplayDialog("Bounds Updated", $"Ship Radius: {rig.ShipRadius:F1}m", "OK");
        }
    }

    private void SetupAllShipsInScene()
    {
        var ships = FindObjectsByType<ShipControl>(FindObjectsInactive.Include);
        int count = 0;
        foreach (var ship in ships)
        {
            if (ship.gameObject.GetComponent<ShipMountRig>() == null)
            {
                var rig = Undo.AddComponent<ShipMountRig>(ship.gameObject);
                rig.AutoDiscover();
                EditorUtility.SetDirty(rig);
                count++;
            }
        }
        AssetDatabase.SaveAssets();
        EditorUtility.DisplayDialog("Batch Complete", $"Auto-rigged {count} ships in scene.", "OK");
    }

    private void SetupAllShipPrefabsInProject()
    {
        string[] guids = AssetDatabase.FindAssets("t:Prefab", new[] { "Assets/_project", "Assets/asset_store_package" });
        int count = 0;
        foreach (string guid in guids)
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (prefab != null && prefab.GetComponent<ShipControl>() != null)
            {
                Debug.Log($"[Batch] Found ship prefab: {path}");
                count++;
            }
        }
        EditorUtility.DisplayDialog("Batch Complete", $"Found {count} ship prefabs. Prefab modification requires opening each in Prefab Mode.", "OK");
    }
}