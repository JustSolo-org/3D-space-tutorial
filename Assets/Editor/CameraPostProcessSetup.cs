using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// <summary>
/// Enables post-processing + AA on all Cinemachine cameras, adds Volume component.
/// Menu: Tools/Starfall Interceptor/Setup Cameras
/// </summary>
public class CameraPostProcessSetup : EditorWindow
{
    private bool enablePostProcessing = true;
    private bool enableMSAA = true;
    private int msaaSampleCount = 4;
    private bool addGlobalVolume = true;
    private bool addCameraVolume = false;
    private bool setupCinemachineImpulse = true;
    private bool addCameraJuice = true;

    [MenuItem("Tools/Starfall Interceptor/Setup Cameras", false, 104)]
    public static void ShowWindow()
    {
        var window = GetWindow<CameraPostProcessSetup>("Camera Post-Process Setup");
        window.minSize = new Vector2(400, 450);
        window.Show();
    }

    private void OnGUI()
    {
        EditorGUILayout.Space(10);
        EditorGUILayout.LabelField("Camera Post-Process Setup", EditorStyles.boldLabel);
        EditorGUILayout.LabelField("Configures all Cinemachine cameras for Starfall Interceptor visuals", EditorStyles.miniLabel);
        EditorGUILayout.Space(10);

        // Find cameras
        var cameras = FindCameras();
        EditorGUILayout.BeginVertical(EditorStyles.helpBox);
        EditorGUILayout.LabelField($"Found {cameras.Count} Camera(s) with Cinemachine", EditorStyles.boldLabel);
        foreach (var cam in cameras)
        {
            EditorGUILayout.LabelField($"• {cam.name} ({cam.GetComponent<Camera>().GetType().Name})", EditorStyles.miniLabel);
        }
        EditorGUILayout.EndVertical();

        EditorGUILayout.Space(10);

        // Settings
        EditorGUILayout.BeginVertical(EditorStyles.helpBox);
        EditorGUILayout.LabelField("Post-Processing", EditorStyles.boldLabel);
        enablePostProcessing = EditorGUILayout.Toggle("Enable Post Processing", enablePostProcessing);
        EditorGUILayout.EndVertical();

        EditorGUILayout.Space(5);

        EditorGUILayout.BeginVertical(EditorStyles.helpBox);
        EditorGUILayout.LabelField("Anti-Aliasing", EditorStyles.boldLabel);
        enableMSAA = EditorGUILayout.Toggle("Enable MSAA", enableMSAA);
        if (enableMSAA)
        {
            msaaSampleCount = EditorGUILayout.IntPopup("Sample Count", msaaSampleCount,
                new[] { "2x", "4x", "8x" }, new[] { 2, 4, 8 });
        }
        EditorGUILayout.EndVertical();

        EditorGUILayout.Space(5);

        EditorGUILayout.BeginVertical(EditorStyles.helpBox);
        EditorGUILayout.LabelField("Volume Setup", EditorStyles.boldLabel);
        addGlobalVolume = EditorGUILayout.Toggle("Add/Update Global Volume", addGlobalVolume);
        addCameraVolume = EditorGUILayout.Toggle("Add Camera-Local Volume (for overrides)", addCameraVolume);
        EditorGUILayout.EndVertical();

        EditorGUILayout.Space(5);

        EditorGUILayout.BeginVertical(EditorStyles.helpBox);
        EditorGUILayout.LabelField("Cinemachine Enhancements", EditorStyles.boldLabel);
        setupCinemachineImpulse = EditorGUILayout.Toggle("Setup Cinemachine Impulse Source", setupCinemachineImpulse);
        addCameraJuice = EditorGUILayout.Toggle("Add SC_CameraJuice Component", addCameraJuice);
        EditorGUILayout.EndVertical();

        EditorGUILayout.Space(10);

        if (GUILayout.Button("🚀 Apply Camera Setup", GUILayout.Height(40)))
        {
            ApplyCameraSetup(cameras);
        }

        EditorGUILayout.Space(5);

        if (GUILayout.Button("Validate Current Setup"))
        {
            ValidateSetup(cameras);
        }
    }

    private System.Collections.Generic.List<Camera> FindCameras()
    {
        var cameras = new System.Collections.Generic.List<Camera>();
        var cinemachineBrains = FindObjectsByType<Unity.Cinemachine.CinemachineBrain>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        foreach (var brain in cinemachineBrains)
        {
            var cam = brain.GetComponent<Camera>();
            if (cam != null && !cameras.Contains(cam))
                cameras.Add(cam);
        }
        return cameras;
    }

