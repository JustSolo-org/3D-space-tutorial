using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Builds verified flyable player ship variant prefabs from third-party/store models (ship-agnostic pipeline).
/// Menu: Tools/Starfall Interceptor/Build Sparrow Flyable Variant
/// </summary>
public static class ShipVariantBuilder
{
    private const string EscortTemplatePath = "Assets/_project/prefab/Escort Fighter.prefab";
    private const string SparrowSourcePath = "Assets/asset_store_package/Sparrow_Fighter/Prefabs/Sparrow_blue Variant.prefab";
    private const string SparrowOutPath = "Assets/_project/prefab/Sparrow_Player_Flyable.prefab";
    private const string ShieldPrefabPath = "Assets/_project/prefab/Shield.prefab";
    private const string PlayerProfilePath = "Assets/_project/Data/Player_VisualProfile.asset";
    private const string ShipDataPath = "Assets/_project/Data/EscortFighter.asset";
    private const string DesktopMovePath = "Assets/_project/prefab/ShipControls/DesktopMovementControls.prefab";
    private const string DesktopWeaponPath = "Assets/_project/prefab/ShipControls/DesktopWeaponControls.prefab";
    private const string RadarBlipPath = "Assets/_project/prefab/Ship Systems/RadarBlip.prefab";

    [MenuItem("Tools/Starfall Interceptor/Build Sparrow Flyable Variant", false, 108)]
    public static void BuildFromMenu()
    {
        BuildSparrowVariantHeadless();
    }

