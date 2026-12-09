using System.Collections.Generic;
using Unity.Cinemachine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Builds the full physical 3D space world prefabs and populates Main.unity:
/// - 3 full 3D Planets (Terra Prime w/ night cities & clouds, Ringed Gas Giant w/ eclipse shadow rings, Mars Outpost)
/// - SpaceStation_OrbitalHub (262m rotating wheel + shield + defense turrets, Defend Mission 11)
/// - Megastructure_Gate (380m fly-through warp ring)
/// - EscortFreighter (82m armored freighter + escort waypoint route through Warp Gate, Escort Mission 12)
/// - Updates Camera & Cinemachine far clip planes to 25,000m
/// Menu: Tools/Star Citizen Upgrade/Build 3D Space World
/// </summary>
public static class SpaceWorldBuilder
{
    private const string WorldPrefabsDir = "Assets/_project/prefab/World";
    private const string WorldMatsDir = "Assets/_project/Materials/World";
    private const string GeneratedMeshesDir = "Assets/_project/Generated/Meshes";
    private const string PlanetTexDir = "Assets/ThirdParty_Free/Textures/Planets";

    [MenuItem("Tools/Star Citizen Upgrade/Build 3D Space World", false, 110)]
    public static void BuildFromMenu()
    {
        BuildWorldHeadless();
    }

    public static bool BuildWorldHeadless()
    {
        EnsureDirectories();
        EnsurePlanetTexturesReadableImport();

        // Build shared meshes & URP materials
        Mesh ringMesh = CreateOrLoadPlanetaryRingMesh();
        Dictionary<string, Material> worldMats = CreateWorldMaterials();

        // Build World Prefabs
        GameObject terraPrefab = BuildPlanetPrefab(
            "Planet_Terra",
            diameter: 1400f,
            worldMats["Planet_Terra"],
            worldMats["Halo_Cyan"],
            ringMesh: null,
            ringMat: null,
            planetName: "TERRA PRIME",
            axialSpin: 0.35f);

        GameObject gasGiantPrefab = BuildPlanetPrefab(
            "Planet_RingedGasGiant",
            diameter: 2200f,
            worldMats["Planet_Saturn"],
            worldMats["Halo_Gold"],
            ringMesh: ringMesh,
            ringMat: worldMats["PlanetaryRing_Saturn"],
            planetName: "AURELIA GAS GIANT",
            axialSpin: 0.25f);

        GameObject marsPrefab = BuildPlanetPrefab(
            "Planet_MarsMoon",
            diameter: 760f,
            worldMats["Planet_Mars"],
            worldMats["Halo_Amber"],
            ringMesh: null,
            ringMat: null,
            planetName: "PYRO IV",
            axialSpin: 0.55f);

        GameObject stationPrefab = BuildSpaceStationPrefab(worldMats);
        GameObject gatePrefab = BuildMegastructureGatePrefab(worldMats);
        GameObject freighterPrefab = BuildEscortFreighterPrefab(worldMats);

        // Place & Wire inside active scene (Main.unity)
        PlaceWorldInScene(terraPrefab, gasGiantPrefab, marsPrefab, stationPrefab, gatePrefab, freighterPrefab);
        ConfigureSceneCameraClipPlanes(25000f);
        EnsureMissionManagerInScene();

        AssetDatabase.SaveAssets();
        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        EditorSceneManager.SaveOpenScenes();
        Debug.Log("[SpaceWorldBuilder] 3D Planets, Space Station, Megastructure Gate & Escort Freighter built cleanly.");
        return true;
    }

    private static void EnsureDirectories()
    {
        CreateFolderIfMissing("Assets/_project/prefab", "World");
        CreateFolderIfMissing("Assets/_project/Materials", "World");
        CreateFolderIfMissing("Assets/_project", "Generated");
        CreateFolderIfMissing("Assets/_project/Generated", "Meshes");
    }

    private static void CreateFolderIfMissing(string parent, string folder)
    {
        string combined = $"{parent}/{folder}";
        if (!AssetDatabase.IsValidFolder(combined))
            AssetDatabase.CreateFolder(parent, folder);
    }

    private static void EnsurePlanetTexturesReadableImport()
    {
        string[] paths =
        {
            $"{PlanetTexDir}/2k_earth_daymap.jpg",
            $"{PlanetTexDir}/2k_earth_clouds.jpg",
            $"{PlanetTexDir}/2k_earth_nightmap.jpg",
            $"{PlanetTexDir}/2k_saturn.jpg",
            $"{PlanetTexDir}/2k_saturn_ring_alpha.png",
            $"{PlanetTexDir}/2k_mars.jpg",
            $"{PlanetTexDir}/2k_jupiter.jpg",
            $"{PlanetTexDir}/2k_moon.jpg"
        };

        foreach (var p in paths)
        {
            var ti = AssetImporter.GetAtPath(p) as TextureImporter;
            if (ti == null) continue;
            if (p.EndsWith("ring_alpha.png") && (!ti.alphaIsTransparency || ti.wrapMode != TextureWrapMode.Clamp))
            {
                ti.alphaIsTransparency = true;
                ti.wrapMode = TextureWrapMode.Clamp;
                ti.SaveAndReimport();
            }
            else if (ti.maxTextureSize < 2048)
            {
                ti.maxTextureSize = 2048;
                ti.SaveAndReimport();
            }
        }
    }

