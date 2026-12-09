using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Idempotent builder that constructs Star Citizen-grade multi-layered VFX prefabs,
/// materials, and wires Audio + VFX into ShipVisualProfiles, Weapon/Shield prefabs, and active scene ships.
/// Menu: Tools/Star Citizen Upgrade/Build All VFX Prefabs
/// </summary>
public static class VFXPrefabBuilder
{
    private const string VfxRoot = "Assets/_project/VFX";
    private const string MatRoot = "Assets/_project/Materials/VFX";
    private const string MeshRoot = "Assets/_project/Meshes";

    [MenuItem("Tools/Star Citizen Upgrade/Build All VFX Prefabs", false, 101)]
    public static void BuildAll()
    {
        Debug.Log("[VFXPrefabBuilder] BuildAll() STARTED");
        EnsureFolders();

        // Ensure the tapered cone mesh exists (replaces Cylinder primitives)
        var coneMesh = AssetDatabase.LoadAssetAtPath<Mesh>($"{MeshRoot}/SC_EngineTaperedCone.asset");
        if (coneMesh == null)
        {
            Debug.Log("[VFXPrefabBuilder] Generating tapered cone mesh...");
            SC_TaperedConeMesh.Generate();
            coneMesh = AssetDatabase.LoadAssetAtPath<Mesh>($"{MeshRoot}/SC_EngineTaperedCone.asset");
            if (coneMesh == null)
            {
                Debug.LogWarning("[VFXPrefabBuilder] Cone mesh asset not available, using procedural fallback.");
                coneMesh = BuildProceduralConeMesh();
            }
        }

        // Load free downloaded & local textures
        Texture2D flareTex = LoadKenneyTex("flare_01.png");
        Texture2D muzzleTex = LoadKenneyTex("muzzle_02.png");
        Texture2D sparkTex = LoadKenneyTex("spark_05.png");
        Texture2D traceTex = LoadKenneyTex("trace_01.png");
        Texture2D trace02Tex = LoadKenneyTex("trace_02.png");
        Texture2D ringTex = LoadKenneyTex("circle_03.png");
        Texture2D starTex = LoadKenneyTex("star_08.png");
        Texture2D twirlTex = LoadKenneyTex("twirl_02.png");
        Texture2D flame01Tex = LoadKenneyTex("flame_01.png");
        Texture2D flame02Tex = LoadKenneyTex("flame_02.png");
        Texture2D smoke05Tex = LoadKenneyTex("smoke_05.png");
        Texture2D fireFlipbook = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/ThirdParty_Free/Textures/VFXSamples/Fire_7x7.tga");
        Texture2D smokeFlipbook = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/ThirdParty_Free/Textures/VFXSamples/WispySmoke01_8x8.tga");
        Texture2D noiseTex = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/asset_store_package/Vefects/Trails VFX URP/Textures/T_VFX_Noise_01.tga")
                          ?? AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/asset_store_package/Vefects/Free Fire VFX URP/Textures/T_VFX_Noise_01.tga")
                          ?? flareTex;

        // ---- Engine materials (URP shaders, zero magenta) ----
        // Plume cone: Custom/SC_EnginePlume (additive HDR)
        Material matEnginePlume = CreateEnginePlumeMat("SC_Mat_EnginePlume", noiseTex);
        // Heat haze shell: Custom/SC_EngineHeatHaze (distortion)
        Material matEngineHaze = CreateEngineHazeMat("SC_Mat_EngineHeatHaze", noiseTex);
        // Nozzle core glow: additive URP Particles/Unlit
        Material matNozzleGlow = CreateParticleMat("SC_Mat_NozzleGlow", flareTex, new Color(0.35f, 1.5f, 2.8f, 1f), additive: true);
        // HDR plasma trail ribbon: additive URP Particles/Unlit (white-cyan core -> ion blue fade handled by TrailRenderer gradient)
        Material matPlasmaTrail = CreateParticleMat("SC_Mat_PlasmaTrail", traceTex, new Color(0.4f, 1.6f, 3.2f, 1f), additive: true);
        // Ion ember streaks: additive stretch particles
        Material matIonEmber = CreateParticleMat("SC_Mat_IonEmber", sparkTex, new Color(0.6f, 2.0f, 3.5f, 1f), additive: true);

        // ---- Missile materials ----
        // Tight rocket flame core: additive HDR white-amber/cyan
        Material matMissileFlame = CreateParticleMat("SC_Mat_MissileFlame", flame01Tex != null ? flame01Tex : flareTex, new Color(2.8f, 1.6f, 0.5f, 1f), additive: true);
        // Wispy smoke wake: alpha-blended URP Particles/Unlit
        Material matMissileSmoke = CreateParticleMat("SC_Mat_MissileSmoke", smokeFlipbook != null ? smokeFlipbook : smoke05Tex, new Color(0.4f, 0.45f, 0.5f, 0.8f), additive: false);
        // Missile ion core ribbon: additive HDR cyan-white
        Material matMissileTrail = CreateParticleMat("SC_Mat_MissileTrail", trace02Tex != null ? trace02Tex : traceTex, new Color(0.5f, 1.8f, 3.5f, 1f), additive: true);
        // Missile impact materials reused
        Material matFlareCyan = CreateParticleMat("SC_Mat_FlareCyan", flareTex, new Color(0.35f, 1.5f, 2.8f, 1f), additive: true);
        Material matSparkCyan = CreateParticleMat("SC_Mat_SparkCyan", sparkTex, new Color(0.5f, 1.8f, 3.0f, 1f), additive: true);
        Material matSparkHot = CreateParticleMat("SC_Mat_SparkHot", sparkTex, new Color(3.2f, 1.6f, 0.35f, 1f), additive: true);
        Material matRingCyan = CreateParticleMat("SC_Mat_RingCyan", ringTex, new Color(0.3f, 1.6f, 2.6f, 1f), additive: true);
        Material matRingShock = CreateParticleMat("SC_Mat_RingShock", ringTex, new Color(2.8f, 2.0f, 1.1f, 1f), additive: true);
        Material matFireFlip = CreateParticleMat("SC_Mat_FireFlipbook", fireFlipbook != null ? fireFlipbook : flareTex, new Color(2.6f, 1.4f, 0.45f, 1f), additive: true);
        Material matSmokeFlip = CreateParticleMat("SC_Mat_SmokeFlipbook", smokeFlipbook != null ? smokeFlipbook : LoadKenneyTex("smoke_05.png"), new Color(0.35f, 0.38f, 0.42f, 0.72f), additive: false);
        Material matDustStreak = CreateParticleMat("SC_Mat_SpaceDust", traceTex, new Color(0.75f, 0.92f, 1.1f, 0.5f), additive: true);
        Material matMuzzle = CreateParticleMat("SC_Mat_MuzzleBurst", muzzleTex, new Color(2.2f, 2.6f, 3.2f, 1f), additive: true);

        // Build prefabs
        Debug.Log("[VFXPrefabBuilder] About to build engine thruster prefab");
        GameObject engineRig = BuildEngineThrusterPrefab(coneMesh, matEnginePlume, matEngineHaze, matNozzleGlow, matIonEmber, matPlasmaTrail);
        Debug.Log("[VFXPrefabBuilder] Engine thruster prefab built: " + (engineRig != null ? engineRig.name : "NULL"));
        GameObject wingtipPrefab = BuildWingtipTrailPrefab(matPlasmaTrail);
        GameObject muzzlePrefab = BuildMuzzleFlashPrefab(matMuzzle, matFlareCyan, matSparkCyan);
        GameObject shieldImpactPrefab = BuildShieldImpactPrefab(matRingCyan, matSparkCyan, matFlareCyan, twirlTex);
        GameObject hullImpactPrefab = BuildHullImpactPrefab(matSparkHot, matSmokeFlip, matFlareCyan);
        GameObject missilePlumePrefab = BuildMissilePlumePrefab(matMissileFlame, matMissileSmoke, matMissileTrail, matFlareCyan, matSparkCyan);
        GameObject missileExplosionPrefab = BuildMissileExplosionPrefab(matFireFlip, matSmokeFlip, matSparkHot, matRingShock, matFlareCyan);
        GameObject shieldBreakPrefab = BuildShieldBreakPrefab(matRingCyan, matSparkCyan);
        GameObject spaceDustPrefab = BuildSpaceDustPrefab(matDustStreak);

        // Upgrade existing weapon & shield prefabs
        UpgradeExistingPrefabs(shieldImpactPrefab, hullImpactPrefab, missilePlumePrefab, missileExplosionPrefab, shieldBreakPrefab);

        // Build/Update Visual Profiles (Player + Enemy) & wire Audio
        ShipVisualProfile playerProfile = EnsureAndWireVisualProfile(
            "Assets/_project/Data/Player_VisualProfile.asset",
            isPlayer: true,
            muzzlePrefab, shieldImpactPrefab, hullImpactPrefab, missilePlumePrefab, missileExplosionPrefab,
            engineRig, wingtipPrefab, shieldImpactPrefab, shieldBreakPrefab);

        ShipVisualProfile enemyProfile = EnsureAndWireVisualProfile(
            "Assets/_project/Data/Enemy_VisualProfile.asset",
            isPlayer: false,
            muzzlePrefab, shieldImpactPrefab, hullImpactPrefab, missilePlumePrefab, missileExplosionPrefab,
            engineRig, wingtipPrefab, shieldImpactPrefab, shieldBreakPrefab);

        // Wire active scene objects cleanly
        WireActiveScene(playerProfile, enemyProfile, spaceDustPrefab, engineRig);

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log("[VFXPrefabBuilder] Built and wired all Star Citizen-grade VFX prefabs, materials, audio clips, and scene rigs.");
    }