    private void ApplyCameraSetup(System.Collections.Generic.List<Camera> cameras)
    {
        if (cameras.Count == 0)
        {
            EditorUtility.DisplayDialog("No Cameras", "No Cinemachine cameras found in scene.", "OK");
            return;
        }

        int updated = 0;

        foreach (var cam in cameras)
        {
            Undo.RecordObject(cam, "Camera Post-Process Setup");

            // Enable post-processing
            var urpCamData = cam.GetUniversalAdditionalCameraData();
            if (urpCamData != null)
            {
                urpCamData.renderPostProcessing = enablePostProcessing;
                urpCamData.antialiasing = enableMSAA ? AntialiasingMode.SubpixelMorphologicalAntiAliasing : AntialiasingMode.None;
                urpCamData.antialiasingQuality = AntialiasingQuality.High;
                updated++;
            }

            // MSAA on camera (if not using URP asset MSAA)
            if (enableMSAA)
            {
                cam.allowMSAA = true;
            }

            // Add Volume component for local overrides
            if (addCameraVolume)
            {
                var volume = cam.GetComponent<Volume>();
                if (volume == null)
                {
                    volume = Undo.AddComponent<Volume>(cam.gameObject);
                }
                volume.isGlobal = false;
                volume.priority = 10;
                // Profile will be assigned by VolumeProfileBuilder
            }

            // Cinemachine Impulse Source
            if (setupCinemachineImpulse)
            {
                var impulseSource = cam.GetComponent<Unity.Cinemachine.CinemachineImpulseSource>();
                if (impulseSource == null)
                {
                    impulseSource = Undo.AddComponent<Unity.Cinemachine.CinemachineImpulseSource>(cam.gameObject);
                }
                // Default raw signal for explosions
                impulseSource.DefaultVelocity = new Vector3(0.5f, 0.5f, 1f);
            }

            // SC_CameraJuice component
            if (addCameraJuice)
            {
                var juice = cam.GetComponent<SC_CameraJuice>();
                if (juice == null)
                {
                    juice = Undo.AddComponent<SC_CameraJuice>(cam.gameObject);
                }
            }

            EditorUtility.SetDirty(cam);
        }

        // Global Volume
        if (addGlobalVolume)
        {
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

            // Try to assign combat profile
            string[] guids = AssetDatabase.FindAssets("CombatVolumeProfile t:VolumeProfile");
            if (guids.Length > 0)
            {
                var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(AssetDatabase.GUIDToAssetPath(guids[0]));
                globalVolume.profile = profile;
            }

            EditorUtility.SetDirty(globalVolume);
        }

        AssetDatabase.SaveAssets();
        EditorUtility.DisplayDialog("Complete",
            $"Updated {updated} camera(s).\n" +
            $"Post-Processing: {(enablePostProcessing ? "Enabled" : "Disabled")}\n" +
            $"MSAA: {(enableMSAA ? msaaSampleCount + "x" : "Disabled")}\n" +
            $"Global Volume: {(addGlobalVolume ? "Configured" : "Skipped")}\n" +
            $"Cinemachine Impulse: {(setupCinemachineImpulse ? "Added" : "Skipped")}\n" +
            $"SC_CameraJuice: {(addCameraJuice ? "Added" : "Skipped")}",
            "OK");
    }

    private void ValidateSetup(System.Collections.Generic.List<Camera> cameras)
    {
        var issues = new System.Collections.Generic.List<string>();
        var ok = new System.Collections.Generic.List<string>();

        foreach (var cam in cameras)
        {
            var urpCamData = cam.GetUniversalAdditionalCameraData();
            if (urpCamData == null)
            {
                issues.Add($"{cam.name}: Missing UniversalAdditionalCameraData");
            }
            else
            {
                if (!urpCamData.renderPostProcessing)
                    issues.Add($"{cam.name}: Post-processing disabled");
                else
                    ok.Add($"{cam.name}: Post-processing enabled");

                if (urpCamData.antialiasing == AntialiasingMode.None)
                    issues.Add($"{cam.name}: AA disabled");
                else
                    ok.Add($"{cam.name}: AA = {urpCamData.antialiasing}");
            }

            if (!cam.allowMSAA && enableMSAA)
                issues.Add($"{cam.name}: allowMSAA false");

            var impulse = cam.GetComponent<Unity.Cinemachine.CinemachineImpulseSource>();
            if (impulse == null && setupCinemachineImpulse)
                issues.Add($"{cam.name}: Missing CinemachineImpulseSource");

            var juice = cam.GetComponent<SC_CameraJuice>();
            if (juice == null && addCameraJuice)
                issues.Add($"{cam.name}: Missing SC_CameraJuice");
        }

        var globalVolume = FindObjectOfType<Volume>();
        if (globalVolume == null || !globalVolume.isGlobal)
            issues.Add("No Global Volume in scene");
        else if (globalVolume.profile == null)
            issues.Add("Global Volume has no profile assigned");

        string message = "Validation Results:\n\n";
        if (ok.Count > 0)
        {
            message += "✅ PASS:\n" + string.Join("\n", ok) + "\n\n";
        }
        if (issues.Count > 0)
        {
            message += "❌ ISSUES:\n" + string.Join("\n", issues);
        }
        else
        {
            message += "All checks passed!";
        }

        EditorUtility.DisplayDialog("Validation", message, "OK");
    }
}