    public static bool BuildSparrowVariantHeadless()
    {
        GameObject template = AssetDatabase.LoadAssetAtPath<GameObject>(EscortTemplatePath);
        GameObject sparrowSrc = AssetDatabase.LoadAssetAtPath<GameObject>(SparrowSourcePath);
        GameObject shieldSrc = AssetDatabase.LoadAssetAtPath<GameObject>(ShieldPrefabPath);
        ShipVisualProfile profile = AssetDatabase.LoadAssetAtPath<ShipVisualProfile>(PlayerProfilePath);
        ShipDataSo shipData = AssetDatabase.LoadAssetAtPath<ShipDataSo>(ShipDataPath);
        MovementControlsBase defaultMove = AssetDatabase.LoadAssetAtPath<GameObject>(DesktopMovePath)?.GetComponent<MovementControlsBase>();
        WeaponControlsBase defaultWeapon = AssetDatabase.LoadAssetAtPath<GameObject>(DesktopWeaponPath)?.GetComponent<WeaponControlsBase>();

        if (template == null || sparrowSrc == null || shieldSrc == null)
        {
            Debug.LogError("[ShipVariantBuilder] Missing template/source/shield prefab.");
            return false;
        }

        Blaster templateBlaster = template.GetComponentInChildren<Blaster>(true);
        MissileLauncher templateLauncher = template.GetComponentInChildren<MissileLauncher>(true);
        ShipEngine templateEngine = template.GetComponentInChildren<ShipEngine>(true);
        Shield templateShield = template.GetComponentInChildren<Shield>(true);
        ShipControl templateControl = template.GetComponent<ShipControl>();

        GameObject root = new GameObject("Sparrow_Player_Flyable");
        try
        {
            int playerLayer = LayerMask.NameToLayer("Player");
            if (playerLayer < 0) playerLayer = 6;
            root.tag = "Player";
            root.layer = playerLayer;

            var rb = root.AddComponent<Rigidbody>();
            rb.useGravity = false;
            rb.linearDamping = 2f;
            rb.angularDamping = 3f;
            rb.interpolation = RigidbodyInterpolation.Interpolate;

            var hullCol = root.AddComponent<BoxCollider>();
            hullCol.center = Vector3.zero;
            hullCol.size = new Vector3(11.5f, 4.2f, 11.0f);

            var dh = root.AddComponent<DamageHandler>();
            var tDh = template.GetComponent<DamageHandler>();
            if (tDh != null) EditorUtility.CopySerializedManagedFieldsOnly(tDh, dh);

            var radar = root.AddComponent<RadarScreen>();
            GameObject blipPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(RadarBlipPath);
            var sceneRadar = Object.FindFirstObjectByType<RadarScreen>(FindObjectsInactive.Include);
            if (sceneRadar != null)
            {
                EditorUtility.CopySerializedManagedFieldsOnly(sceneRadar, radar);
                var soRadar = new SerializedObject(radar);
                soRadar.FindProperty("_player").objectReferenceValue = root.transform;
                soRadar.FindProperty("_radarScreen").objectReferenceValue = null;
                if (blipPrefab != null) soRadar.FindProperty("_blipPrefab").objectReferenceValue = blipPrefab;
                soRadar.ApplyModifiedPropertiesWithoutUndo();
            }

            var shipCtrl = root.AddComponent<ShipControl>();
            var rig = root.AddComponent<ShipMountRig>();

            // Instantiate Sparrow visual mesh under child so root transform scale remains (1,1,1)
            GameObject visual = (GameObject)PrefabUtility.InstantiatePrefab(sparrowSrc);
            visual.name = "Sparrow_HullMesh";
            visual.transform.SetParent(root.transform, false);
            visual.transform.localPosition = Vector3.zero;
            visual.transform.localRotation = Quaternion.identity;
            SetLayerRecursive(visual, playerLayer);

            Bounds meshBounds = new Bounds(Vector3.zero, new Vector3(12.6f, 6.1f, 11.9f));
            var mf = visual.GetComponentInChildren<MeshFilter>();
            if (mf != null && mf.sharedMesh != null) meshBounds = mf.sharedMesh.bounds;

            var cockpitAnchor = new GameObject("CockpitAnchor");
            cockpitAnchor.layer = playerLayer;
            cockpitAnchor.transform.SetParent(root.transform, false);
            cockpitAnchor.transform.localPosition = new Vector3(0f, meshBounds.max.y * 0.42f, meshBounds.max.z * 0.36f);

            var followAnchor = new GameObject("FollowAnchor");
            followAnchor.layer = playerLayer;
            followAnchor.transform.SetParent(root.transform, false);
            followAnchor.transform.localPosition = new Vector3(0f, meshBounds.max.y * 0.85f, -meshBounds.size.z * 1.45f);

            // Twin Rear Engines
            var engineTransforms = new List<Transform>();
            var engineComps = new List<ShipEngine>();
            float[] sideSigns = { -1f, 1f };
            for (int i = 0; i < 2; i++)
            {
                var engGo = new GameObject($"Engine{i + 1}");
                engGo.layer = playerLayer;
                engGo.transform.SetParent(root.transform, false);
                engGo.transform.localPosition = new Vector3(sideSigns[i] * 1.65f, 0.05f, meshBounds.min.z * 0.92f);

                var thrusterAnchor = new GameObject("thruster1");
                thrusterAnchor.layer = playerLayer;
                thrusterAnchor.transform.SetParent(engGo.transform, false);
                thrusterAnchor.transform.localPosition = Vector3.zero;

                var se = engGo.AddComponent<ShipEngine>();
                if (templateEngine != null) EditorUtility.CopySerializedManagedFieldsOnly(templateEngine, se);
                var soEng = new SerializedObject(se);
                soEng.FindProperty("_thruster").objectReferenceValue = thrusterAnchor;
                soEng.ApplyModifiedPropertiesWithoutUndo();

                engineTransforms.Add(thrusterAnchor.transform);
                engineComps.Add(se);
            }

            // Twin Wing-root Blasters
            var muzzleTransforms = new List<Transform>();
            var blasterComps = new List<Blaster>();
            for (int i = 0; i < 2; i++)
            {
                var blGo = new GameObject($"Blaster{i + 1}");
                blGo.layer = playerLayer;
                blGo.transform.SetParent(root.transform, false);
                blGo.transform.localPosition = new Vector3(sideSigns[i] * 2.55f, -0.35f, meshBounds.max.z * 0.55f);
                blGo.AddComponent<AudioSource>();

                var muzAnchor = new GameObject("muzzle");
                muzAnchor.layer = playerLayer;
                muzAnchor.transform.SetParent(blGo.transform, false);
                muzAnchor.transform.localPosition = Vector3.zero;

                var bl = blGo.AddComponent<Blaster>();
                if (templateBlaster != null) EditorUtility.CopySerializedManagedFieldsOnly(templateBlaster, bl);
                var soB = new SerializedObject(bl);
                soB.FindProperty("_muzzle").objectReferenceValue = muzAnchor.transform;
                soB.FindProperty("_muzzleForwardOffset").floatValue = 0f;
                soB.FindProperty("_barrelHeatRenderer").objectReferenceValue = null;
                soB.ApplyModifiedPropertiesWithoutUndo();

                muzzleTransforms.Add(muzAnchor.transform);
                blasterComps.Add(bl);
            }

            // Twin Underwing Missile Launchers
            var missileTransforms = new List<Transform>();
            var launcherComps = new List<MissileLauncher>();
            for (int i = 0; i < 2; i++)
            {
                var mlGo = new GameObject($"MissileLauncher{i + 1}");
                mlGo.layer = playerLayer;
                mlGo.transform.SetParent(root.transform, false);
                mlGo.transform.localPosition = new Vector3(sideSigns[i] * 3.65f, -0.55f, 0.25f);
                mlGo.AddComponent<AudioSource>();
                var ml = mlGo.AddComponent<MissileLauncher>();
                if (templateLauncher != null) EditorUtility.CopySerializedManagedFieldsOnly(templateLauncher, ml);
                missileTransforms.Add(mlGo.transform);
                launcherComps.Add(ml);
            }

            // Twin Outer Wingtip Trail Emitters
            var wingtipTransforms = new List<Transform>();
            for (int i = 0; i < 2; i++)
            {
                var wtGo = new GameObject($"Wingtip_{(i == 0 ? "L" : "R")}");
                wtGo.layer = playerLayer;
                wtGo.transform.SetParent(root.transform, false);
                wtGo.transform.localPosition = new Vector3(sideSigns[i] * (meshBounds.extents.x * 0.96f), -0.15f, meshBounds.min.z * 0.72f);
                wingtipTransforms.Add(wtGo.transform);
            }

            // Shield Dome auto-fitted around Sparrow bounds
            GameObject shieldGo = (GameObject)PrefabUtility.InstantiatePrefab(shieldSrc);
            shieldGo.name = "Shield";
            shieldGo.transform.SetParent(root.transform, false);
            shieldGo.transform.localPosition = new Vector3(0f, 0f, -0.2f);
            shieldGo.transform.localScale = new Vector3(
                meshBounds.size.x * 1.24f,
                meshBounds.size.y * 1.32f,
                meshBounds.size.z * 1.24f);
            int shieldLayer = LayerMask.NameToLayer("PlayerShield");
            if (shieldLayer >= 0) shieldGo.layer = shieldLayer;
            var shComp = shieldGo.GetComponent<Shield>();
            if (templateShield != null && shComp != null)
            {
                EditorUtility.CopySerializedManagedFieldsOnly(templateShield, shComp);
            }
            var tShDh = templateShield != null ? templateShield.GetComponent<DamageHandler>() : null;
            var shDh = shieldGo.GetComponent<DamageHandler>();
            if (tShDh != null && shDh != null)
            {
                EditorUtility.CopySerializedManagedFieldsOnly(tShDh, shDh);
            }

            // Populate ShipMountRig serialized fields
            var soRig = new SerializedObject(rig);
            SetObjectArray(soRig.FindProperty("m_engineNozzles"), engineTransforms);
            SetObjectArray(soRig.FindProperty("m_blasterMuzzles"), muzzleTransforms);
            SetObjectArray(soRig.FindProperty("m_missileHardpoints"), missileTransforms);
            SetObjectArray(soRig.FindProperty("m_wingtipTrails"), wingtipTransforms);
            soRig.FindProperty("m_cockpitAnchor").objectReferenceValue = cockpitAnchor.transform;
            soRig.FindProperty("m_followAnchor").objectReferenceValue = followAnchor.transform;
            var rends = visual.GetComponentsInChildren<Renderer>(true);
            var hullProp = soRig.FindProperty("m_hullRenderers");
            hullProp.arraySize = rends.Length;
            for (int r = 0; r < rends.Length; r++)
                hullProp.GetArrayElementAtIndex(r).objectReferenceValue = rends[r];
            soRig.ApplyModifiedPropertiesWithoutUndo();

            // Populate ShipControl serialized fields
            var soCtrl = new SerializedObject(shipCtrl);
            if (templateControl != null) EditorUtility.CopySerializedManagedFieldsOnly(templateControl, shipCtrl);
            soCtrl.Update();
            soCtrl.FindProperty("_shipData").objectReferenceValue = shipData;
            soCtrl.FindProperty("_visualProfile").objectReferenceValue = profile;
            soCtrl.FindProperty("_mountRig").objectReferenceValue = rig;
            soCtrl.FindProperty("_shield").objectReferenceValue = shComp;
            if (defaultMove != null) soCtrl.FindProperty("_movementControls").objectReferenceValue = defaultMove;
            if (defaultWeapon != null) soCtrl.FindProperty("_weaponControls").objectReferenceValue = defaultWeapon;
            soCtrl.FindProperty("_cockpitControls").objectReferenceValue = null;
            SetObjectArray(soCtrl.FindProperty("_engines"), engineComps);
            SetObjectArray(soCtrl.FindProperty("_blasters"), blasterComps);
            SetObjectArray(soCtrl.FindProperty("_missileLaunchers"), launcherComps);
            soCtrl.ApplyModifiedPropertiesWithoutUndo();

            PrefabUtility.SaveAsPrefabAsset(root, SparrowOutPath);
            AssetDatabase.SaveAssets();
            Debug.Log($"[ShipVariantBuilder] Built flyable Sparrow variant at {SparrowOutPath}");
            return true;
        }
        finally
        {
            Object.DestroyImmediate(root);
        }
    }

    private static void SetLayerRecursive(GameObject go, int layer)
    {
        go.layer = layer;
        foreach (Transform c in go.transform)
            SetLayerRecursive(c.gameObject, layer);
    }

    private static void SetObjectArray<T>(SerializedProperty prop, List<T> list) where T : Object
    {
        prop.arraySize = list.Count;
        for (int i = 0; i < list.Count; i++)
            prop.GetArrayElementAtIndex(i).objectReferenceValue = list[i];
    }
}