    private static Mesh CreateOrLoadPlanetaryRingMesh()
    {
        string path = $"{GeneratedMeshesDir}/PlanetaryRing_Mesh.asset";
        Mesh existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        if (existing != null) return existing;

        const int segments = 128;
        const float innerR = 0.44f;
        const float outerR = 0.99f;

        var verts = new Vector3[(segments + 1) * 2];
        var uvs = new Vector2[(segments + 1) * 2];
        var normals = new Vector3[(segments + 1) * 2];
        var tris = new int[segments * 6];

        for (int i = 0; i <= segments; i++)
        {
            float t = (float)i / segments;
            float angle = t * Mathf.PI * 2f;
            float ca = Mathf.Cos(angle);
            float sa = Mathf.Sin(angle);

            int idx = i * 2;
            verts[idx] = new Vector3(ca * innerR, 0f, sa * innerR);
            verts[idx + 1] = new Vector3(ca * outerR, 0f, sa * outerR);
            uvs[idx] = new Vector2(0f, t);
            uvs[idx + 1] = new Vector2(1f, t);
            normals[idx] = Vector3.up;
            normals[idx + 1] = Vector3.up;

            if (i < segments)
            {
                int ti = i * 6;
                tris[ti] = idx;
                tris[ti + 1] = idx + 1;
                tris[ti + 2] = idx + 3;
                tris[ti + 3] = idx;
                tris[ti + 4] = idx + 3;
                tris[ti + 5] = idx + 2;
            }
        }

        var mesh = new Mesh { name = "PlanetaryRing_Mesh" };
        mesh.vertices = verts;
        mesh.uv = uvs;
        mesh.normals = normals;
        mesh.triangles = tris;
        mesh.RecalculateBounds();

        AssetDatabase.CreateAsset(mesh, path);
        return mesh;
    }

