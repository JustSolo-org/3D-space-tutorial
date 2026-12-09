using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// <summary>
/// Creates a combat-ready URP Volume Profile with ACES Filmic, HDR Bloom, Lens Flare, Vignette, CA, Motion Blur.
/// Menu: Tools/Star Citizen Upgrade/Build Combat Volume Profile
/// </summary>
public class VolumeProfileBuilder : EditorWindow
{
    private VolumeProfile targetProfile;
    private string profileName = "CombatVolumeProfile";
    private bool hdrEnabled = true;
    private bool acesTonemapping = true;
    private float bloomIntensity = 0.8f;
    private float bloomThreshold = 0.9f;
    private float bloomScatter = 0.7f;
    private float vignetteIntensity = 0.3f;
    private float chromaticAberrationIntensity = 0.15f;
    private float lensFlareIntensity = 0.5f;
    private float motionBlurIntensity = 0.5f;
    private bool createNew = true;

    [MenuItem("Tools/Star Citizen Upgrade/Build Combat Volume Profile", false, 103)]
    public static void ShowWindow()
    {
        var window = GetWindow<VolumeProfileBuilder>("Volume Profile Builder");
        window.minSize = new Vector2(400, 550);
        window.Show();
    }

    private void OnEnable()
    {
        // Try to find existing combat profile
        string[] guids = AssetDatabase.FindAssets("CombatVolumeProfile t:VolumeProfile");
        if (guids.Length > 0)
        {
            targetProfile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(AssetDatabase.GUIDToAssetPath(guids[0]));
            createNew = false;
        }
    }

    private void OnGUI()
    {
        EditorGUILayout.Space(10);
        EditorGUILayout.LabelField("Combat Volume Profile Builder", EditorStyles.boldLabel);
        EditorGUILayout.LabelField("Creates URP VolumeProfile with Star Citizen / Battlefield 6 grade post-processing", EditorStyles.miniLabel);
        EditorGUILayout.Space(10);

        // Mode selection
        EditorGUILayout.BeginVertical(EditorStyles.helpBox);
        EditorGUILayout.LabelField("Mode", EditorStyles.boldLabel);
        createNew = EditorGUILayout.Toggle("Create New Profile", createNew);

        if (!createNew)
        {
            targetProfile = (VolumeProfile)EditorGUILayout.ObjectField("Existing Profile", targetProfile, typeof(VolumeProfile), false);
        }
        else
        {
            profileName = EditorGUILayout.TextField("Profile Name", profileName);
        }
        EditorGUILayout.EndVertical();

        EditorGUILayout.Space(10);

        // HDR / Tonemapping
        EditorGUILayout.BeginVertical(EditorStyles.helpBox);
        EditorGUILayout.LabelField("HDR & Tonemapping", EditorStyles.boldLabel);
        hdrEnabled = EditorGUILayout.Toggle("HDR Enabled", hdrEnabled);
        acesTonemapping = EditorGUILayout.Toggle("ACES Filmic Tonemapping", acesTonemapping);
        EditorGUILayout.EndVertical();

        EditorGUILayout.Space(10);

        // Bloom
        EditorGUILayout.BeginVertical(EditorStyles.helpBox);
        EditorGUILayout.LabelField("Bloom (HDR)", EditorStyles.boldLabel);
        bloomIntensity = EditorGUILayout.Slider("Intensity", bloomIntensity, 0f, 3f);
        bloomThreshold = EditorGUILayout.Slider("Threshold", bloomThreshold, 0f, 2f);
        bloomScatter = EditorGUILayout.Slider("Scatter", bloomScatter, 0f, 1f);
        EditorGUILayout.EndVertical();

        EditorGUILayout.Space(10);

        // Vignette
        EditorGUILayout.BeginVertical(EditorStyles.helpBox);
        EditorGUILayout.LabelField("Vignette", EditorStyles.boldLabel);
        vignetteIntensity = EditorGUILayout.Slider("Intensity", vignetteIntensity, 0f, 1f);
        EditorGUILayout.EndVertical();

        EditorGUILayout.Space(10);

        // Chromatic Aberration
        EditorGUILayout.BeginVertical(EditorStyles.helpBox);
        EditorGUILayout.LabelField("Chromatic Aberration", EditorStyles.boldLabel);
        chromaticAberrationIntensity = EditorGUILayout.Slider("Intensity", chromaticAberrationIntensity, 0f, 1f);
        EditorGUILayout.EndVertical();

        EditorGUILayout.Space(10);

        // Lens Flare
        EditorGUILayout.BeginVertical(EditorStyles.helpBox);
        EditorGUILayout.LabelField("Lens Flare (URP 17+)", EditorStyles.boldLabel);
        lensFlareIntensity = EditorGUILayout.Slider("Intensity", lensFlareIntensity, 0f, 2f);
        EditorGUILayout.EndVertical();

        EditorGUILayout.Space(10);

        // Motion Blur
        EditorGUILayout.BeginVertical(EditorStyles.helpBox);
        EditorGUILayout.LabelField("Motion Blur", EditorStyles.boldLabel);
        motionBlurIntensity = EditorGUILayout.Slider("Intensity", motionBlurIntensity, 0f, 1f);
        EditorGUILayout.EndVertical();

        EditorGUILayout.Space(10);

        // Actions
        if (GUILayout.Button(createNew ? "🚀 Create Combat Volume Profile" : "🔄 Update Combat Volume Profile", GUILayout.Height(40)))
        {
            BuildVolumeProfile();
        }

        EditorGUILayout.Space(5);

        if (GUILayout.Button("Assign to URP Asset (Renderer)"))
        {
            AssignToURPAsset();
        }

        if (GUILayout.Button("Assign to Scene Volume"))
        {
            AssignToSceneVolume();
        }
    }

