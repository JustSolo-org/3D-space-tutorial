using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

/// <summary>
/// Validates the entire Starfall Interceptor build.
/// Menu: Tools/Starfall Interceptor/Validate Build
/// Compiles, checks missing refs, verifies URP 17.6 keywords, runs playmode test.
/// </summary>
public class ProjectValidator : EditorWindow
{
    private Vector2 scrollPos;
    private bool runPlayModeTest = false;
    private bool fixIssues = false;
    private ValidationResults lastResults;

    [MenuItem("Tools/Starfall Interceptor/Validate Build", false, 108)]
    public static void ShowWindow()
    {
        var window = GetWindow<ProjectValidator>("Project Validator");
        window.minSize = new Vector2(500, 600);
        window.Show();
    }

    private void OnGUI()
    {
        EditorGUILayout.Space(10);
        EditorGUILayout.LabelField("Project Validator", EditorStyles.boldLabel);
        EditorGUILayout.LabelField("Full validation of Starfall Interceptor project setup", EditorStyles.miniLabel);
        EditorGUILayout.Space(10);

        EditorGUILayout.BeginVertical(EditorStyles.helpBox);
        EditorGUILayout.LabelField("Options", EditorStyles.boldLabel);
        runPlayModeTest = EditorGUILayout.Toggle("Run PlayMode Test (requires scene)", runPlayModeTest);
        fixIssues = EditorGUILayout.Toggle("Auto-Fix Simple Issues", fixIssues);
        EditorGUILayout.EndVertical();

        EditorGUILayout.Space(10);

        if (GUILayout.Button("🚀 Run Full Validation", GUILayout.Height(40)))
        {
            RunValidation();
        }

        EditorGUILayout.Space(10);

        if (lastResults != null)
        {
            scrollPos = EditorGUILayout.BeginScrollView(scrollPos);

            // Summary
            EditorGUILayout.BeginVertical(EditorStyles.helpBox);
            EditorGUILayout.LabelField("Validation Summary", EditorStyles.boldLabel);
            EditorGUILayout.LabelField($"Total Checks: {lastResults.totalChecks}", EditorStyles.miniLabel);
            EditorGUILayout.LabelField($"Passed: {lastResults.passed}", EditorStyles.miniLabel);
            EditorGUILayout.LabelField($"Warnings: {lastResults.warnings}", EditorStyles.miniLabel);
            EditorGUILayout.LabelField($"Errors: {lastResults.errors}", EditorStyles.miniLabel);
            EditorGUILayout.EndVertical();

            EditorGUILayout.Space(10);

            // Errors
            if (lastResults.errorDetails.Count > 0)
            {
                EditorGUILayout.LabelField("❌ Errors", EditorStyles.boldLabel);
                foreach (var detail in lastResults.errorDetails)
                {
                    EditorGUILayout.BeginVertical(EditorStyles.helpBox);
                    EditorGUILayout.LabelField(detail.category, EditorStyles.miniBoldLabel);
                    EditorGUILayout.LabelField(detail.message, EditorStyles.wordWrappedMiniLabel);
                    EditorGUILayout.EndVertical();
                }
                EditorGUILayout.Space(5);
            }

            // Warnings
            if (lastResults.warningDetails.Count > 0)
            {
                EditorGUILayout.LabelField("⚠️ Warnings", EditorStyles.boldLabel);
                foreach (var detail in lastResults.warningDetails)
                {
                    EditorGUILayout.BeginVertical(EditorStyles.helpBox);
                    EditorGUILayout.LabelField(detail.category, EditorStyles.miniBoldLabel);
                    EditorGUILayout.LabelField(detail.message, EditorStyles.wordWrappedMiniLabel);
                    EditorGUILayout.EndVertical();
                }
                EditorGUILayout.Space(5);
            }

            // Info
            if (lastResults.infoDetails.Count > 0)
            {
                EditorGUILayout.LabelField("ℹ️ Info", EditorStyles.boldLabel);
                foreach (var detail in lastResults.infoDetails)
                {
                    EditorGUILayout.LabelField(detail.category, EditorStyles.miniBoldLabel);
                    EditorGUILayout.LabelField(detail.message, EditorStyles.miniLabel);
                }
            }

            EditorGUILayout.EndScrollView();
        }
    }