    private static Dictionary<string, Material> CreateWorldMaterials()
    {
        var dict = new Dictionary<string, Material>();

        Shader atmoShader = Shader.Find("Custom/PlanetAtmosphere");
        Shader haloShader = Shader.Find("Custom/PlanetHalo");
        Shader ringShader = Shader.Find("Custom/PlanetaryRing");
        Shader urpLit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");

        // Terra Planet + Halo
        var terraMat = CreateOrUpdateMat($"{WorldMatsDir}/Mat_Planet_Terra.mat", atmoShader);
        terraMat.SetTexture("_MainTex", AssetDatabase.LoadAssetAtPath<Texture2D>($"{PlanetTexDir}/2k_earth_daymap.jpg"));
        terraMat.SetTexture("_NightMap", AssetDatabase.LoadAssetAtPath<Texture2D>($"{PlanetTexDir}/2k_earth_nightmap.jpg"));
        terraMat.SetTexture("_CloudMap", AssetDatabase.LoadAssetAtPath<Texture2D>($"{PlanetTexDir}/2k_earth_clouds.jpg"));
        terraMat.SetColor("_AtmoColor", new Color(0.28f, 0.72f, 1.55f, 1f));
        terraMat.SetColor("_SunsetColor", new Color(1.4f, 0.48f, 0.14f, 1f));
        terraMat.SetColor("_NightColor", new Color(1.9f, 1.3f, 0.65f, 1f));
        terraMat.SetFloat("_NightIntensity", 1.35f);
        terraMat.SetFloat("_CloudOpacity", 0.68f);
        dict["Planet_Terra"] = terraMat;

        var haloCyan = CreateOrUpdateMat($"{WorldMatsDir}/Mat_Halo_Cyan.mat", haloShader);
        haloCyan.SetColor("_HaloColor", new Color(0.28f, 0.72f, 1.65f, 1f));
        haloCyan.SetFloat("_HaloPower", 4.4f);
        haloCyan.SetFloat("_HaloIntensity", 1.35f);
        dict["Halo_Cyan"] = haloCyan;

        // Ringed Gas Giant + Halo + Ring
        var saturnMat = CreateOrUpdateMat($"{WorldMatsDir}/Mat_Planet_GasGiant.mat", atmoShader);
        saturnMat.SetTexture("_MainTex", AssetDatabase.LoadAssetAtPath<Texture2D>($"{PlanetTexDir}/2k_saturn.jpg"));
        saturnMat.SetColor("_AtmoColor", new Color(1.25f, 0.92f, 0.48f, 1f));
        saturnMat.SetColor("_SunsetColor", new Color(1.4f, 0.55f, 0.2f, 1f));
        saturnMat.SetFloat("_CloudOpacity", 0f);
        saturnMat.SetFloat("_NightIntensity", 0f);
        dict["Planet_Saturn"] = saturnMat;

        var haloGold = CreateOrUpdateMat($"{WorldMatsDir}/Mat_Halo_Gold.mat", haloShader);
        haloGold.SetColor("_HaloColor", new Color(1.35f, 0.95f, 0.45f, 1f));
        haloGold.SetFloat("_HaloPower", 4.6f);
        haloGold.SetFloat("_HaloIntensity", 1.15f);
        dict["Halo_Gold"] = haloGold;

        var ringMat = CreateOrUpdateMat($"{WorldMatsDir}/Mat_PlanetaryRing_Saturn.mat", ringShader);
        ringMat.SetTexture("_RingTex", AssetDatabase.LoadAssetAtPath<Texture2D>($"{PlanetTexDir}/2k_saturn_ring_alpha.png"));
        ringMat.SetColor("_Color", new Color(0.95f, 0.88f, 0.74f, 1f));
        ringMat.SetFloat("_InnerRadius", 0.44f);
        ringMat.SetFloat("_OuterRadius", 0.99f);
        ringMat.SetFloat("_Opacity", 0.92f);
        dict["PlanetaryRing_Saturn"] = ringMat;

        // Mars Outpost Moon
        var marsMat = CreateOrUpdateMat($"{WorldMatsDir}/Mat_Planet_Mars.mat", atmoShader);
        marsMat.SetTexture("_MainTex", AssetDatabase.LoadAssetAtPath<Texture2D>($"{PlanetTexDir}/2k_mars.jpg"));
        marsMat.SetColor("_AtmoColor", new Color(1.25f, 0.48f, 0.24f, 1f));
        marsMat.SetColor("_SunsetColor", new Color(1.3f, 0.35f, 0.12f, 1f));
        marsMat.SetFloat("_CloudOpacity", 0f);
        marsMat.SetFloat("_NightIntensity", 0f);
        dict["Planet_Mars"] = marsMat;

        var haloAmber = CreateOrUpdateMat($"{WorldMatsDir}/Mat_Halo_Amber.mat", haloShader);
        haloAmber.SetColor("_HaloColor", new Color(1.3f, 0.52f, 0.25f, 1f));
        haloAmber.SetFloat("_HaloPower", 5.0f);
        haloAmber.SetFloat("_HaloIntensity", 0.9f);
        dict["Halo_Amber"] = haloAmber;

        // Hull & Emissive URP Lit Materials for Station / Gate / Freighter
        dict["Hull_Armor_Dark"] = MakeUrpLit($"{WorldMatsDir}/Mat_Hull_Dark.mat", urpLit, new Color(0.14f, 0.16f, 0.21f), 0.82f, 0.56f, null);
        dict["Hull_Trim_Light"] = MakeUrpLit($"{WorldMatsDir}/Mat_Hull_Light.mat", urpLit, new Color(0.42f, 0.46f, 0.52f), 0.68f, 0.64f, null);
        dict["Hull_Accent_Gold"] = MakeUrpLit($"{WorldMatsDir}/Mat_Hull_Gold.mat", urpLit, new Color(0.68f, 0.46f, 0.18f), 0.92f, 0.72f, null);
        dict["Cargo_Orange"] = MakeUrpLit($"{WorldMatsDir}/Mat_Cargo_Orange.mat", urpLit, new Color(0.76f, 0.34f, 0.12f), 0.45f, 0.48f, null);
        dict["Glow_Window"] = MakeUrpLit($"{WorldMatsDir}/Mat_Glow_Window.mat", urpLit, new Color(1f, 0.85f, 0.55f), 0f, 0.9f, new Color(2.4f, 1.85f, 0.95f));
        dict["Glow_Cyan"] = MakeUrpLit($"{WorldMatsDir}/Mat_Glow_Cyan.mat", urpLit, new Color(0.15f, 0.88f, 1f), 0f, 0.9f, new Color(0.35f, 2.2f, 2.9f));
        dict["Glow_Red"] = MakeUrpLit($"{WorldMatsDir}/Mat_Glow_Red.mat", urpLit, new Color(1f, 0.15f, 0.1f), 0f, 0.9f, new Color(3.2f, 0.25f, 0.15f));
        dict["Glow_Amber"] = MakeUrpLit($"{WorldMatsDir}/Mat_Glow_Amber.mat", urpLit, new Color(1f, 0.65f, 0.15f), 0f, 0.9f, new Color(2.6f, 1.4f, 0.2f));

        AssetDatabase.SaveAssets();
        return dict;
    }