    private void BuildVolumeProfile()
    {
        VolumeProfile profile;

        if (createNew)
        {
            profile = ScriptableObject.CreateInstance<VolumeProfile>();
            profile.name = profileName;

            string folder = "Assets/_project/Settings";
            if (!AssetDatabase.IsValidFolder(folder))
            {
                AssetDatabase.CreateFolder("Assets/_project", "Settings");
            }

            AssetDatabase.CreateAsset(profile, $"{folder}/{profileName}.asset");
        }
        else
        {
            profile = targetProfile;
            if (profile == null)
            {
                EditorUtility.DisplayDialog("Error", "No target profile selected.", "OK");
                return;
            }
        }

        Undo.RecordObject(profile, "Build Combat Volume Profile");

        // Clear existing components
        foreach (var component in profile.components)
        {
            if (component != null)
                Object.DestroyImmediate(component, true);
        }

        // --- Tonemapping (ACES Filmic) ---
        if (acesTonemapping)
        {
            var tonemapping = profile.Add<Tonemapping>(true);
            tonemapping.mode.overrideState = true;
            tonemapping.mode.value = TonemappingMode.ACES;
        }

        // --- Bloom ---
        var bloom = profile.Add<Bloom>(true);
        bloom.active = true;
        bloom.intensity.overrideState = true;
        bloom.intensity.value = bloomIntensity;
        bloom.threshold.overrideState = true;
        bloom.threshold.value = bloomThreshold;
        bloom.scatter.overrideState = true;
        bloom.scatter.value = bloomScatter;
        bloom.tint.overrideState = true;
        bloom.tint.value = Color.white;
        bloom.highQualityFiltering.overrideState = true;
        bloom.highQualityFiltering.value = true;

        // --- Vignette ---
        var vignette = profile.Add<Vignette>(true);
        vignette.active = true;
        vignette.intensity.overrideState = true;
        vignette.intensity.value = vignetteIntensity;
        vignette.smoothness.overrideState = true;
        vignette.smoothness.value = 0.4f;
        vignette.rounded.overrideState = true;
        vignette.rounded.value = true;

        // --- Chromatic Aberration ---
        var ca = profile.Add<ChromaticAberration>(true);
        ca.active = true;
        ca.intensity.overrideState = true;
        ca.intensity.value = chromaticAberrationIntensity;

        // --- Screen Space Lens Flare (URP 17+) ---
        var lensFlare = profile.Add<ScreenSpaceLensFlare>(true);
        lensFlare.active = true;
        lensFlare.intensity.overrideState = true;
        lensFlare.intensity.value = lensFlareIntensity;

        // --- Motion Blur ---
        var motionBlur = profile.Add<MotionBlur>(true);
        motionBlur.active = true;
        motionBlur.intensity.overrideState = true;
        motionBlur.intensity.value = motionBlurIntensity;
        motionBlur.quality.overrideState = true;
        motionBlur.quality.value = MotionBlurQuality.High;

        // --- Color Curves (optional cinematic look) ---
        var colorCurves = profile.Add<ColorCurves>(true);
        colorCurves.active = true;
        colorCurves.master.overrideState = true;
        AnimationCurve masterCurve = new AnimationCurve(
            new Keyframe(0, 0),
            new Keyframe(0.25f, 0.2f),
            new Keyframe(0.5f, 0.5f),
            new Keyframe(0.75f, 0.8f),
            new Keyframe(1, 1)
        );
        colorCurves.master.value = new TextureCurve(masterCurve, 0f, false, new Vector2(0f, 1f));

        // --- Color Adjustments (for HDR Post Exposure) ---
        if (hdrEnabled)
        {
            var colorAdjust = profile.Add<ColorAdjustments>(true);
            colorAdjust.active = true;
            colorAdjust.postExposure.overrideState = true;
            colorAdjust.postExposure.value = 0f;
        }

        // --- White Balance (slight cool tint for space) ---
        var whiteBalance = profile.Add<WhiteBalance>(true);
        whiteBalance.active = true;
        whiteBalance.temperature.overrideState = true;
        whiteBalance.temperature.value = -10f; // Slightly cool
        whiteBalance.tint.overrideState = true;
        whiteBalance.tint.value = 2f;

        EditorUtility.SetDirty(profile);
        AssetDatabase.SaveAssets();

        targetProfile = profile;
        createNew = false;

        Debug.Log($"[VolumeProfileBuilder] Combat Volume Profile ready: {AssetDatabase.GetAssetPath(profile)}");
        EditorUtility.DisplayDialog("Complete",
            $"Combat Volume Profile ready!\n\n" +
            $"Path: {AssetDatabase.GetAssetPath(profile)}\n\n" +
            $"Components:\n" +
            $"• Tonemapping: {(acesTonemapping ? "ACES Filmic" : "None")}\n" +
            $"• Bloom: {bloomIntensity} intensity, {bloomThreshold} threshold\n" +
            $"• Vignette: {vignetteIntensity}\n" +
            $"• Chromatic Aberration: {chromaticAberrationIntensity}\n" +
            $"• Lens Flare: {lensFlareIntensity}\n" +
            $"• Motion Blur: {motionBlurIntensity}\n" +
            $"• Color Curves: Cinematic contrast\n" +
            $"• White Balance: Cool space tint",
            "OK");
    }