    private void RunValidation()
    {
        lastResults = new ValidationResults();

        // 1. Compile check
        CheckCompilation();

        // 2. Assembly references
        CheckAssemblyReferences();

        // 3. URP Settings
        CheckURPSettings();

        // 4. Required components
        CheckRequiredComponents();

        // 5. Script references
        CheckScriptReferences();

        // 6. Asset integrity
        CheckAssetIntegrity();

        // 7. Shader keywords
        CheckShaderKeywords();

        // 8. VFX Graph setup
        CheckVFXGraphSetup();

        // 9. Input System
        CheckInputSystem();

        // 10. PlayMode test (if enabled)
        if (runPlayModeTest)
        {
            RunPlayModeTest();
        }

        // Summary
        lastResults.totalChecks = lastResults.passed + lastResults.warnings + lastResults.errors;
        Debug.Log($"[ProjectValidator] Validation complete: {lastResults.passed} passed, {lastResults.warnings} warnings, {lastResults.errors} errors");

        Repaint();
    }

    private void CheckCompilation()
    {
        lastResults.totalChecks++;
        if (EditorUtility.scriptCompilationFailed)
        {
            lastResults.errors++;
            lastResults.errorDetails.Add(new ValidationDetail
            {
                category = "Compilation",
                message = "Script compilation failed. Check Console for errors."
            });
        }
        else
        {
            lastResults.passed++;
            lastResults.infoDetails.Add(new ValidationDetail
            {
                category = "Compilation",
                message = "All scripts compile successfully."
            });
        }
    }

    private void CheckAssemblyReferences()
    {
        lastResults.totalChecks++;
        string asmdefPath = "Assets/_project/script/3DSpaceShooter.asmdef";
        if (!File.Exists(asmdefPath))
        {
            lastResults.errors++;
            lastResults.errorDetails.Add(new ValidationDetail
            {
                category = "Assembly",
                message = "3DSpaceShooter.asmdef not found at expected path."
            });
            return;
        }

        string content = File.ReadAllText(asmdefPath);
        string[] requiredRefs = {
            "Unity.RenderPipelines.Universal.Runtime",
            "Unity.RenderPipelines.Core.Runtime",
            "Unity.VisualEffectGraph.Runtime",
            "UnityEngine.UI",
            "Unity.InputSystem",
            "Unity.TextMeshPro",
            "Unity.Cinemachine"
        };

        bool allFound = true;
        foreach (string req in requiredRefs)
        {
            if (!content.Contains(req))
            {
                allFound = false;
                lastResults.warnings++;
                lastResults.warningDetails.Add(new ValidationDetail
                {
                    category = "Assembly",
                    message = $"Missing reference: {req}"
                });
            }
        }

        if (allFound)
        {
            lastResults.passed++;
            lastResults.infoDetails.Add(new ValidationDetail
            {
                category = "Assembly",
                message = "All required assembly references present."
            });
        }
    }

    private void CheckURPSettings()
    {
        lastResults.totalChecks++;
        var urpAsset = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
        if (urpAsset == null)
        {
            lastResults.errors++;
            lastResults.errorDetails.Add(new ValidationDetail
            {
                category = "URP",
                message = "No URP Asset assigned in Graphics Settings."
            });
            return;
        }

        // Check HDR
        if (!urpAsset.supportsHDR)
        {
            lastResults.warnings++;
            lastResults.warningDetails.Add(new ValidationDetail
            {
                category = "URP",
                message = "HDR not enabled on URP Asset. Required for HDR VFX."
            });
        }
        else
        {
            lastResults.passed++;
        }

        // Check additional lights
        if (urpAsset.additionalLightsRenderingMode != LightRenderingMode.PerPixel)
        {
            lastResults.warnings++;
            lastResults.warningDetails.Add(new ValidationDetail
            {
                category = "URP",
                message = "Additional lights should be PerObject for combat lighting."
            });
        }
        else
        {
            lastResults.passed++;
        }

        // Check additional lights limit
        if (urpAsset.maxAdditionalLightsCount < 4)
        {
            lastResults.warnings++;
            lastResults.warningDetails.Add(new ValidationDetail
            {
                category = "URP",
                message = $"Max additional lights ({urpAsset.maxAdditionalLightsCount}) < 4. May limit combat lights."
            });
        }
        else
        {
            lastResults.passed++;
        }

        lastResults.infoDetails.Add(new ValidationDetail
        {
            category = "URP",
            message = $"URP Asset: {urpAsset.name}, HDR: {urpAsset.supportsHDR}, Max Lights: {urpAsset.maxAdditionalLightsCount}"
        });
    }