    private static void EnsureFolders()
    {
        string[] folders =
        {
            "Assets/_project/VFX",
            "Assets/_project/VFX/Engine",
            "Assets/_project/VFX/Blaster",
            "Assets/_project/VFX/Missile",
            "Assets/_project/VFX/Shield",
            "Assets/_project/VFX/Camera",
            "Assets/_project/Materials",
            "Assets/_project/Materials/VFX",
            "Assets/_project/Meshes"
        };
        foreach (string f in folders)
        {
            if (!AssetDatabase.IsValidFolder(f))
            {
                string parent = Path.GetDirectoryName(f).Replace("\\", "/");
                string leaf = Path.GetFileName(f);
                AssetDatabase.CreateFolder(parent, leaf);
            }
        }
    }

    private static Texture2D LoadKenneyTex(string fileName)
    {
        return AssetDatabase.LoadAssetAtPath<Texture2D>($"Assets/ThirdParty_Free/Textures/KenneyParticles/kenney-particle-pack-master/addons/kenney_particle_pack/{fileName}");
    }

    // ---- Material builders (all URP shaders, zero magenta) ----

    private static Material CreateParticleMat(string matName, Texture2D tex, Color tint, bool additive)
    {
        string path = $"{MatRoot}/{matName}.mat";
        Shader shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
        if (shader == null) shader = Shader.Find("Universal Render Pipeline/Unlit");

        Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat == null)
        {
            mat = new Material(shader);
            AssetDatabase.CreateAsset(mat, path);
        }
        else
        {
            mat.shader = shader;
        }