    private static Material CreateOrUpdateMat(string path, Shader shader)
    {
        Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat == null)
        {
            mat = new Material(shader);
            AssetDatabase.CreateAsset(mat, path);
        }
        else if (shader != null && mat.shader != shader)
        {
            mat.shader = shader;
        }
        EditorUtility.SetDirty(mat);
        return mat;
    }

    private static Material MakeUrpLit(string path, Shader urpLit, Color albedo, float metallic, float smoothness, Color? emission)
    {
        var mat = CreateOrUpdateMat(path, urpLit);
        mat.SetColor("_BaseColor", albedo);
        mat.SetFloat("_Metallic", metallic);
        mat.SetFloat("_Smoothness", smoothness);
        if (emission.HasValue)
        {
            mat.EnableKeyword("_EMISSION");
            mat.SetColor("_EmissionColor", emission.Value);
        }
        else
        {
            mat.DisableKeyword("_EMISSION");
            mat.SetColor("_EmissionColor", Color.black);
        }
        EditorUtility.SetDirty(mat);
        return mat;
    }

    private static GameObject BuildPlanetPrefab(
        string prefabName,
        float diameter,
        Material surfaceMat,
        Material haloMat,
        Mesh ringMesh,
        Material ringMat,
        string planetName,
        float axialSpin)
    {
        string outPath = $"{WorldPrefabsDir}/{prefabName}.prefab";
        var root = new GameObject(prefabName);
        try
        {
            int obstacleLayer = LayerMask.NameToLayer("Asteroid");
            if (obstacleLayer < 0) obstacleLayer = 12;

            // Core Planet Surface Sphere
            GameObject sphere = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            sphere.name = "SurfaceSphere";
            sphere.transform.SetParent(root.transform, false);
            sphere.transform.localScale = Vector3.one * diameter;
            sphere.layer = obstacleLayer;
            sphere.GetComponent<Renderer>().sharedMaterial = surfaceMat;

            var sphereCol = sphere.GetComponent<SphereCollider>();
            if (sphereCol != null) sphereCol.radius = 0.495f;

            // Atmospheric Halo Shell (1.055x diameter)
            GameObject halo = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            halo.name = "AtmosphereHalo";
            halo.transform.SetParent(root.transform, false);
            halo.transform.localScale = Vector3.one * (diameter * 1.055f);
            Object.DestroyImmediate(halo.GetComponent<Collider>());
            halo.GetComponent<Renderer>().sharedMaterial = haloMat;

            Renderer ringRend = null;
            if (ringMesh != null && ringMat != null)
            {
                var ringGo = new GameObject("PlanetaryRing");
                ringGo.transform.SetParent(root.transform, false);
                ringGo.transform.localRotation = Quaternion.Euler(18f, 0f, -14f);
                ringGo.transform.localScale = Vector3.one * (diameter * 1.35f);
                ringGo.AddComponent<MeshFilter>().sharedMesh = ringMesh;
                ringRend = ringGo.AddComponent<MeshRenderer>();
                ringRend.sharedMaterial = ringMat;
            }

            var ctrl = root.AddComponent<PlanetController>();
            var so = new SerializedObject(ctrl);
            so.FindProperty("_planetName").stringValue = planetName;
            so.FindProperty("_axialSpinSpeed").floatValue = axialSpin;
            so.FindProperty("_ringRenderer").objectReferenceValue = ringRend;
            so.FindProperty("_surfaceRadius").floatValue = diameter * 0.5f;
            so.FindProperty("_atmosphereThickness").floatValue = diameter * 0.14f;
            so.FindProperty("_repelForce").floatValue = 55f;
            so.ApplyModifiedPropertiesWithoutUndo();

            return PrefabUtility.SaveAsPrefabAsset(root, outPath);
        }
        finally
        {
            Object.DestroyImmediate(root);
        }
    }

    private static GameObject BuildSpaceStationPrefab(Dictionary<string, Material> mats)
    {
        string outPath = $"{WorldPrefabsDir}/SpaceStation_OrbitalHub.prefab";
        GameObject modelAsset = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_project/Models/SpaceStation_OrbitalHub.fbx");
        GameObject shieldSrc = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_project/prefab/Shield.prefab");
        GameObject playerProj = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_project/prefab/Weapons/PlayerProjectile.prefab");
        GameObject deto = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_project/prefab/Explosion/Detonator-Insanity.prefab");

        int playerLayer = LayerMask.NameToLayer("Player");
        int shieldLayer = LayerMask.NameToLayer("PlayerShield");
        int obstacleLayer = LayerMask.NameToLayer("Asteroid");
        if (playerLayer < 0) playerLayer = 6;
        if (shieldLayer < 0) shieldLayer = 8;
        if (obstacleLayer < 0) obstacleLayer = 12;

        var root = new GameObject("SpaceStation_OrbitalHub");
        try
        {
            root.tag = "Friendly";
            root.layer = playerLayer;

            var dh = root.AddComponent<DamageHandler>();
            var soDh = new SerializedObject(dh);
            if (deto != null) soDh.FindProperty("_explosionPrefab").objectReferenceValue = deto;
            soDh.ApplyModifiedPropertiesWithoutUndo();

            // Model visual hierarchy
            GameObject modelInst = (GameObject)PrefabUtility.InstantiatePrefab(modelAsset);
            modelInst.name = "Station_Model";
            modelInst.transform.SetParent(root.transform, false);

            var rotatingGroup = new GameObject("RotatingRingGroup");
            rotatingGroup.transform.SetParent(modelInst.transform, false);
            rotatingGroup.layer = obstacleLayer;

            var moveToRotating = new List<Transform>();
            for (int i = 0; i < modelInst.transform.childCount; i++)
            {
                Transform ch = modelInst.transform.GetChild(i);
                if (ch == rotatingGroup.transform) continue;
                string n = ch.name;
                if (n.StartsWith("Inner_") || n.StartsWith("Outer_") || n.StartsWith("Docking_") || n.StartsWith("Spoke_"))
                    moveToRotating.Add(ch);
            }
            foreach (var t in moveToRotating) t.SetParent(rotatingGroup.transform, true);

            MapMaterialsAndColliders(modelInst, mats, obstacleLayer, addMeshCollider: true);

            // Core Hurtbox for Enemy fire when shields drop (Layer 6 Player so Player blasters never harm station)
            var hurtbox = new GameObject("Station_Core_Hurtbox");
            hurtbox.transform.SetParent(root.transform, false);
            hurtbox.layer = playerLayer;
            var cap = hurtbox.AddComponent<CapsuleCollider>();
            cap.radius = 20f;
            cap.height = 170f;
            hurtbox.AddComponent<DamageDelegator>();

            // Station Energy Shield Dome (Layer 8 PlayerShield -> receives Enemy hits + glowing hex ripples!)
            GameObject shieldGo = (GameObject)PrefabUtility.InstantiatePrefab(shieldSrc);
            shieldGo.name = "Station_Shield";
            shieldGo.transform.SetParent(root.transform, false);
            shieldGo.transform.localPosition = new Vector3(0f, 12f, 0f);
            shieldGo.transform.localScale = new Vector3(288f, 225f, 288f);
            shieldGo.layer = shieldLayer;
            var shComp = shieldGo.GetComponent<Shield>();
            var profile = AssetDatabase.LoadAssetAtPath<ShipVisualProfile>("Assets/_project/Data/Player_VisualProfile.asset");
            if (shComp != null)
            {
                var soSh = new SerializedObject(shComp);
                soSh.FindProperty("_maxHealth").intValue = 12000;
                soSh.FindProperty("_regenRate").floatValue = 120f;
                soSh.ApplyModifiedPropertiesWithoutUndo();
            }

            // 4 Orbital Point-Defense Turret Muzzles on cardinal upper/lower spire batteries
            var muzzles = new List<Transform>();
            Vector3[] turretOffsets =
            {
                new Vector3(18f, 46f, 18f),
                new Vector3(-18f, 46f, -18f),
                new Vector3(18f, -24f, -18f),
                new Vector3(-18f, -24f, 18f)
            };
            for (int i = 0; i < turretOffsets.Length; i++)
            {
                var mGo = new GameObject($"DefenseTurretMuzzle_{i + 1}");
                mGo.transform.SetParent(root.transform, false);
                mGo.transform.localPosition = turretOffsets[i];
                mGo.layer = playerLayer;
                muzzles.Add(mGo.transform);
            }

            var ctrl = root.AddComponent<SpaceStationController>();
            var soCtrl = new SerializedObject(ctrl);
            soCtrl.FindProperty("_displayName").stringValue = "ORBITAL HUB ALPHA";
            soCtrl.FindProperty("_maxHull").intValue = 18000;
            soCtrl.FindProperty("_maxShield").intValue = 12000;
            soCtrl.FindProperty("_rotatingRing").objectReferenceValue = rotatingGroup.transform;
            soCtrl.FindProperty("_hullDamage").objectReferenceValue = dh;
            soCtrl.FindProperty("_shield").objectReferenceValue = shComp;
            soCtrl.FindProperty("_turretProjectilePrefab").objectReferenceValue = playerProj;
            var muzProp = soCtrl.FindProperty("_turretMuzzles");
            muzProp.arraySize = muzzles.Count;
            for (int i = 0; i < muzzles.Count; i++)
                muzProp.GetArrayElementAtIndex(i).objectReferenceValue = muzzles[i];
            soCtrl.ApplyModifiedPropertiesWithoutUndo();

            return PrefabUtility.SaveAsPrefabAsset(root, outPath);
        }
        finally
        {
            Object.DestroyImmediate(root);
        }
    }

    private static GameObject BuildMegastructureGatePrefab(Dictionary<string, Material> mats)
    {
        string outPath = $"{WorldPrefabsDir}/Megastructure_Gate.prefab";
        GameObject modelAsset = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_project/Models/Megastructure_Gate.fbx");
        int obstacleLayer = LayerMask.NameToLayer("Asteroid");
        if (obstacleLayer < 0) obstacleLayer = 12;

        var root = new GameObject("Megastructure_Gate");
        try
        {
            root.layer = obstacleLayer;
            GameObject modelInst = (GameObject)PrefabUtility.InstantiatePrefab(modelAsset);
            modelInst.name = "Gate_Model";
            modelInst.transform.SetParent(root.transform, false);
            MapMaterialsAndColliders(modelInst, mats, obstacleLayer, addMeshCollider: true);

            return PrefabUtility.SaveAsPrefabAsset(root, outPath);
        }
        finally
        {
            Object.DestroyImmediate(root);
        }
    }

    private static GameObject BuildEscortFreighterPrefab(Dictionary<string, Material> mats)
    {
        string outPath = $"{WorldPrefabsDir}/EscortFreighter.prefab";
        GameObject modelAsset = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_project/Models/EscortFreighter.fbx");
        GameObject shieldSrc = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_project/prefab/Shield.prefab");
        GameObject deto = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_project/prefab/Explosion/Detonator-Insanity.prefab");
        GameObject escTemplate = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_project/prefab/Escort Fighter.prefab");
        GameObject engineRigPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_project/VFX/SC_EngineThrusterRig.prefab");
        ShipEngine templateEngine = escTemplate != null ? escTemplate.GetComponentInChildren<ShipEngine>(true) : null;

        int playerLayer = LayerMask.NameToLayer("Player");
        int shieldLayer = LayerMask.NameToLayer("PlayerShield");
        if (playerLayer < 0) playerLayer = 6;
        if (shieldLayer < 0) shieldLayer = 8;

        var root = new GameObject("EscortFreighter");
        try
        {
            root.tag = "Friendly";
            root.layer = playerLayer;

            var col = root.AddComponent<BoxCollider>();
            col.center = new Vector3(0f, 1.5f, 0f);
            col.size = new Vector3(21f, 13f, 80f);

            var dh = root.AddComponent<DamageHandler>();
            var soDh = new SerializedObject(dh);
            if (deto != null) soDh.FindProperty("_explosionPrefab").objectReferenceValue = deto;
            soDh.ApplyModifiedPropertiesWithoutUndo();

            // Rotate 180 on Y so prow points strictly +Z forward and engine nozzles point -Z aft
            GameObject modelInst = (GameObject)PrefabUtility.InstantiatePrefab(modelAsset);
            modelInst.name = "Freighter_Model";
            modelInst.transform.SetParent(root.transform, false);
            modelInst.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
            MapMaterialsAndColliders(modelInst, mats, playerLayer, addMeshCollider: false);

            // Quad Heavy Rear Thrusters
            var engineList = new List<ShipEngine>();
            Vector3[] nozzlePositions =
            {
                new Vector3(-6.4f, -2.5f, -41.8f),
                new Vector3(6.4f, -2.5f, -41.8f),
                new Vector3(-6.4f, 3.5f, -41.8f),
                new Vector3(6.4f, 3.5f, -41.8f)
            };
            for (int i = 0; i < nozzlePositions.Length; i++)
            {
                var eGo = new GameObject($"Engine_{i + 1}");
                eGo.transform.SetParent(root.transform, false);
                eGo.transform.localPosition = nozzlePositions[i];
                eGo.layer = playerLayer;
                var thrusterAnchor = new GameObject("thruster1");
                thrusterAnchor.transform.SetParent(eGo.transform, false);
                SC_EngineVfxController vfxCtrl = null;
                if (engineRigPrefab != null)
                {
                    var rigGo = (GameObject)PrefabUtility.InstantiatePrefab(engineRigPrefab);
                    rigGo.name = "Freighter_ThrusterRig";
                    rigGo.transform.SetParent(eGo.transform, false);
                    rigGo.transform.localScale = new Vector3(2.4f, 2.4f, 2.8f);
                    vfxCtrl = rigGo.GetComponentInChildren<SC_EngineVfxController>(true);
                }
                var se = eGo.AddComponent<ShipEngine>();
                if (templateEngine != null) EditorUtility.CopySerializedManagedFieldsOnly(templateEngine, se);
                var soE = new SerializedObject(se);
                soE.FindProperty("_thruster").objectReferenceValue = thrusterAnchor;
                if (vfxCtrl != null) soE.FindProperty("_vfxController").objectReferenceValue = vfxCtrl;
                soE.ApplyModifiedPropertiesWithoutUndo();
                engineList.Add(se);
            }

            // Fitted Energy Shield Dome
            GameObject shieldGo = (GameObject)PrefabUtility.InstantiatePrefab(shieldSrc);
            shieldGo.name = "Freighter_Shield";
            shieldGo.transform.SetParent(root.transform, false);
            shieldGo.transform.localPosition = new Vector3(0f, 1f, 0f);
            shieldGo.transform.localScale = new Vector3(32f, 24f, 94f);
            shieldGo.layer = shieldLayer;
            var shComp = shieldGo.GetComponent<Shield>();
            if (shComp != null)
            {
                var soSh = new SerializedObject(shComp);
                soSh.FindProperty("_maxHealth").intValue = 10000;
                soSh.FindProperty("_regenRate").floatValue = 90f;
                soSh.ApplyModifiedPropertiesWithoutUndo();
            }

            var ctrl = root.AddComponent<EscortShipController>();
            var soCtrl = new SerializedObject(ctrl);
            soCtrl.FindProperty("_displayName").stringValue = "HMS AEGIS FREIGHTER";
            soCtrl.FindProperty("_maxHull").intValue = 14000;
            soCtrl.FindProperty("_maxShield").intValue = 10000;
            soCtrl.FindProperty("_hullDamage").objectReferenceValue = dh;
            soCtrl.FindProperty("_shield").objectReferenceValue = shComp;
            var engProp = soCtrl.FindProperty("_engines");
            engProp.arraySize = engineList.Count;
            for (int i = 0; i < engineList.Count; i++)
                engProp.GetArrayElementAtIndex(i).objectReferenceValue = engineList[i];
            soCtrl.ApplyModifiedPropertiesWithoutUndo();

            return PrefabUtility.SaveAsPrefabAsset(root, outPath);
        }
        finally
        {
            Object.DestroyImmediate(root);
        }
    }

    private static void MapMaterialsAndColliders(GameObject modelRoot, Dictionary<string, Material> mats, int layer, bool addMeshCollider)
    {
        foreach (var t in modelRoot.GetComponentsInChildren<Transform>(true))
        {
            t.gameObject.layer = layer;
        }

        foreach (var r in modelRoot.GetComponentsInChildren<MeshRenderer>(true))
        {
            var srcMats = r.sharedMaterials;
            var dstMats = new Material[srcMats.Length];
            for (int i = 0; i < srcMats.Length; i++)
            {
                string mName = srcMats[i] != null ? srcMats[i].name : string.Empty;
                dstMats[i] = ResolveMappedMaterial(mName, mats);
            }
            r.sharedMaterials = dstMats;

            if (addMeshCollider && r.GetComponent<MeshCollider>() == null)
            {
                r.gameObject.AddComponent<MeshCollider>();
            }
        }
    }

    private static Material ResolveMappedMaterial(string slotName, Dictionary<string, Material> mats)
    {
        if (string.IsNullOrEmpty(slotName)) return mats["Hull_Armor_Dark"];
        if (slotName.Contains("Dark") || slotName.Contains("Chassis")) return mats["Hull_Armor_Dark"];
        if (slotName.Contains("Light") || slotName.Contains("Trim") || slotName.Contains("Plating") || slotName.Contains("Hull")) return mats["Hull_Trim_Light"];
        if (slotName.Contains("Gold") || slotName.Contains("Copper")) return mats["Hull_Accent_Gold"];
        if (slotName.Contains("Cargo") || slotName.Contains("Orange")) return mats["Cargo_Orange"];
        if (slotName.Contains("Window")) return mats["Glow_Window"];
        if (slotName.Contains("Red") || slotName.Contains("Beacon")) return mats["Glow_Red"];
        if (slotName.Contains("Amber")) return mats["Glow_Amber"];
        if (slotName.Contains("Glow") || slotName.Contains("Cyan") || slotName.Contains("Portal") || slotName.Contains("Bridge")) return mats["Glow_Cyan"];
        return mats["Hull_Armor_Dark"];
    }

    private static void PlaceWorldInScene(
        GameObject terraPrefab,
        GameObject gasGiantPrefab,
        GameObject marsPrefab,
        GameObject stationPrefab,
        GameObject gatePrefab,
        GameObject freighterPrefab)
    {
        GameObject oldWorld = GameObject.Find("--- 3D Space World ---");
        if (oldWorld != null) Object.DestroyImmediate(oldWorld);

        var worldRoot = new GameObject("--- 3D Space World ---");

        // 1. Planets (Physical 3D spheres + volumetric atmosphere halos + eclipse rings)
        SpawnWorldPrefab(terraPrefab, worldRoot.transform, "Planet_Terra_Prime", new Vector3(1550f, -320f, 2650f), Quaternion.Euler(14f, 40f, 12f));
        SpawnWorldPrefab(gasGiantPrefab, worldRoot.transform, "Planet_RingedGasGiant", new Vector3(-3150f, 520f, 4200f), Quaternion.Euler(8f, -25f, 10f));
        SpawnWorldPrefab(marsPrefab, worldRoot.transform, "Planet_PyroIV", new Vector3(-1350f, -260f, 1450f), Quaternion.Euler(-10f, 120f, 0f));

        // 2. Orbital Hub Alpha Space Station (defendable centerpiece in Sector 1)
        SpawnWorldPrefab(stationPrefab, worldRoot.transform, "SpaceStation_OrbitalHub", new Vector3(-220f, 35f, 980f), Quaternion.Euler(4f, 22f, -3f));

        // 3. Jump Gate Megastructure (open 280m portal tunnel aligned with convoy arrival vector)
        Vector3 gatePos = new Vector3(240f, 25f, 2150f);
        Quaternion gateRot = Quaternion.LookRotation(new Vector3(0.24f, -0.01f, 1f).normalized, Vector3.up);
        SpawnWorldPrefab(gatePrefab, worldRoot.transform, "Megastructure_Gate", gatePos, gateRot);

        // 4. Escort Convoy Waypoint Route (Spawn -> Station Flyby -> Gate Tunnel -> Warp Extraction)
        var routeRoot = new GameObject("EscortConvoyRoute");
        routeRoot.transform.SetParent(worldRoot.transform, false);
        Vector3[] wpPositions =
        {
            new Vector3(-360f, 25f, 540f),
            new Vector3(-80f, 25f, 1120f),
            new Vector3(160f, 25f, 1820f),
            gatePos,
            gatePos + (gateRot * Vector3.forward * 360f)
        };
        var waypoints = new Transform[wpPositions.Length];
        for (int i = 0; i < wpPositions.Length; i++)
        {
            var wp = new GameObject($"WP_{i + 1}");
            wp.transform.SetParent(routeRoot.transform, false);
            wp.transform.position = wpPositions[i];
            waypoints[i] = wp.transform;
        }

        // 5. Escort Freighter (starts inactive until Mission 12 launches, or active when needed)
        GameObject freighter = SpawnWorldPrefab(freighterPrefab, worldRoot.transform, "EscortFreighter_Aegis", wpPositions[0], Quaternion.LookRotation(wpPositions[1] - wpPositions[0]));
        var escCtrl = freighter.GetComponent<EscortShipController>();
        if (escCtrl != null)
        {
            escCtrl.SetRouteWaypoints(waypoints);
            var soEsc = new SerializedObject(escCtrl);
            var wpProp = soEsc.FindProperty("_routeWaypoints");
            wpProp.arraySize = waypoints.Length;
            for (int i = 0; i < waypoints.Length; i++)
                wpProp.GetArrayElementAtIndex(i).objectReferenceValue = waypoints[i];
            soEsc.ApplyModifiedPropertiesWithoutUndo();
        }
        freighter.SetActive(false);
    }

    private static GameObject SpawnWorldPrefab(GameObject prefab, Transform parent, string name, Vector3 pos, Quaternion rot)
    {
        var inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
        inst.name = name;
        inst.transform.position = pos;
        inst.transform.rotation = rot;
        return inst;
    }

    private static void ConfigureSceneCameraClipPlanes(float farClip)
    {
        foreach (var cam in Object.FindObjectsByType<Camera>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            cam.farClipPlane = Mathf.Max(cam.farClipPlane, farClip);
            EditorUtility.SetDirty(cam);
        }

        foreach (var vcam in Object.FindObjectsByType<CinemachineCamera>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            var lens = vcam.Lens;
            lens.FarClipPlane = Mathf.Max(lens.FarClipPlane, farClip);
            vcam.Lens = lens;
            EditorUtility.SetDirty(vcam);
        }
    }

    private static void EnsureMissionManagerInScene()
    {
        if (Object.FindAnyObjectByType<MissionManager>(FindObjectsInactive.Include) != null) return;
        GameObject mgrs = GameObject.Find("Managers");
        var mm = new GameObject("MissionManager", typeof(MissionManager));
        if (mgrs != null) mm.transform.SetParent(mgrs.transform, false);
    }
}