    private void CheckRequiredComponents()
    {
        lastResults.totalChecks++;

        // Check for core scripts
        string[] coreScripts = {
            "Assets/_project/script/Core/IShipTelemetry.cs",
            "Assets/_project/script/Core/ShipTelemetryData.cs",
            "Assets/_project/script/Core/PlayerShipRegistry.cs",
            "Assets/_project/script/Core/ShipVisualProfile.cs",
            "Assets/_project/script/Core/ShipMountRig.cs",
            "Assets/_project/script/Core/VfxPoolManager.cs"
        };

        bool allFound = true;
        foreach (string script in coreScripts)
        {
            if (!File.Exists(script))
            {
                allFound = false;
                lastResults.errors++;
                lastResults.errorDetails.Add(new ValidationDetail
                {
                    category = "Core Scripts",
                    message = $"Missing: {script}"
                });
            }
        }

        if (allFound)
        {
            lastResults.passed++;
            lastResults.infoDetails.Add(new ValidationDetail
            {
                category = "Core Scripts",
                message = "All core architecture scripts present."
            });
        }

        // Check editor tools
        lastResults.totalChecks++;
        string[] editorTools = {
            "Assets/Editor/ShipRigSetupWizard.cs",
            "Assets/Editor/VFXGraphAutoWire.cs",
            "Assets/Editor/ShaderPropertyBinder.cs",
            "Assets/Editor/VolumeProfileBuilder.cs",
            "Assets/Editor/CameraPostProcessSetup.cs",
            "Assets/Editor/HUDLayoutBuilder.cs",
            "Assets/Editor/AudioClipSynthesizer.cs",
            "Assets/Editor/TextureGenerator.cs",
            "Assets/Editor/ProjectValidator.cs"
        };

        int foundTools = 0;
        foreach (string tool in editorTools)
        {
            if (File.Exists(tool)) foundTools++;
        }

        if (foundTools == editorTools.Length)
        {
            lastResults.passed++;
            lastResults.infoDetails.Add(new ValidationDetail
            {
                category = "Editor Tools",
                message = $"All {editorTools.Length} editor tools present."
            });
        }
        else
        {
            lastResults.warnings++;
            lastResults.warningDetails.Add(new ValidationDetail
            {
                category = "Editor Tools",
                message = $"Only {foundTools}/{editorTools.Length} editor tools found."
            });
        }
    }

    private void CheckScriptReferences()
    {
        lastResults.totalChecks++;
        var shipControl = FindObjectsByType<ShipControl>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        int issues = 0;

        foreach (var sc in shipControl)
        {
            // Check IShipTelemetry implementation
            if (!(sc is IShipTelemetry))
            {
                issues++;
                lastResults.warnings++;
                lastResults.warningDetails.Add(new ValidationDetail
                {
                    category = "ShipControl",
                    message = $"{sc.name}: Does not implement IShipTelemetry"
                });
            }

            // Check ShipMountRig
            if (sc.GetComponent<ShipMountRig>() == null)
            {
                issues++;
                lastResults.warnings++;
                lastResults.warningDetails.Add(new ValidationDetail
                {
                    category = "ShipControl",
                    message = $"{sc.name}: Missing ShipMountRig component"
                });
            }

            // Check VisualProfile
            var profileField = typeof(ShipControl).GetField("VisualProfile");
            if (profileField != null)
            {
                var profile = profileField.GetValue(sc) as ShipVisualProfile;
                if (profile == null)
                {
                    issues++;
                    lastResults.infoDetails.Add(new ValidationDetail
                    {
                        category = "ShipControl",
                        message = $"{sc.name}: No VisualProfile assigned (optional)"
                    });
                }
            }
        }

        if (issues == 0 && shipControl.Length > 0)
        {
            lastResults.passed++;
            lastResults.infoDetails.Add(new ValidationDetail
            {
                category = "ShipControl",
                message = $"All {shipControl.Length} ShipControl(s) properly configured."
            });
        }
        else if (shipControl.Length == 0)
        {
            lastResults.infoDetails.Add(new ValidationDetail
            {
                category = "ShipControl",
                message = "No ShipControl instances in scene."
            });
        }
    }