    private void AssignToURPAsset()
    {
        if (targetProfile == null)
        {
            EditorUtility.DisplayDialog("Error", "No profile built yet.", "OK");
            return;
        }

        var urpAsset = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
        if (urpAsset == null)
        {
            EditorUtility.DisplayDialog("Error", "No URP Asset assigned in Graphics Settings.", "OK");
            return;
        }

        Undo.RecordObject(urpAsset, "Assign Volume Profile");
        // URP Asset doesn't directly hold volume profile - it's on Camera or Global Volume
        // This is informational
        EditorUtility.DisplayDialog("Info",
            "URP Asset doesn't hold Volume Profile directly.\n" +
            "Use 'Assign to Scene Volume' or add a Global Volume GameObject to your scene.",
            "OK");
    }

    private void AssignToSceneVolume()
    {
        if (targetProfile == null)
        {
            EditorUtility.DisplayDialog("Error", "No profile built yet.", "OK");
            return;
        }

        // Find or create Global Volume
        var globalVolume = FindObjectOfType<Volume>();
        bool created = false;

        if (globalVolume == null || !globalVolume.isGlobal)
        {
            var go = new GameObject("Global Volume");
            globalVolume = go.AddComponent<Volume>();
            globalVolume.isGlobal = true;
            globalVolume.priority = 100;
            created = true;
            Undo.RegisterCreatedObjectUndo(go, "Create Global Volume");
        }

        Undo.RecordObject(globalVolume, "Assign Volume Profile");
        globalVolume.profile = targetProfile;

        EditorUtility.DisplayDialog("Complete",
            $"{(created ? "Created" : "Updated")} Global Volume with Combat Profile.\n" +
            $"Profile: {targetProfile.name}",
            "OK");
    }
}