        mat.SetFloat("_Surface", 1f); // Transparent
        mat.SetFloat("_Blend", additive ? 2f : 0f); // 2 = Additive, 0 = Alpha
        mat.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
        mat.SetInt("_DstBlend", (int)(additive ? BlendMode.One : BlendMode.OneMinusSrcAlpha));
        mat.SetInt("_ZWrite", 0);
        mat.SetInt("_Cull", 0);
        mat.SetFloat("_ColorMode", 0f);
        if (tex != null) mat.SetTexture("_BaseMap", tex);
        mat.SetColor("_BaseColor", tint);
        mat.SetColor("_EmissionColor", tint);
        mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        if (additive) mat.EnableKeyword("_ALPHAPREMULTIPLY_ON");
        mat.renderQueue = 3000;
        EditorUtility.SetDirty(mat);
        return mat;
    }

    private static Material CreateEnginePlumeMat(string matName, Texture2D noiseTex)
    {
        string path = $"{MatRoot}/{matName}.mat";
        Shader shader = Shader.Find("Custom/SC_EnginePlume");
        if (shader == null)
        {
            Debug.LogError($"[VFXPrefabBuilder] Shader 'Custom/SC_EnginePlume' not found!");
            return CreateParticleMat(matName, noiseTex, Color.white, additive: true);
        }

        Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat == null)
        {
            mat = new Material(shader);
            AssetDatabase.CreateAsset(mat, path);
        }
        else
        {
            mat.shader = shader;
        }

        mat.SetColor("_CoreColor", new Color(1.2f, 2.2f, 4.0f, 1f));
        mat.SetColor("_OuterColor", new Color(0.05f, 0.45f, 1.6f, 1f));
        mat.SetColor("_BoostColor", new Color(0.45f, 0.85f, 4.5f, 1f));
        mat.SetTexture("_NoiseTex", noiseTex != null ? noiseTex : Texture2D.whiteTexture);
        mat.SetFloat("_Throttle", 0.5f);
        mat.SetFloat("_Afterburner", 0f);
        mat.SetFloat("_ScrollSpeed", 8f);
        mat.SetFloat("_DiamondCount", 6f);
        mat.SetFloat("_FresnelEdge", 1.8f);
        mat.SetFloat("_StreakIntensity", 1.2f);
        mat.SetFloat("_Surface", 1f);
        mat.SetFloat("_Blend", 2f); // Additive
        mat.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
        mat.SetInt("_DstBlend", (int)BlendMode.One);
        mat.SetInt("_ZWrite", 0);
        mat.SetInt("_Cull", 0);
        mat.renderQueue = 3000;
        EditorUtility.SetDirty(mat);
        return mat;
    }

    private static Material CreateEngineHazeMat(string matName, Texture2D noiseTex)
    {
        string path = $"{MatRoot}/{matName}.mat";
        Shader shader = Shader.Find("Custom/SC_EngineHeatHaze");
        if (shader == null)
        {
            Debug.LogError($"[VFXPrefabBuilder] Shader 'Custom/SC_EngineHeatHaze' not found!");
            return CreateParticleMat(matName, noiseTex, Color.white, additive: false);
        }

        Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat == null)
        {
            mat = new Material(shader);
            AssetDatabase.CreateAsset(mat, path);
        }
        else
        {
            mat.shader = shader;
        }

        mat.SetTexture("_NoiseTex", noiseTex != null ? noiseTex : Texture2D.whiteTexture);
        mat.SetFloat("_DistortionStrength", 0.04f);
        mat.SetFloat("_ScrollSpeed", 4.5f);
        mat.SetFloat("_MaskFade", 2.0f);
        mat.SetFloat("_Intensity", 1.5f);
        mat.SetFloat("_Surface", 1f);
        mat.SetFloat("_Blend", 0f); // Alpha
        mat.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
        mat.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
        mat.SetInt("_ZWrite", 0);
        mat.SetInt("_Cull", 0);
        mat.renderQueue = 3000;
        EditorUtility.SetDirty(mat);
        return mat;
    }

    // ---- Prefab builders ----

    // Fallback procedural tapered cone mesh (open-ended, no caps) if asset generation fails
    private static Mesh BuildProceduralConeMesh()
    {
        int radialSegments = 24;
        int lengthSegments = 4;
        int rings = lengthSegments + 1;
        int vertsPerRing = radialSegments;
        int vertexCount = rings * vertsPerRing;

        Vector3[] vertices = new Vector3[vertexCount];
        Vector3[] normals = new Vector3[vertexCount];
        Vector2[] uvs = new Vector2[vertexCount];

        float radiusNozzle = 0.18f;
        float radiusTail = 0.75f;
        float length = 2.6f;

        for (int ring = 0; ring < rings; ring++)
        {
            float t = ring / (float)lengthSegments;
            float radius = Mathf.Lerp(radiusNozzle, radiusTail, t);
            float z = t * length;
            float v = t;

            for (int seg = 0; seg < radialSegments; seg++)
            {
                float angle = seg * (2f * Mathf.PI / radialSegments);
                float x = Mathf.Cos(angle) * radius;
                float y = Mathf.Sin(angle) * radius;
                int idx = ring * vertsPerRing + seg;

                vertices[idx] = new Vector3(x, y, z);
                uvs[idx] = new Vector2(seg / (float)radialSegments, v);

                float nx = Mathf.Cos(angle);
                float ny = Mathf.Sin(angle);
                float taper = (radiusTail - radiusNozzle) / length;
                float nz = taper;
                normals[idx] = new Vector3(nx, ny, nz).normalized;
            }
        }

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

                triangles[triIdx++] = v00;
                triangles[triIdx++] = v10;
                triangles[triIdx++] = v01;

                triangles[triIdx++] = v01;
                triangles[triIdx++] = v10;
                triangles[triIdx++] = v11;
            }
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

        var mesh = new Mesh { name = "SC_EngineTaperedCone_Procedural" };
        mesh.vertices = vertices;
        mesh.normals = normals;
        mesh.uv = uvs;
        mesh.triangles = triangles;
        mesh.RecalculateBounds();
        return mesh;
    }

    private static GameObject BuildEngineThrusterPrefab(Mesh coneMesh, Material matPlume, Material matHaze, Material matNozzleGlow, Material matIonEmber, Material matPlasmaTrail)
    {
        Debug.Log("[VFXPrefabBuilder] BuildEngineThrusterPrefab STARTED, coneMesh=" + (coneMesh != null ? coneMesh.name : "NULL"));
        string path = $"{VfxRoot}/Engine/SC_EngineThrusterRig.prefab";
        var root = new GameObject("SC_EngineThrusterRig");
        var ctrl = root.AddComponent<SC_EngineVfxController>();

        // 1. Plume cone - open tapered cone mesh (replaces Cylinder)
        var plumeGo = new GameObject("PlumeCone");
        plumeGo.transform.SetParent(root.transform, false);
        plumeGo.transform.localPosition = new Vector3(0f, 0f, -1.6f);
        plumeGo.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
        plumeGo.transform.localScale = new Vector3(1.0f, 1.0f, 1.0f);
        var plumeMf = plumeGo.AddComponent<MeshFilter>();
        if (coneMesh != null) plumeMf.sharedMesh = coneMesh;
        var plumeRenderer = plumeGo.AddComponent<MeshRenderer>();
        if (matPlume != null) plumeRenderer.sharedMaterial = matPlume;
        plumeRenderer.shadowCastingMode = ShadowCastingMode.Off;
        plumeRenderer.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
        plumeRenderer.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;

        // 2. Heat haze outer shell - open tapered cone mesh (slightly larger)
        var hazeGo = new GameObject("HeatHazeShell");
        hazeGo.transform.SetParent(root.transform, false);
        hazeGo.transform.localPosition = new Vector3(0f, 0f, -2.0f);
        hazeGo.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
        hazeGo.transform.localScale = new Vector3(1.3f, 1.3f, 1.25f);
        var hazeMf = hazeGo.AddComponent<MeshFilter>();
        if (coneMesh != null) hazeMf.sharedMesh = coneMesh;
        var hazeRenderer = hazeGo.AddComponent<MeshRenderer>();
        if (matHaze != null) hazeRenderer.sharedMaterial = matHaze;
        hazeRenderer.shadowCastingMode = ShadowCastingMode.Off;
        hazeRenderer.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
        hazeRenderer.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;

        // 3. Nozzle core glow quad
        var glowGo = GameObject.CreatePrimitive(PrimitiveType.Quad);
        glowGo.name = "NozzleCoreGlow";
        glowGo.transform.SetParent(root.transform, false);
        Object.DestroyImmediate(glowGo.GetComponent<Collider>());
        glowGo.transform.localPosition = new Vector3(0f, 0f, -0.12f);
        glowGo.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
        glowGo.transform.localScale = Vector3.one * 1.0f;
        var glowRenderer = glowGo.GetComponent<MeshRenderer>();
        glowRenderer.sharedMaterial = matNozzleGlow;
        glowRenderer.shadowCastingMode = ShadowCastingMode.Off;

        // 4. Ion particles (high-velocity streaky embers)
        var psGo = new GameObject("IonParticles");
        psGo.transform.SetParent(root.transform, false);
        psGo.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
        var ps = psGo.AddComponent<ParticleSystem>();
        var main = ps.main;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.15f, 0.35f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(15f, 30f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.06f, 0.14f);
        main.startColor = new Color(0.4f, 0.9f, 1f, 1f);
        main.gravityModifier = 0f;
        main.maxParticles = 200;
        var emission = ps.emission;
        emission.rateOverTime = 60f;
        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Cone;
        shape.angle = 6f;
        shape.radius = 0.18f;
        shape.position = new Vector3(0f, 0f, -0.2f);
        var velocity = ps.velocityOverLifetime;
        velocity.enabled = true;
        velocity.space = ParticleSystemSimulationSpace.World;
        velocity.y = new ParticleSystem.MinMaxCurve(0f, -2f); // slight downward drift
        var noise = ps.noise;
        noise.enabled = true;
        noise.strength = 0.5f;
        noise.frequency = 0.5f;
        var psr = psGo.GetComponent<ParticleSystemRenderer>();
        psr.renderMode = ParticleSystemRenderMode.Stretch;
        psr.lengthScale = 4.0f;
        psr.velocityScale = 0.4f;
        psr.sharedMaterial = matIonEmber;
        psr.shadowCastingMode = ShadowCastingMode.Off;

        // 5. Ion ember streaks (secondary burstier embers for afterburner)
        var emberGo = new GameObject("IonEmberStreaks");
        emberGo.transform.SetParent(root.transform, false);
        emberGo.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
        var emberPs = emberGo.AddComponent<ParticleSystem>();
        var eMain = emberPs.main;
        eMain.simulationSpace = ParticleSystemSimulationSpace.World;
        eMain.startLifetime = new ParticleSystem.MinMaxCurve(0.08f, 0.2f);
        eMain.startSpeed = new ParticleSystem.MinMaxCurve(25f, 50f);
        eMain.startSize = new ParticleSystem.MinMaxCurve(0.04f, 0.1f);
        eMain.startColor = new Color(0.8f, 1f, 1f, 1f);
        eMain.maxParticles = 100;
        var eEmission = emberPs.emission;
        eEmission.rateOverTime = 0f;
        eEmission.SetBursts(new[] { new ParticleSystem.Burst(0f, 0) }); // driven by controller via afterburner
        var eShape = emberPs.shape;
        eShape.shapeType = ParticleSystemShapeType.Cone;
        eShape.angle = 10f;
        eShape.radius = 0.22f;
        var eNoise = emberPs.noise;
        eNoise.enabled = true;
        eNoise.strength = 1.0f;
        var ePsr = emberGo.GetComponent<ParticleSystemRenderer>();
        ePsr.renderMode = ParticleSystemRenderMode.Stretch;
        ePsr.lengthScale = 5.0f;
        ePsr.velocityScale = 0.6f;
        ePsr.sharedMaterial = matIonEmber;
        ePsr.shadowCastingMode = ShadowCastingMode.Off;

        // 6. Trail ribbon - silky high-res tapered HDR plasma trail
        var trGo = new GameObject("EngineRibbon");
        trGo.transform.SetParent(root.transform, false);
        var tr = trGo.AddComponent<TrailRenderer>();
        tr.time = 0.5f;
        tr.minVertexDistance = 0.1f; // <= 0.15 for smooth silky trails
        tr.widthMultiplier = 0.35f;
        tr.widthCurve = new AnimationCurve(
            new Keyframe(0f, 1.0f),
            new Keyframe(0.3f, 1.0f),
            new Keyframe(1f, 0f)
        );
        tr.shadowCastingMode = ShadowCastingMode.Off;
        tr.sharedMaterial = matPlasmaTrail;
        // HDR gradient: bright white-cyan core -> deep ion blue fade -> 0 alpha
        var grad = new Gradient();
        grad.SetKeys(
            new[] {
                new GradientColorKey(new Color(0.7f, 1f, 1f), 0f),   // white-cyan core at head
                new GradientColorKey(new Color(0.2f, 0.6f, 1f), 0.5f), // ion blue mid
                new GradientColorKey(new Color(0.05f, 0.25f, 0.6f), 0.9f) // deep blue tail
            },
            new[] {
                new GradientAlphaKey(0.95f, 0f),
                new GradientAlphaKey(0.5f, 0.6f),
                new GradientAlphaKey(0f, 1f)
            }
        );
        tr.colorGradient = grad;
        tr.emitting = false;
        tr.numCapVertices = 8;
        tr.generateLightingData = true;

        // 7. Dynamic aft bounce point light
        var lightGo = new GameObject("AftBounceLight");
        lightGo.transform.SetParent(root.transform, false);
        lightGo.transform.localPosition = new Vector3(0f, 0.2f, -1.2f);
        var ptLight = lightGo.AddComponent<Light>();
        ptLight.type = LightType.Point;
        ptLight.color = new Color(0.25f, 0.75f, 1f, 1f);
        ptLight.intensity = 4f;
        ptLight.range = 14f;
        ptLight.shadows = LightShadows.None;

        // Wire controller serialized fields
        var so = new SerializedObject(ctrl);
        so.FindProperty("_plumeRenderer").objectReferenceValue = plumeRenderer;
        so.FindProperty("_heatHazeRenderer").objectReferenceValue = hazeRenderer;
        so.FindProperty("_nozzleGlowRenderer").objectReferenceValue = glowRenderer;
        so.FindProperty("_ionParticles").objectReferenceValue = ps;
        so.FindProperty("_trailRibbon").objectReferenceValue = tr;
        so.FindProperty("_aftPointLight").objectReferenceValue = ptLight;
        so.ApplyModifiedPropertiesWithoutUndo();

        var prefab = PrefabUtility.SaveAsPrefabAsset(root, path);
        if (prefab == null)
            Debug.LogError("[VFXPrefabBuilder] SaveAsPrefabAsset RETURNED NULL for EngineThrusterRig at " + path);
        else
            Debug.Log("[VFXPrefabBuilder] EngineThrusterRig prefab SAVED at " + path);
        AssetDatabase.SaveAssets();
        Object.DestroyImmediate(root);
        return prefab;
    }

    private static GameObject BuildWingtipTrailPrefab(Material matRibbon)
    {
        string path = $"{VfxRoot}/Engine/SC_WingtipTrail.prefab";
        var root = new GameObject("SC_WingtipTrail");
        var tr = root.AddComponent<TrailRenderer>();
        tr.time = 0.5f;
        tr.minVertexDistance = 0.08f; // crisp, thin, smooth
        tr.widthMultiplier = 0.07f; // thin aerodynamic line
        tr.widthCurve = new AnimationCurve(
            new Keyframe(0f, 1.0f),
            new Keyframe(0.5f, 0.6f),
            new Keyframe(1f, 0f)
        );
        tr.shadowCastingMode = ShadowCastingMode.Off;
        tr.sharedMaterial = matRibbon;
        tr.emitting = false;
        tr.numCapVertices = 6;
        tr.generateLightingData = true;
        var prefab = PrefabUtility.SaveAsPrefabAsset(root, path);
        Object.DestroyImmediate(root);
        return prefab;
    }

    private static GameObject BuildMuzzleFlashPrefab(Material matMuzzle, Material matFlare, Material matSpark)
    {
        string path = $"{VfxRoot}/Blaster/SC_BlasterMuzzleFlash.prefab";
        var root = new GameObject("SC_BlasterMuzzleFlash");

        var burstGo = new GameObject("FlashBurst");
        burstGo.transform.SetParent(root.transform, false);
        var ps = burstGo.AddComponent<ParticleSystem>();
        var main = ps.main;
        main.duration = 0.25f;
        main.loop = false;
        main.startLifetime = 0.08f;
        main.startSpeed = 0f;
        main.startSize = new ParticleSystem.MinMaxCurve(1.4f, 2.2f);
        main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        var em = ps.emission;
        em.SetBursts(new[] { new ParticleSystem.Burst(0f, 2) });
        em.rateOverTime = 0f;
        var psr = burstGo.GetComponent<ParticleSystemRenderer>();
        psr.sharedMaterial = matMuzzle;

        var sparkGo = new GameObject("MuzzleSparks");
        sparkGo.transform.SetParent(root.transform, false);
        var psS = sparkGo.AddComponent<ParticleSystem>();
        var mS = psS.main;
        mS.duration = 0.25f;
        mS.loop = false;
        mS.startLifetime = new ParticleSystem.MinMaxCurve(0.08f, 0.18f);
        mS.startSpeed = new ParticleSystem.MinMaxCurve(18f, 38f);
        mS.startSize = new ParticleSystem.MinMaxCurve(0.08f, 0.2f);
        var emS = psS.emission;
        emS.SetBursts(new[] { new ParticleSystem.Burst(0f, 8) });
        emS.rateOverTime = 0f;
        var shS = psS.shape;
        shS.shapeType = ParticleSystemShapeType.Cone;
        shS.angle = 22f;
        shS.radius = 0.05f;
        var psrS = sparkGo.GetComponent<ParticleSystemRenderer>();
        psrS.renderMode = ParticleSystemRenderMode.Stretch;
        psrS.lengthScale = 3f;
        psrS.sharedMaterial = matSpark;

        var prefab = PrefabUtility.SaveAsPrefabAsset(root, path);
        Object.DestroyImmediate(root);
        return prefab;
    }

    private static GameObject BuildShieldImpactPrefab(Material matRing, Material matSpark, Material matFlare, Texture2D twirlTex)
    {
        string path = $"{VfxRoot}/Shield/SC_ShieldHitRipple.prefab";
        var root = new GameObject("SC_ShieldHitRipple");

        var ringGo = new GameObject("RippleRing");
        ringGo.transform.SetParent(root.transform, false);
        var psR = ringGo.AddComponent<ParticleSystem>();
        var mR = psR.main;
        mR.duration = 0.6f; mR.loop = false; mR.startLifetime = 0.45f; mR.startSpeed = 0f; mR.startSize = 1f;
        var solR = psR.sizeOverLifetime; solR.enabled = true;
        solR.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.5f), new Keyframe(1f, 4.5f)));
        var colR = psR.colorOverLifetime; colR.enabled = true;
        var grad = new Gradient();
        grad.SetKeys(
            new[] { new GradientColorKey(new Color(0.5f, 1f, 1f), 0f), new GradientColorKey(new Color(0.1f, 0.6f, 1f), 1f) },
            new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0f, 1f) });
        colR.color = grad;
        var emR = psR.emission; emR.SetBursts(new[] { new ParticleSystem.Burst(0f, 1) }); emR.rateOverTime = 0f;
        var psrR = ringGo.GetComponent<ParticleSystemRenderer>();
        psrR.renderMode = ParticleSystemRenderMode.Billboard;
        psrR.sharedMaterial = matRing;

        var spGo = new GameObject("PlasmaSparks");
        spGo.transform.SetParent(root.transform, false);
        var psS = spGo.AddComponent<ParticleSystem>();
        var mS = psS.main;
        mS.duration = 0.6f; mS.loop = false; mS.startLifetime = new ParticleSystem.MinMaxCurve(0.2f, 0.45f);
        mS.startSpeed = new ParticleSystem.MinMaxCurve(12f, 28f);
        mS.startSize = new ParticleSystem.MinMaxCurve(0.12f, 0.3f);
        var emS = psS.emission; emS.SetBursts(new[] { new ParticleSystem.Burst(0f, 18) }); emS.rateOverTime = 0f;
        var shS = psS.shape; shS.shapeType = ParticleSystemShapeType.Hemisphere; shS.radius = 0.25f;
        var psrS = spGo.GetComponent<ParticleSystemRenderer>();
        psrS.renderMode = ParticleSystemRenderMode.Stretch; psrS.lengthScale = 3.5f;
        psrS.sharedMaterial = matSpark;

        var flGo = new GameObject("CoreFlash");
        flGo.transform.SetParent(root.transform, false);
        var psF = flGo.AddComponent<ParticleSystem>();
        var mF = psF.main;
        mF.duration = 0.3f; mF.loop = false; mF.startLifetime = 0.16f; mF.startSpeed = 0f; mF.startSize = 2.6f;
        var emF = psF.emission; emF.SetBursts(new[] { new ParticleSystem.Burst(0f, 1) }); emF.rateOverTime = 0f;
        flGo.GetComponent<ParticleSystemRenderer>().sharedMaterial = matFlare;

        var prefab = PrefabUtility.SaveAsPrefabAsset(root, path);
        Object.DestroyImmediate(root);
        return prefab;
    }

    private static GameObject BuildHullImpactPrefab(Material matSparkHot, Material matSmoke, Material matFlare)
    {
        string path = $"{VfxRoot}/Blaster/SC_BlasterImpactHull.prefab";
        var root = new GameObject("SC_BlasterImpactHull");

        var spGo = new GameObject("ArmorSparks");
        spGo.transform.SetParent(root.transform, false);
        var psS = spGo.AddComponent<ParticleSystem>();
        var mS = psS.main;
        mS.duration = 0.7f; mS.loop = false; mS.startLifetime = new ParticleSystem.MinMaxCurve(0.25f, 0.6f);
        mS.startSpeed = new ParticleSystem.MinMaxCurve(14f, 36f);
        mS.startSize = new ParticleSystem.MinMaxCurve(0.1f, 0.28f);
        var emS = psS.emission; emS.SetBursts(new[] { new ParticleSystem.Burst(0f, 22) }); emS.rateOverTime = 0f;
        var shS = psS.shape; shS.shapeType = ParticleSystemShapeType.Hemisphere; shS.radius = 0.2f;
        var psrS = spGo.GetComponent<ParticleSystemRenderer>();
        psrS.renderMode = ParticleSystemRenderMode.Stretch; psrS.lengthScale = 3.8f;
        psrS.sharedMaterial = matSparkHot;

        var smGo = new GameObject("HullSmoke");
        smGo.transform.SetParent(root.transform, false);
        var psM = smGo.AddComponent<ParticleSystem>();
        var mM = psM.main;
        mM.duration = 1f; mM.loop = false; mM.startLifetime = new ParticleSystem.MinMaxCurve(0.6f, 1.1f);
        mM.startSpeed = new ParticleSystem.MinMaxCurve(2f, 6f);
        mM.startSize = new ParticleSystem.MinMaxCurve(1.4f, 2.6f);
        var emM = psM.emission; emM.SetBursts(new[] { new ParticleSystem.Burst(0f, 5) }); emM.rateOverTime = 0f;
        var tsa = psM.textureSheetAnimation; tsa.enabled = true; tsa.numTilesX = 8; tsa.numTilesY = 8;
        smGo.GetComponent<ParticleSystemRenderer>().sharedMaterial = matSmoke;

        var flGo = new GameObject("ArmorFlash");
        flGo.transform.SetParent(root.transform, false);
        var psF = flGo.AddComponent<ParticleSystem>();
        var mF = psF.main;
        mF.duration = 0.25f; mF.loop = false; mF.startLifetime = 0.12f; mF.startSpeed = 0f; mF.startSize = 2.4f;
        mF.startColor = new Color(1f, 0.7f, 0.35f, 1f);
        var emF = psF.emission; emF.SetBursts(new[] { new ParticleSystem.Burst(0f, 1) }); emF.rateOverTime = 0f;
        flGo.GetComponent<ParticleSystemRenderer>().sharedMaterial = matFlare;

        var prefab = PrefabUtility.SaveAsPrefabAsset(root, path);
        Object.DestroyImmediate(root);
        return prefab;
    }

    private static GameObject BuildMissilePlumePrefab(Material matFlame, Material matSmoke, Material matTrail, Material matFlare, Material matSpark)
    {
        string path = $"{VfxRoot}/Missile/SC_MissilePlume.prefab";
        var root = new GameObject("SC_MissilePlume");
        root.AddComponent<SC_DetachableTrail>();

        // 1. Tight rocket thruster flame core cone (blinding white-amber/cyan)
        var fireGo = new GameObject("RocketFlameCore");
        fireGo.transform.SetParent(root.transform, false);
        fireGo.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
        var psF = fireGo.AddComponent<ParticleSystem>();
        var mF = psF.main;
        mF.simulationSpace = ParticleSystemSimulationSpace.World;
        mF.startLifetime = new ParticleSystem.MinMaxCurve(0.18f, 0.32f);
        mF.startSpeed = new ParticleSystem.MinMaxCurve(14f, 24f);
        mF.startSize = new ParticleSystem.MinMaxCurve(0.6f, 1.2f);
        mF.startColor = new Color(1f, 0.9f, 0.7f, 1f); // white-amber
        mF.maxParticles = 120;
        var emF = psF.emission; emF.rateOverTime = 70f;
        var shF = psF.shape;
        shF.shapeType = ParticleSystemShapeType.Cone;
        shF.angle = 14f;
        shF.radius = 0.14f;
        shF.position = new Vector3(0f, 0f, -0.3f);
        var velF = psF.velocityOverLifetime;
        velF.enabled = true;
        velF.space = ParticleSystemSimulationSpace.World;
        velF.z = new ParticleSystem.MinMaxCurve(-2f, -6f); // slight backward drift
        var psrF = fireGo.GetComponent<ParticleSystemRenderer>();
        psrF.renderMode = ParticleSystemRenderMode.Billboard;
        psrF.sharedMaterial = matFlame;
        psrF.shadowCastingMode = ShadowCastingMode.Off;

        // 2. Wispy smoke corkscrew / billowing trail (world space, smooth dissolve)
        var smokeGo = new GameObject("SmokeWake");
        smokeGo.transform.SetParent(root.transform, false);
        smokeGo.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
        var psS = smokeGo.AddComponent<ParticleSystem>();
        var mS = psS.main;
        mS.simulationSpace = ParticleSystemSimulationSpace.World;
        mS.startLifetime = new ParticleSystem.MinMaxCurve(1.4f, 2.6f);
        mS.startSpeed = new ParticleSystem.MinMaxCurve(1f, 3f);
        mS.startSize = new ParticleSystem.MinMaxCurve(0.8f, 1.6f);
        mS.startColor = new Color(0.5f, 0.55f, 0.6f, 0.9f);
        mS.gravityModifier = 0f;
        mS.maxParticles = 80;
        var emS = psS.emission; emS.rateOverTime = 35f;
        var shS = psS.shape;
        shS.shapeType = ParticleSystemShapeType.Cone;
        shS.angle = 10f;
        shS.radius = 0.1f;
        shS.position = new Vector3(0f, 0f, -0.5f);
        var solS = psS.sizeOverLifetime; solS.enabled = true;
        solS.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.3f), new Keyframe(1f, 3.5f)));
        var colS = psS.colorOverLifetime; colS.enabled = true;
        var sGrad = new Gradient();
        sGrad.SetKeys(
            new[] {
                new GradientColorKey(new Color(0.7f, 0.65f, 0.6f), 0f),    // hot smoke
                new GradientColorKey(new Color(0.35f, 0.4f, 0.45f), 0.4f), // cooling
                new GradientColorKey(new Color(0.15f, 0.18f, 0.22f), 0.8f) // dark vapor
            },
            new[] {
                new GradientAlphaKey(0.75f, 0f),
                new GradientAlphaKey(0.35f, 0.5f),
                new GradientAlphaKey(0f, 1f) // smooth dissolve to 0, no pop
            }
        );
        colS.color = sGrad;
        var rotS = psS.rotationOverLifetime; rotS.enabled = true;
        rotS.z = new ParticleSystem.MinMaxCurve(0f, 90f); // soft rotation
        var noiseS = psS.noise; noiseS.enabled = true; noiseS.strength = 0.3f; noiseS.frequency = 0.4f;
        var tsaS = psS.textureSheetAnimation; tsaS.enabled = true; tsaS.numTilesX = 8; tsaS.numTilesY = 8; tsaS.frameOverTime = new ParticleSystem.MinMaxCurve(0f, 1f);
        var psrS = smokeGo.GetComponent<ParticleSystemRenderer>();
        psrS.sharedMaterial = matSmoke;
        psrS.shadowCastingMode = ShadowCastingMode.Off;

        // 3. Ultra-crisp tapered HDR vapor/ion core ribbon (TrailRenderer + SC_DetachableTrail compatible)
        var trGo = new GameObject("IonCoreTrail");
        trGo.transform.SetParent(root.transform, false);
        var tr = trGo.AddComponent<TrailRenderer>();
        tr.time = 0.8f;
        tr.minVertexDistance = 0.05f;
        tr.widthMultiplier = 0.25f;
        tr.widthCurve = new AnimationCurve(
            new Keyframe(0f, 1.0f),
            new Keyframe(0.4f, 0.7f),
            new Keyframe(1f, 0f)
        );
        tr.startColor = new Color(0.6f, 1f, 1f, 0.95f);   // cyan-white head
        tr.endColor = new Color(0.1f, 0.3f, 0.7f, 0f);     // deep ion blue fade to 0
        tr.shadowCastingMode = ShadowCastingMode.Off;
        tr.sharedMaterial = matTrail;
        tr.numCapVertices = 8;
        tr.generateLightingData = true;

        var prefab = PrefabUtility.SaveAsPrefabAsset(root, path);
        Object.DestroyImmediate(root);
        return prefab;
    }

    private static GameObject BuildMissileExplosionPrefab(Material matFireFlip, Material matSmokeFlip, Material matSparkHot, Material matRingShock, Material matFlare)
    {
        string path = $"{VfxRoot}/Missile/SC_MissileExplosion.prefab";
        var root = new GameObject("SC_MissileExplosion");

        var flashGo = new GameObject("CoreFlash");
        flashGo.transform.SetParent(root.transform, false);
        var psFl = flashGo.AddComponent<ParticleSystem>();
        var mFl = psFl.main;
        mFl.duration = 1f; mFl.loop = false; mFl.startLifetime = 0.32f; mFl.startSpeed = 0f; mFl.startSize = 26f;
        mFl.startColor = new Color(0.85f, 0.95f, 1.2f, 1f);
        var emFl = psFl.emission; emFl.SetBursts(new[] { new ParticleSystem.Burst(0f, 2) }); emFl.rateOverTime = 0f;
        flashGo.GetComponent<ParticleSystemRenderer>().sharedMaterial = matFlare;

        var ringGo = new GameObject("ShockwaveRing");
        ringGo.transform.SetParent(root.transform, false);
        var psR = ringGo.AddComponent<ParticleSystem>();
        var mR = psR.main;
        mR.duration = 1f; mR.loop = false; mR.startLifetime = 0.65f; mR.startSpeed = 0f; mR.startSize = 2f;
        var solR = psR.sizeOverLifetime; solR.enabled = true;
        solR.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.2f), new Keyframe(1f, 18f)));
        var colR = psR.colorOverLifetime; colR.enabled = true;
        var rGrad = new Gradient();
        rGrad.SetKeys(
            new[] { new GradientColorKey(new Color(1f, 0.85f, 0.55f), 0f), new GradientColorKey(new Color(1f, 0.4f, 0.1f), 1f) },
            new[] { new GradientAlphaKey(0.9f, 0f), new GradientAlphaKey(0f, 1f) });
        colR.color = rGrad;
        var emR = psR.emission; emR.SetBursts(new[] { new ParticleSystem.Burst(0f, 1) }); emR.rateOverTime = 0f;
        ringGo.GetComponent<ParticleSystemRenderer>().sharedMaterial = matRingShock;

        var fireGo = new GameObject("FireballPlume");
        fireGo.transform.SetParent(root.transform, false);
        var psF = fireGo.AddComponent<ParticleSystem>();
        var mF = psF.main;
        mF.duration = 2f; mF.loop = false; mF.startLifetime = new ParticleSystem.MinMaxCurve(0.8f, 1.5f);
        mF.startSpeed = new ParticleSystem.MinMaxCurve(4f, 18f);
        mF.startSize = new ParticleSystem.MinMaxCurve(7f, 14f);
        mF.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        var emF = psF.emission; emF.SetBursts(new[] { new ParticleSystem.Burst(0f, 16) }); emF.rateOverTime = 0f;
        var shF = psF.shape; shF.shapeType = ParticleSystemShapeType.Sphere; shF.radius = 2f;
        var tsaF = psF.textureSheetAnimation; tsaF.enabled = true; tsaF.numTilesX = 7; tsaF.numTilesY = 7;
        fireGo.GetComponent<ParticleSystemRenderer>().sharedMaterial = matFireFlip;

        var smokeGo = new GameObject("BillowingSmoke");
        smokeGo.transform.SetParent(root.transform, false);
        var psS = smokeGo.AddComponent<ParticleSystem>();
        var mS = psS.main;
        mS.duration = 3.5f; mS.loop = false; mS.startLifetime = new ParticleSystem.MinMaxCurve(1.8f, 3.2f);
        mS.startSpeed = new ParticleSystem.MinMaxCurve(3f, 14f);
        mS.startSize = new ParticleSystem.MinMaxCurve(9f, 18f);
        mS.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        var emS = psS.emission; emS.SetBursts(new[] { new ParticleSystem.Burst(0.08f, 18) }); emS.rateOverTime = 0f;
        var shS = psS.shape; shS.shapeType = ParticleSystemShapeType.Sphere; shS.radius = 2.5f;
        var tsaS = psS.textureSheetAnimation; tsaS.enabled = true; tsaS.numTilesX = 8; tsaS.numTilesY = 8;
        smokeGo.GetComponent<ParticleSystemRenderer>().sharedMaterial = matSmokeFlip;

        var spGo = new GameObject("EmberDebris");
        spGo.transform.SetParent(root.transform, false);
        var psSp = spGo.AddComponent<ParticleSystem>();
        var mSp = psSp.main;
        mSp.duration = 2f; mSp.loop = false; mSp.startLifetime = new ParticleSystem.MinMaxCurve(0.6f, 1.4f);
        mSp.startSpeed = new ParticleSystem.MinMaxCurve(22f, 55f);
        mSp.startSize = new ParticleSystem.MinMaxCurve(0.25f, 0.65f);
        var emSp = psSp.emission; emSp.SetBursts(new[] { new ParticleSystem.Burst(0f, 38) }); emSp.rateOverTime = 0f;
        var shSp = psSp.shape; shSp.shapeType = ParticleSystemShapeType.Sphere; shSp.radius = 1.5f;
        var psrSp = spGo.GetComponent<ParticleSystemRenderer>();
        psrSp.renderMode = ParticleSystemRenderMode.Stretch; psrSp.lengthScale = 4.2f;
        psrSp.sharedMaterial = matSparkHot;

        var prefab = PrefabUtility.SaveAsPrefabAsset(root, path);
        Object.DestroyImmediate(root);
        return prefab;
    }

    private static GameObject BuildShieldBreakPrefab(Material matRing, Material matSpark)
    {
        string path = $"{VfxRoot}/Shield/SC_ShieldBreak.prefab";
        var root = new GameObject("SC_ShieldBreak");

        var ringGo = new GameObject("CollapseWave");
        ringGo.transform.SetParent(root.transform, false);
        var psR = ringGo.AddComponent<ParticleSystem>();
        var mR = psR.main;
        mR.duration = 1.2f; mR.loop = false; mR.startLifetime = 0.7f; mR.startSpeed = 0f; mR.startSize = 4f;
        var solR = psR.sizeOverLifetime; solR.enabled = true;
        solR.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(1f, 6f)));
        var emR = psR.emission; emR.SetBursts(new[] { new ParticleSystem.Burst(0f, 2) }); emR.rateOverTime = 0f;
        ringGo.GetComponent<ParticleSystemRenderer>().sharedMaterial = matRing;

        var spGo = new GameObject("ShatterArcs");
        spGo.transform.SetParent(root.transform, false);
        var psS = spGo.AddComponent<ParticleSystem>();
        var mS = psS.main;
        mS.duration = 1.2f; mS.loop = false; mS.startLifetime = new ParticleSystem.MinMaxCurve(0.35f, 0.85f);
        mS.startSpeed = new ParticleSystem.MinMaxCurve(14f, 32f);
        mS.startSize = new ParticleSystem.MinMaxCurve(0.2f, 0.45f);
        var emS = psS.emission; emS.SetBursts(new[] { new ParticleSystem.Burst(0f, 36) }); emS.rateOverTime = 0f;
        var shS = psS.shape; shS.shapeType = ParticleSystemShapeType.Sphere; shS.radius = 4f;
        var psrS = spGo.GetComponent<ParticleSystemRenderer>();
        psrS.renderMode = ParticleSystemRenderMode.Stretch; psrS.lengthScale = 4f;
        psrS.sharedMaterial = matSpark;

        var prefab = PrefabUtility.SaveAsPrefabAsset(root, path);
        Object.DestroyImmediate(root);
        return prefab;
    }

    private static GameObject BuildSpaceDustPrefab(Material matDust)
    {
        string path = $"{VfxRoot}/Camera/SC_SpaceDustStreaks.prefab";
        var root = new GameObject("SC_SpaceDustStreaks");
        var ps = root.AddComponent<ParticleSystem>();
        var main = ps.main;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.startLifetime = 0.6f;
        main.startSpeed = 20f;
        main.startSize = 0.08f;
        main.maxParticles = 300;
        var em = ps.emission;
        em.rateOverTime = 20f;
        var sh = ps.shape;
        sh.shapeType = ParticleSystemShapeType.Box;
        sh.scale = new Vector3(26f, 18f, 26f);
        var psr = root.GetComponent<ParticleSystemRenderer>();
        psr.renderMode = ParticleSystemRenderMode.Stretch;
        psr.velocityScale = 0.14f;
        psr.lengthScale = 2.5f;
        psr.sharedMaterial = matDust;

        var prefab = PrefabUtility.SaveAsPrefabAsset(root, path);
        Object.DestroyImmediate(root);
        return prefab;
    }

    private static void UpgradeExistingPrefabs(
        GameObject shieldImpactPrefab,
        GameObject hullImpactPrefab,
        GameObject missilePlumePrefab,
        GameObject missileExplosionPrefab,
        GameObject shieldBreakPrefab)
    {
        Material boltPlayerMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/_project/Materials/SC_PlasmaBolt_Player.mat");
        Material boltEnemyMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/_project/Materials/SC_PlasmaBolt_Enemy.mat");
        Material shieldMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/_project/Materials/SC_EnergyShield_Material.mat");
        AudioClip impactHullClip = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/ThirdParty_Free/Audio/EndlessSky_PD/ion_impact.wav");
        AudioClip explosionClip = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/ThirdParty_Free/Audio/EndlessSky_PD/final_explosion_medium.wav");

        void PatchProjectilePrefab(string prefabPath, Material boltMat)
        {
            if (!File.Exists(prefabPath)) return;
            var root = PrefabUtility.LoadPrefabContents(prefabPath);
            var mr = root.GetComponentInChildren<MeshRenderer>(true);
            if (mr != null && boltMat != null) mr.sharedMaterial = boltMat;
            var tr = root.GetComponentInChildren<TrailRenderer>(true);
            if (tr != null && boltMat != null)
            {
                tr.sharedMaterial = boltMat;
                tr.time = 0.16f;
                tr.widthMultiplier = Mathf.Max(0.28f, tr.widthMultiplier);
            }
            var proj = root.GetComponent<Projectile>();
            if (proj != null)
            {
                var so = new SerializedObject(proj);
                so.FindProperty("_shieldImpactVfxOverride").objectReferenceValue = shieldImpactPrefab;
                so.FindProperty("_hullImpactVfxOverride").objectReferenceValue = hullImpactPrefab;
                if (impactHullClip != null) so.FindProperty("_impactSound").objectReferenceValue = impactHullClip;
                so.ApplyModifiedPropertiesWithoutUndo();
            }
            PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
            PrefabUtility.UnloadPrefabContents(root);
        }

        PatchProjectilePrefab("Assets/_project/prefab/Weapons/PlayerProjectile.prefab", boltPlayerMat);
        PatchProjectilePrefab("Assets/_project/prefab/Weapons/WeakPlayerProjectile.prefab", boltPlayerMat);
        PatchProjectilePrefab("Assets/_project/prefab/Weapons/EnemyProjectile.prefab", boltEnemyMat);
        PatchProjectilePrefab("Assets/_project/prefab/Weapons/WeakEnemyProjectile.prefab", boltEnemyMat);

        void PatchMissilePrefab(string prefabPath)
        {
            if (!File.Exists(prefabPath)) return;
            var root = PrefabUtility.LoadPrefabContents(prefabPath);
            var mis = root.GetComponent<Missile>();
            if (mis != null)
            {
                var so = new SerializedObject(mis);
                so.FindProperty("_plumeVfxOverride").objectReferenceValue = missilePlumePrefab;
                so.FindProperty("_explosionPrefab").objectReferenceValue = missileExplosionPrefab;
                if (explosionClip != null) so.FindProperty("_impactSound").objectReferenceValue = explosionClip;
                so.ApplyModifiedPropertiesWithoutUndo();
            }
            PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
            PrefabUtility.UnloadPrefabContents(root);
        }

        PatchMissilePrefab("Assets/_project/prefab/Weapons/Missile.prefab");
        PatchMissilePrefab("Assets/_project/prefab/Weapons/EnemyMissile.prefab");

        string shieldPath = "Assets/_project/prefab/Shield.prefab";
        if (File.Exists(shieldPath))
        {
            var root = PrefabUtility.LoadPrefabContents(shieldPath);
            var mr = root.GetComponent<MeshRenderer>();
            if (mr != null && shieldMat != null) mr.sharedMaterial = shieldMat;
            var sh = root.GetComponent<Shield>();
            if (sh != null)
            {
                var so = new SerializedObject(sh);
                if (shieldMat != null) so.FindProperty("_shieldMaterial").objectReferenceValue = shieldMat;
                so.FindProperty("_shieldHitVFX").objectReferenceValue = shieldImpactPrefab;
                so.FindProperty("_shieldBreakVFX").objectReferenceValue = shieldBreakPrefab;
                so.FindProperty("_shieldHitSFX").objectReferenceValue = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/_project/Generated/Audio/Shield_Hit.wav");
                so.FindProperty("_shieldBreakSFX").objectReferenceValue = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/_project/Generated/Audio/Shield_Break.wav");
                so.FindProperty("_shieldRechargeSFX").objectReferenceValue = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/_project/Generated/Audio/Shield_Recharge.wav");
                so.ApplyModifiedPropertiesWithoutUndo();
            }
            PrefabUtility.SaveAsPrefabAsset(root, shieldPath);
            PrefabUtility.UnloadPrefabContents(root);
        }
    }

    private static ShipVisualProfile EnsureAndWireVisualProfile(
        string assetPath,
        bool isPlayer,
        GameObject muzzlePrefab,
        GameObject shieldImpactPrefab,
        GameObject hullImpactPrefab,
        GameObject missilePlumePrefab,
        GameObject missileExplosionPrefab,
        GameObject engineRig,
        GameObject wingtipPrefab,
        GameObject shieldHitPrefab,
        GameObject shieldBreakPrefab)
    {
        var profile = AssetDatabase.LoadAssetAtPath<ShipVisualProfile>(assetPath);
        if (profile == null)
        {
            profile = ScriptableObject.CreateInstance<ShipVisualProfile>();
            AssetDatabase.CreateAsset(profile, assetPath);
        }

        // Player: cool cyan-white/amber engine; Enemy: aggressive orange-crimson
        profile.blasterColor = isPlayer ? new Color(0.25f, 0.88f, 1.2f, 1f) : new Color(1.2f, 0.35f, 0.12f, 1f);
        profile.missileColor = isPlayer ? new Color(0.4f, 0.9f, 1.1f, 1f) : new Color(1.1f, 0.4f, 0.15f, 1f);
        profile.engineColor = isPlayer ? new Color(0.15f, 0.7f, 1.4f, 1f) : new Color(1.2f, 0.35f, 0.18f, 1f);
        profile.shieldColor = isPlayer ? new Color(0.15f, 0.9f, 1.2f, 1f) : new Color(1f, 0.35f, 0.25f, 1f);

        profile.blasterMuzzleVFX = muzzlePrefab;
        profile.blasterImpactShieldVFX = shieldImpactPrefab;
        profile.blasterImpactHullVFX = hullImpactPrefab;
        profile.missilePlumeVFX = missilePlumePrefab;
        profile.missileExplosionVFX = missileExplosionPrefab;
        profile.engineTrailVFX = engineRig;
        profile.engineBoostVFX = wingtipPrefab;
        profile.shieldHitVFX = shieldHitPrefab;
        profile.shieldBreakVFX = shieldBreakPrefab;

        // Wire downloaded CC0/PD + local + synthesized SFX
        profile.blasterFireTransient = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/_project/Audio/Laser Weapons Sound Pack/Free/light_blast_1.wav");
        profile.blasterFireSub = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/ThirdParty_Free/Audio/EndlessSky_PD/plasma.wav");
        profile.blasterFireTail = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/_project/Audio/Laser Weapons Sound Pack/Free/heavy_blast_001.wav");
        profile.blasterOverheatSFX = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/_project/Generated/Audio/Blaster_Overheat.wav");

        profile.missileEjectSFX = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/_project/Generated/Audio/Missile_Launch.wav");
        profile.missileIgnitionSFX = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/ThirdParty_Free/Audio/EndlessSky_PD/rocket.wav");
        profile.missileThrustLoopSFX = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/ThirdParty_Free/Audio/EndlessSky_PD/fusion_torch_loop.wav");
        profile.missileExplosionSub = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/ThirdParty_Free/Audio/EndlessSky_PD/final_explosion_large.wav");
        profile.missileExplosionBody = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/ThirdParty_Free/Audio/EndlessSky_PD/torpedo_hit.wav");
        profile.missileExplosionCrackle = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/ThirdParty_Free/Audio/EndlessSky_PD/missile_hit.wav");

        profile.engineIdleSFX = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/ThirdParty_Free/Audio/EndlessSky_PD/impulse_engine_loop.wav");
        profile.engineThrustSFX = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/ThirdParty_Free/Audio/EndlessSky_PD/ion_torch_loop.wav");
        profile.engineBoostIgnitionSFX = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/ThirdParty_Free/Audio/EndlessSky_PD/swarm_missile.wav");
        profile.engineBoostSFX = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/ThirdParty_Free/Audio/EndlessSky_PD/afterburner_loop.wav");

        profile.shieldHitSFX = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/_project/Generated/Audio/Shield_Hit.wav");
        profile.shieldBreakSFX = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/_project/Generated/Audio/Shield_Break.wav");
        profile.shieldRechargeSFX = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/_project/Generated/Audio/Shield_Recharge.wav");

        EditorUtility.SetDirty(profile);
        return profile;
    }

    private static void WireActiveScene(ShipVisualProfile playerProfile, ShipVisualProfile enemyProfile, GameObject spaceDustPrefab, GameObject engineRigPrefab)
    {
        Material shieldMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/_project/Materials/SC_EnergyShield_Material.mat");
        VolumeProfile volProfile = AssetDatabase.LoadAssetAtPath<VolumeProfile>("Assets/Settings/SampleSceneProfile.asset");

        // Update Main Camera SC_CameraJuice + space dust emitter
        Camera mainCam = Camera.main;
        if (mainCam != null)
        {
            var juice = mainCam.GetComponent<SC_CameraJuice>();
            if (juice == null) juice = mainCam.gameObject.AddComponent<SC_CameraJuice>();
            juice.targetCamera = mainCam;
            juice.volumeProfile = volProfile;

            var dustTransform = mainCam.transform.Find("SC_SpaceDustStreaks");
            if (dustTransform == null && spaceDustPrefab != null)
            {
                var dustGo = (GameObject)PrefabUtility.InstantiatePrefab(spaceDustPrefab, mainCam.transform);
                dustGo.transform.localPosition = new Vector3(0f, 0f, 16f);
                dustTransform = dustGo.transform;
            }
            if (dustTransform != null)
            {
                juice.dustParticles = dustTransform.GetComponent<ParticleSystem>();
            }
            EditorUtility.SetDirty(juice);
        }

        // Wire Shield on player ship in scene
        var playerGo = GameObject.FindWithTag("Player");
        if (playerGo != null)
        {
            var sc = playerGo.GetComponent<ShipControl>();
            if (sc != null)
            {
                var so = new SerializedObject(sc);
                so.FindProperty("_visualProfile").objectReferenceValue = playerProfile;
                so.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(sc);
            }

            foreach (var sh in playerGo.GetComponentsInChildren<Shield>(true))
            {
                var mr = sh.GetComponent<MeshRenderer>();
                if (mr != null && shieldMat != null) mr.sharedMaterial = shieldMat;
                var so = new SerializedObject(sh);
                if (shieldMat != null) so.FindProperty("_shieldMaterial").objectReferenceValue = shieldMat;
                so.FindProperty("_shieldHitVFX").objectReferenceValue = playerProfile.shieldHitVFX;
                so.FindProperty("_shieldBreakVFX").objectReferenceValue = playerProfile.shieldBreakVFX;
                so.FindProperty("_shieldHitSFX").objectReferenceValue = playerProfile.shieldHitSFX;
                so.FindProperty("_shieldBreakSFX").objectReferenceValue = playerProfile.shieldBreakSFX;
                so.FindProperty("_shieldRechargeSFX").objectReferenceValue = playerProfile.shieldRechargeSFX;
                so.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(sh);
            }
        }

        // Also wire ship prefabs cleanly: Player -> playerProfile, Enemy -> enemyProfile
        string[] shipPrefabs = { "Assets/_project/prefab/Escort Fighter Red.prefab", "Assets/_project/prefab/Escort Fighter.prefab" };
        foreach (string ep in shipPrefabs)
        {
            if (!File.Exists(ep)) continue;
            var root = PrefabUtility.LoadPrefabContents(ep);
            var rig = root.GetComponent<ShipMountRig>();
            if (rig == null) rig = root.AddComponent<ShipMountRig>();
            rig.AutoDiscover();

            bool isPlayerPrefab = root.GetComponent<EnemyShipController>() == null && root.CompareTag("Player");
            ShipVisualProfile targetProf = isPlayerPrefab ? playerProfile : enemyProfile;

            var sc = root.GetComponent<ShipControl>();
            if (sc != null)
            {
                var so = new SerializedObject(sc);
                so.FindProperty("_visualProfile").objectReferenceValue = targetProf;
                so.FindProperty("_mountRig").objectReferenceValue = rig;
                so.ApplyModifiedPropertiesWithoutUndo();
            }

            foreach (var sh in root.GetComponentsInChildren<Shield>(true))
            {
                var mr = sh.GetComponent<MeshRenderer>();
                if (mr != null && shieldMat != null) mr.sharedMaterial = shieldMat;
                var so = new SerializedObject(sh);
                if (shieldMat != null) so.FindProperty("_shieldMaterial").objectReferenceValue = shieldMat;
                so.FindProperty("_shieldHitVFX").objectReferenceValue = targetProf.shieldHitVFX;
                so.FindProperty("_shieldBreakVFX").objectReferenceValue = targetProf.shieldBreakVFX;
                so.FindProperty("_shieldHitSFX").objectReferenceValue = targetProf.shieldHitSFX;
                so.FindProperty("_shieldBreakSFX").objectReferenceValue = targetProf.shieldBreakSFX;
                so.FindProperty("_shieldRechargeSFX").objectReferenceValue = targetProf.shieldRechargeSFX;
                so.ApplyModifiedPropertiesWithoutUndo();
            }

            PrefabUtility.SaveAsPrefabAsset(root, ep);
            PrefabUtility.UnloadPrefabContents(root);
        }

        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        EditorSceneManager.SaveOpenScenes();
    }
}