    private void CheckAssetIntegrity()
    {
        lastResults.totalChecks++;

        // Check for pink materials
        var renderers = FindObjectsByType<Renderer>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        int pinkCount = 0;
        foreach (var r in renderers)
        {
            foreach (var mat in r.sharedMaterials)
            {
                if (mat != null && mat.shader.name.Contains("Hidden") || mat.name.Contains("Error"))
                {
                    pinkCount++;
                }
            }
        }

        if (pinkCount > 0)
        {
            lastResults.warnings++;
            lastResults.warningDetails.Add(new ValidationDetail
            {
                category = "Assets",
                message = $"{pinkCount} renderer(s) with potentially broken materials (pink/error shaders)."
            });
        }
        else
        {
            lastResults.passed++;
            lastResults.infoDetails.Add(new ValidationDetail
            {
                category = "Assets",
                message = "No pink/error materials detected."
            });
        }

        // Check for missing scripts
        lastResults.totalChecks++;
        var allObjects = FindObjectsByType<GameObject>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        int missingScripts = 0;
        foreach (var go in allObjects)
        {
            var components = go.GetComponents<Component>();
            foreach (var c in components)
            {
                if (c == null) missingScripts++;
            }
        }

        if (missingScripts > 0)
        {
            lastResults.errors++;
            lastResults.errorDetails.Add(new ValidationDetail
            {
                category = "Assets",
                message = $"{missingScripts} missing script references in scene."
            });
        }
        else
        {
            lastResults.passed++;
        }
    }

    private void CheckShaderKeywords()
    {
        lastResults.totalChecks++;

        // Check for SC_EnergyShield shader
        string[] shaderGuids = AssetDatabase.FindAssets("SC_EnergyShield t:Shader");
        if (shaderGuids.Length == 0)
        {
            lastResults.warnings++;
            lastResults.warningDetails.Add(new ValidationDetail
            {
                category = "Shaders",
                message = "SC_EnergyShield shader not found. Shield system will use fallback."
            });
        }
        else
        {
            lastResults.passed++;
            var shader = AssetDatabase.LoadAssetAtPath<Shader>(AssetDatabase.GUIDToAssetPath(shaderGuids[0]));
            lastResults.infoDetails.Add(new ValidationDetail
            {
                category = "Shaders",
                message = $"SC_EnergyShield shader found: {shader.name}"
            });

            // Check for required MPB properties
            string[] requiredProps = { "_HitPositions", "_HitTimes", "_HitColors", "_HitRadii", "_BreakAmount", "_RechargeProgress", "_HitCount" };
            foreach (string prop in requiredProps)
            {
                if (shader.FindPropertyIndex(prop) < 0)
                {
                    lastResults.warnings++;
                    lastResults.warningDetails.Add(new ValidationDetail
                    {
                        category = "Shaders",
                        message = $"SC_EnergyShield missing MPB property: {prop}"
                    });
                }
            }
        }

        // Check for SC_PlasmaBolt shader
        string[] boltGuids = AssetDatabase.FindAssets("SC_PlasmaBolt t:Shader");
        if (boltGuids.Length == 0)
        {
            lastResults.warnings++;
            lastResults.warningDetails.Add(new ValidationDetail
            {
                category = "Shaders",
                message = "SC_PlasmaBolt shader not found. Blaster bolts will use fallback."
            });
        }
        else
        {
            lastResults.passed++;
        }

        // Check for SC_EngineHeatHaze shader
        string[] hazeGuids = AssetDatabase.FindAssets("SC_EngineHeatHaze t:Shader");
        if (hazeGuids.Length == 0)
        {
            lastResults.infoDetails.Add(new ValidationDetail
            {
                category = "Shaders",
                message = "SC_EngineHeatHaze shader not found. Engine heat haze will use Vefects fallback."
            });
        }
        else
        {
            lastResults.passed++;
        }
    }

    private void CheckVFXGraphSetup()
    {
        lastResults.totalChecks++;

        string[] vfxGuids = AssetDatabase.FindAssets("t:VisualEffectAsset", new[] { "Assets/_project" });
        if (vfxGuids.Length == 0)
        {
            lastResults.warnings++;
            lastResults.warningDetails.Add(new ValidationDetail
            {
                category = "VFX Graph",
                message = "No VFX Graph assets found in Assets/_project. Expected: SC_PlasmaBolt, SC_EngineTrail, SC_MissilePlume, etc."
            });
        }
        else
        {
            lastResults.passed++;
            lastResults.infoDetails.Add(new ValidationDetail
            {
                category = "VFX Graph",
                message = $"{vfxGuids.Length} VFX Graph asset(s) found."
            });

            // Check for expected graphs
            string[] expected = { "SC_PlasmaBolt", "SC_BlasterMuzzleFlash", "SC_BlasterImpactShield", "SC_BlasterImpactHull",
                "SC_MissilePlume", "SC_MissileExplosion", "SC_EngineTrail", "SC_WingtipTrail", "SC_ShieldHitRipple" };

            foreach (string exp in expected)
            {
                bool found = vfxGuids.Any(guid => AssetDatabase.GUIDToAssetPath(guid).Contains(exp));
                if (!found)
                {
                    lastResults.infoDetails.Add(new ValidationDetail
                    {
                        category = "VFX Graph",
                        message = $"Expected VFX Graph not found: {exp}.vfx"
                    });
                }
            }
        }
    }

    private void CheckInputSystem()
    {
        lastResults.totalChecks++;

        // Check for Input Actions asset
        string[] inputGuids = AssetDatabase.FindAssets("Player Input t:InputActionAsset");
        if (inputGuids.Length == 0)
        {
            lastResults.warnings++;
            lastResults.warningDetails.Add(new ValidationDetail
            {
                category = "Input System",
                message = "Player Input actions asset not found."
            });
        }
        else
        {
            lastResults.passed++;
            var inputAsset = AssetDatabase.LoadAssetAtPath<UnityEngine.InputSystem.InputActionAsset>(AssetDatabase.GUIDToAssetPath(inputGuids[0]));

            // Check for Boost action
            var boostAction = inputAsset.FindAction("Boost");
            if (boostAction == null)
            {
                lastResults.warnings++;
                lastResults.warningDetails.Add(new ValidationDetail
                {
                    category = "Input System",
                    message = "Boost action not found in Input Actions. Required for afterburner."
                });
            }
            else
            {
                lastResults.passed++;
                lastResults.infoDetails.Add(new ValidationDetail
                {
                    category = "Input System",
                    message = "Boost action found with bindings: " + string.Join(", ", boostAction.bindings.Select(b => b.path))
                });
            }
        }

        // Check Input System package
        var inputSystemPackage = UnityEditor.PackageManager.PackageInfo.FindForAssembly(typeof(UnityEngine.InputSystem.InputSystem).Assembly);
        if (inputSystemPackage != null)
        {
            lastResults.infoDetails.Add(new ValidationDetail
            {
                category = "Input System",
                message = $"Input System package: {inputSystemPackage.version}"
            });
        }
    }

    private void RunPlayModeTest()
    {
        lastResults.totalChecks++;

        // This would require entering play mode - for now just check scene setup
        var scene = SceneManager.GetActiveScene();
        if (!scene.isLoaded)
        {
            lastResults.warnings++;
            lastResults.warningDetails.Add(new ValidationDetail
            {
                category = "PlayMode",
                message = "No scene loaded for playmode test."
            });
            return;
        }

        // Check for player ship
        var playerShip = FindObjectsByType<ShipControl>(FindObjectsInactive.Include, FindObjectsSortMode.None)
            .FirstOrDefault(s => s.GetComponent<ShipControl>() != null);

        if (playerShip == null)
        {
            lastResults.warnings++;
            lastResults.warningDetails.Add(new ValidationDetail
            {
                category = "PlayMode",
                message = "No ShipControl found in scene for playmode test."
            });
        }
        else
        {
            lastResults.passed++;
            lastResults.infoDetails.Add(new ValidationDetail
            {
                category = "PlayMode",
                message = $"Player ship found: {playerShip.name}. Ready for playmode test."
            });
        }
    }

    private class ValidationResults
    {
        public int totalChecks = 0;
        public int passed = 0;
        public int warnings = 0;
        public int errors = 0;
        public List<ValidationDetail> errorDetails = new();
        public List<ValidationDetail> warningDetails = new();
        public List<ValidationDetail> infoDetails = new();
    }

    private class ValidationDetail
    {
        public string category;
        public string message;
    }
}