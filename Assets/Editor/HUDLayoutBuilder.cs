using System.Collections.Generic;
using System.IO;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Procedurally constructs the BF6 + AC8 inspired Star Citizen Flight HUD hierarchy on Canvas.
/// Menu: Tools/Star Citizen Upgrade/Build Flight HUD
/// </summary>
public class HUDLayoutBuilder : EditorWindow
{
    private const string HudSpritesDir = "Assets/_project/Generated/UI";
    private const string RwrAlarmClipPath = "Assets/ThirdParty_Free/Audio/EndlessSky_PD/alarm.wav";

    private Canvas targetCanvas;
    private TMP_FontAsset orbitronFont;
    private ShipVisualProfile activeProfile;
    private bool createNewCanvas = true;
    private string canvasName = "FlightHUD_Canvas";
    private Vector2 referenceResolution = new Vector2(1920, 1080);

    // HUD Theme colors (Star Citizen + BF6 Cyan/Amber default)
    private Color themePrimary = new Color(0.2f, 0.9f, 1f, 1f);
    private Color themeSecondary = new Color(0.1f, 0.72f, 0.98f, 1f);
    private Color themeWarning = new Color(1f, 0.68f, 0.15f, 1f);
    private Color themeCritical = new Color(1f, 0.18f, 0.18f, 1f);
    private Color themeBackground = new Color(0.02f, 0.06f, 0.1f, 0.28f);

    private Sprite _fpvSprite;
    private Sprite _diamondSprite;
    private Sprite _rwrRingSprite;
    private Sprite _caretSprite;

    [MenuItem("Tools/Star Citizen Upgrade/Build Flight HUD", false, 105)]
    public static void ShowWindow()
    {
        var window = GetWindow<HUDLayoutBuilder>("HUD Layout Builder");
        window.minSize = new Vector2(500, 700);
        window.Show();
    }

    /// <summary>
    /// Non-interactive build entry point for automated setup / validation.
    /// Rebuilds or updates FlightHUD_Canvas cleanly and saves active scene.
    /// </summary>
    public static bool BuildHeadless(bool cyanDefault = true)
    {
        var builder = CreateInstance<HUDLayoutBuilder>();
        try
        {
            builder.ResolveDefaults(preferCyan: cyanDefault);
            if (builder.orbitronFont == null)
            {
                Debug.LogError("[HUDLayoutBuilder] Orbitron-Regular SDF font not found.");
                return false;
            }

            bool ok = builder.BuildHUDInternal(showDialog: false);
            if (ok)
            {
                EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
                EditorSceneManager.SaveOpenScenes();
            }
            return ok;
        }
        finally
        {
            DestroyImmediate(builder);
        }
    }

    private void OnEnable()
    {
        ResolveDefaults(preferCyan: true);
    }

    private void ResolveDefaults(bool preferCyan)
    {
        string[] fontGuids = AssetDatabase.FindAssets("Orbitron-Regular SDF t:TMP_FontAsset");
        if (fontGuids.Length > 0)
        {
            orbitronFont = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(AssetDatabase.GUIDToAssetPath(fontGuids[0]));
        }

        string[] profileGuids = AssetDatabase.FindAssets("t:ShipVisualProfile", new[] { "Assets/_project" });
        if (profileGuids.Length > 0)
        {
            activeProfile = AssetDatabase.LoadAssetAtPath<ShipVisualProfile>(AssetDatabase.GUIDToAssetPath(profileGuids[0]));
        }

        if (preferCyan)
        {
            themePrimary = new Color(0.2f, 0.9f, 1f, 1f);
            themeSecondary = new Color(0.1f, 0.72f, 0.98f, 1f);
        }

        var existingHud = FindAnyObjectByType<SC_FlightHUD>(FindObjectsInactive.Include);
        if (existingHud != null)
        {
            targetCanvas = existingHud.GetComponent<Canvas>();
            createNewCanvas = targetCanvas == null;
        }
        else
        {
            targetCanvas = null;
            createNewCanvas = true;
        }
    }

    private void OnGUI()
    {
        EditorGUILayout.Space(10);
        EditorGUILayout.LabelField("Flight HUD Builder (BF6 + AC8 Grade)", EditorStyles.boldLabel);
        EditorGUILayout.LabelField("Procedurally builds collimated vector HUD with Orbitron SDF", EditorStyles.miniLabel);
        EditorGUILayout.Space(10);

        EditorGUILayout.BeginVertical(EditorStyles.helpBox);
        EditorGUILayout.LabelField("Canvas", EditorStyles.boldLabel);
        createNewCanvas = EditorGUILayout.Toggle("Create New Canvas", createNewCanvas);
        if (!createNewCanvas)
        {
            targetCanvas = (Canvas)EditorGUILayout.ObjectField("Target Canvas", targetCanvas, typeof(Canvas), true);
        }
        else
        {
            canvasName = EditorGUILayout.TextField("Canvas Name", canvasName);
            referenceResolution = EditorGUILayout.Vector2Field("Reference Resolution", referenceResolution);
        }
        EditorGUILayout.EndVertical();

        EditorGUILayout.Space(10);

        EditorGUILayout.BeginVertical(EditorStyles.helpBox);
        EditorGUILayout.LabelField("Typography", EditorStyles.boldLabel);
        orbitronFont = (TMP_FontAsset)EditorGUILayout.ObjectField("Orbitron SDF Font", orbitronFont, typeof(TMP_FontAsset), false);
        if (orbitronFont == null)
        {
            EditorGUILayout.HelpBox("Orbitron-Regular SDF font not found. Place at Assets/_project/Fonts/Orbitron-Regular SDF.asset", MessageType.Warning);
        }
        EditorGUILayout.EndVertical();

        EditorGUILayout.Space(10);

        EditorGUILayout.BeginVertical(EditorStyles.helpBox);
        EditorGUILayout.LabelField("HUD Theme Colors (Battlefield 6 / Star Citizen Presets)", EditorStyles.boldLabel);

        EditorGUILayout.BeginHorizontal();
        if (GUILayout.Button("Amber (BF6 Default)"))
        {
            themePrimary = new Color(1f, 0.85f, 0.2f, 1f);
            themeSecondary = new Color(1f, 0.7f, 0.1f, 1f);
        }
        if (GUILayout.Button("Cyan (SC Style)"))
        {
            themePrimary = new Color(0.2f, 0.9f, 1f, 1f);
            themeSecondary = new Color(0.1f, 0.72f, 0.98f, 1f);
        }
        EditorGUILayout.EndHorizontal();

        EditorGUILayout.BeginHorizontal();
        if (GUILayout.Button("Green (A-10 Style)"))
        {
            themePrimary = new Color(0.2f, 1f, 0.3f, 1f);
            themeSecondary = new Color(0.1f, 0.8f, 0.2f, 1f);
        }
        if (GUILayout.Button("Red (Hostile)"))
        {
            themePrimary = new Color(1f, 0.2f, 0.2f, 1f);
            themeSecondary = new Color(1f, 0.1f, 0.1f, 1f);
        }
        EditorGUILayout.EndHorizontal();

        EditorGUILayout.BeginHorizontal();
        if (GUILayout.Button("White (Clean)"))
        {
            themePrimary = Color.white;
            themeSecondary = new Color(0.8f, 0.8f, 0.8f, 1f);
        }
        if (GUILayout.Button("Use Profile Colors") && activeProfile != null)
        {
            themePrimary = activeProfile.blasterColor;
            themeSecondary = activeProfile.engineColor;
        }
        EditorGUILayout.EndHorizontal();

        themePrimary = EditorGUILayout.ColorField("Primary (Text/Elements)", themePrimary);
        themeSecondary = EditorGUILayout.ColorField("Secondary (Accents)", themeSecondary);
        themeWarning = EditorGUILayout.ColorField("Warning", themeWarning);
        themeCritical = EditorGUILayout.ColorField("Critical", themeCritical);
        EditorGUILayout.EndVertical();

        EditorGUILayout.Space(10);

        if (GUILayout.Button("Build Flight HUD", GUILayout.Height(46)))
        {
            BuildHUD();
        }

        EditorGUILayout.Space(5);

        if (GUILayout.Button("Validate Existing HUD"))
        {
            ValidateHUD();
        }
    }

    private void BuildHUD()
    {
        BuildHUDInternal(showDialog: true);
    }

    private bool BuildHUDInternal(bool showDialog)
    {
        if (orbitronFont == null)
        {
            if (showDialog)
                EditorUtility.DisplayDialog("Missing Font", "Orbitron-Regular SDF font required. Find it at Assets/_project/Fonts/Orbitron-Regular SDF.asset", "OK");
            return false;
        }

        EnsureHudSprites();

        Canvas canvas = ResolveOrCreateHudCanvas();
        if (canvas == null)
        {
            if (showDialog) EditorUtility.DisplayDialog("Error", "No target canvas selected.", "OK");
            return false;
        }

        // Remove any prior HUD_Root to keep rebuilds 100% idempotent without duplicate elements
        Transform oldRoot = canvas.transform.Find("HUD_Root");
        if (oldRoot != null)
        {
            Undo.DestroyObjectImmediate(oldRoot.gameObject);
        }

        var hudRoot = CreateHUDRoot(canvas.transform);
        CreateCenterSuite(hudRoot);
        CreateLeftTape(hudRoot);
        CreateHeadingCompass(hudRoot);
        CreateTargetingSuite(hudRoot);
        CreateRWRThreatRing(hudRoot);
        SC_HUDTheme defaultTheme = CreateHUDThemeAssets();
        AddHUDController(canvas.gameObject, hudRoot, defaultTheme);

        EditorUtility.SetDirty(canvas);
        AssetDatabase.SaveAssets();
        Selection.activeGameObject = canvas.gameObject;

        if (showDialog)
        {
            EditorUtility.DisplayDialog("HUD Built Successfully",
                $"Flight HUD constructed cleanly on {canvas.name}.",
                "OK");
        }
        return true;
    }

    private Canvas ResolveOrCreateHudCanvas()
    {
        Canvas canvas = null;
        if (targetCanvas != null && !createNewCanvas)
        {
            canvas = targetCanvas;
            Undo.RecordObject(canvas, "Build HUD");
            return canvas;
        }

        GameObject existing = GameObject.Find(canvasName);
        if (existing != null)
        {
            canvas = existing.GetComponent<Canvas>();
        }

        if (canvas == null)
        {
            var go = new GameObject(canvasName);
            canvas = go.AddComponent<Canvas>();
            Undo.RegisterCreatedObjectUndo(go, "Create HUD Canvas");
        }

        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        // Negative sorting order ensures flight telemetry sits behind pause/start/results modals.
        canvas.sortingOrder = -5;

        var scaler = canvas.GetComponent<CanvasScaler>() ?? canvas.gameObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = referenceResolution;
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = 0.5f;

        // No GraphicRaycaster needed because FlightHUD is non-interactive telemetry.
        var raycaster = canvas.GetComponent<GraphicRaycaster>();
        if (raycaster != null) DestroyImmediate(raycaster);

        return canvas;
    }

    private void EnsureHudSprites()
    {
        if (!AssetDatabase.IsValidFolder("Assets/_project/Generated"))
            AssetDatabase.CreateFolder("Assets/_project", "Generated");
        if (!AssetDatabase.IsValidFolder(HudSpritesDir))
            AssetDatabase.CreateFolder("Assets/_project/Generated", "UI");

        _fpvSprite = EnsureGeneratedRingVectorSprite($"{HudSpritesDir}/SC_FPV_Vector.png", 128, isFpv: true, isRwr: false);
        _diamondSprite = EnsureGeneratedDiamondSprite($"{HudSpritesDir}/SC_HollowDiamond.png", 128);
        _rwrRingSprite = EnsureGeneratedRingVectorSprite($"{HudSpritesDir}/SC_HollowRing_RWR.png", 256, isFpv: false, isRwr: true);
        _caretSprite = EnsureGeneratedCaretSprite($"{HudSpritesDir}/SC_Caret.png", 64);

        AssetDatabase.Refresh();

        _fpvSprite = AssetDatabase.LoadAssetAtPath<Sprite>($"{HudSpritesDir}/SC_FPV_Vector.png");
        _diamondSprite = AssetDatabase.LoadAssetAtPath<Sprite>($"{HudSpritesDir}/SC_HollowDiamond.png");
        _rwrRingSprite = AssetDatabase.LoadAssetAtPath<Sprite>($"{HudSpritesDir}/SC_HollowRing_RWR.png");
        _caretSprite = AssetDatabase.LoadAssetAtPath<Sprite>($"{HudSpritesDir}/SC_Caret.png");
    }

    private Sprite EnsureGeneratedRingVectorSprite(string assetPath, int size, bool isFpv, bool isRwr)
    {
        if (!File.Exists(assetPath))
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            var pixels = new Color32[size * size];
            float half = size * 0.5f;
            float outerR = isFpv ? size * 0.24f : size * 0.44f;
            float thickness = isFpv ? 2.5f : 2.2f;
            float innerR = isRwr ? size * 0.22f : -10f;

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = (x + 0.5f) - half;
                    float dy = (y + 0.5f) - half;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    float a = 0f;

                    // Outer circle stroke
                    float dOuter = Mathf.Abs(r - outerR);
                    if (dOuter < thickness) a = Mathf.Max(a, 1f - dOuter / thickness);

                    if (isFpv)
                    {
                        // Horizontal aircraft wings extending outside circle
                        if (Mathf.Abs(dy) < 2.2f && Mathf.Abs(dx) >= outerR && Mathf.Abs(dx) <= size * 0.46f)
                            a = Mathf.Max(a, 1f - Mathf.Abs(dy) / 2.2f);
                        // Top vertical tail fin extending above circle
                        if (Mathf.Abs(dx) < 2.2f && dy >= outerR && dy <= size * 0.44f)
                            a = Mathf.Max(a, 1f - Mathf.Abs(dx) / 2.2f);
                    }

                    if (isRwr)
                    {
                        float dInner = Mathf.Abs(r - innerR);
                        if (dInner < 1.6f) a = Mathf.Max(a, 0.55f * (1f - dInner / 1.6f));

                        // Cardinal tick marks every 45 deg around outer perimeter
                        float angle = Mathf.Atan2(dy, dx);
                        float nearestTick = Mathf.Round(angle / (Mathf.PI * 0.25f)) * (Mathf.PI * 0.25f);
                        float arcDist = Mathf.Abs(angle - nearestTick) * r;
                        if (arcDist < 1.5f && r >= outerR - 6f && r <= outerR + 6f)
                            a = Mathf.Max(a, 0.8f);

                        // Subtle translucent background fill inside ring only
                        if (r < outerR && a < 0.1f) a = 0.08f;
                    }

                    byte alpha = (byte)Mathf.Clamp(Mathf.RoundToInt(a * 255f), 0, 255);
                    pixels[y * size + x] = new Color32(255, 255, 255, alpha);
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply();
            File.WriteAllBytes(assetPath, tex.EncodeToPNG());
            DestroyImmediate(tex);
            AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceUpdate);
        }

        ConfigureSpriteImporter(assetPath);
        return AssetDatabase.LoadAssetAtPath<Sprite>(assetPath);
    }

    private Sprite EnsureGeneratedDiamondSprite(string assetPath, int size)
    {
        if (!File.Exists(assetPath))
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            var pixels = new Color32[size * size];
            float half = size * 0.5f;
            float radius = size * 0.41f;
            float stroke = 2.6f;

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = Mathf.Abs((x + 0.5f) - half);
                    float dy = Mathf.Abs((y + 0.5f) - half);
                    float manhattan = dx + dy;
                    float d = Mathf.Abs(manhattan - radius) * 0.7071f;
                    float a = d < stroke ? 1f - d / stroke : 0f;
                    byte alpha = (byte)Mathf.Clamp(Mathf.RoundToInt(a * 255f), 0, 255);
                    pixels[y * size + x] = new Color32(255, 255, 255, alpha);
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply();
            File.WriteAllBytes(assetPath, tex.EncodeToPNG());
            DestroyImmediate(tex);
            AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceUpdate);
        }

        ConfigureSpriteImporter(assetPath);
        return AssetDatabase.LoadAssetAtPath<Sprite>(assetPath);
    }

    private Sprite EnsureGeneratedCaretSprite(string assetPath, int size)
    {
        if (!File.Exists(assetPath))
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            var pixels = new Color32[size * size];
            float half = size * 0.5f;

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    // Downward pointing triangle in middle 60% of frame
                    float ny = (float)y / size; // 0 bottom, 1 top
                    float dx = Mathf.Abs((x + 0.5f) - half) / half;
                    bool inside = ny >= 0.2f && ny <= 0.8f && dx <= (ny - 0.2f) * 0.9f;
                    pixels[y * size + x] = inside ? new Color32(255, 255, 255, 255) : new Color32(255, 255, 255, 0);
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply();
            File.WriteAllBytes(assetPath, tex.EncodeToPNG());
            DestroyImmediate(tex);
            AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceUpdate);
        }

        ConfigureSpriteImporter(assetPath);
        return AssetDatabase.LoadAssetAtPath<Sprite>(assetPath);
    }

    private static void ConfigureSpriteImporter(string assetPath)
    {
        var ti = AssetImporter.GetAtPath(assetPath) as TextureImporter;
        if (ti != null && (ti.textureType != TextureImporterType.Sprite || !ti.alphaIsTransparency))
        {
            ti.textureType = TextureImporterType.Sprite;
            ti.spriteImportMode = SpriteImportMode.Single;
            ti.alphaIsTransparency = true;
            ti.mipmapEnabled = false;
            ti.SaveAndReimport();
        }
    }

    private Transform CreateHUDRoot(Transform parent)
    {
        var go = new GameObject("HUD_Root");
        go.transform.SetParent(parent, false);
        var rect = go.AddComponent<RectTransform>();
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
        Undo.RegisterCreatedObjectUndo(go, "Create HUD Root");
        return go.transform;
    }

    private void CreateCenterSuite(Transform parent)
    {
        var go = new GameObject("Center_Suite");
        go.transform.SetParent(parent, false);
        var rect = go.AddComponent<RectTransform>();
        rect.anchorMin = new Vector2(0.5f, 0.5f);
        rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = Vector2.zero;
        rect.sizeDelta = new Vector2(800, 800);
        Undo.RegisterCreatedObjectUndo(go, "Create Center Suite");

        // Space combat center suite: clean unobstructed view with Flight Path Marker & Gun Lead Pipper
        // (CombatReticleUI owns the unified screen-center aim crosshair + weapon heat ring)
        CreateFlightPathMarker(go.transform);
        CreateGunLeadPipper(go.transform);
    }

    private void CreatePitchLadder(Transform parent)
    {
        var go = new GameObject("Pitch_Ladder");
        go.transform.SetParent(parent, false);
        var rect = go.AddComponent<RectTransform>();
        rect.anchorMin = new Vector2(0.5f, 0.5f);
        rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = Vector2.zero;
        rect.sizeDelta = new Vector2(520, 720);
        Undo.RegisterCreatedObjectUndo(go, "Create Pitch Ladder");

        // Split Horizon Line (leaves center gap clear for reticle)
        var horizon = new GameObject("Horizon_Line");
        horizon.transform.SetParent(go.transform, false);
        var hRect = horizon.AddComponent<RectTransform>();
        hRect.anchorMin = new Vector2(0.5f, 0.5f);
        hRect.anchorMax = new Vector2(0.5f, 0.5f);
        hRect.pivot = new Vector2(0.5f, 0.5f);
        hRect.sizeDelta = new Vector2(440, 4);
        CreateSplitLine(horizon.transform, 440f, 150f, 2f, new Color(themePrimary.r, themePrimary.g, themePrimary.b, 0.65f));
        Undo.RegisterCreatedObjectUndo(horizon, "Create Horizon Line");

        for (int angle = -90; angle <= 90; angle += 15)
        {
            if (angle == 0) continue;

            var tick = new GameObject($"Pitch_{angle}");
            tick.transform.SetParent(go.transform, false);
            var tRect = tick.AddComponent<RectTransform>();
            tRect.anchorMin = new Vector2(0.5f, 0.5f);
            tRect.anchorMax = new Vector2(0.5f, 0.5f);
            tRect.pivot = new Vector2(0.5f, 0.5f);
            tRect.anchoredPosition = new Vector2(0, angle * 4f);
            float span = angle % 30 == 0 ? 320f : 230f;
            tRect.sizeDelta = new Vector2(span, 2f);
            CreateSplitLine(tick.transform, span, 150f, 1.5f, new Color(themePrimary.r, themePrimary.g, themePrimary.b, 0.45f));

            if (angle % 30 == 0)
            {
                var label = new GameObject($"Label_{angle}");
                label.transform.SetParent(tick.transform, false);
                var lRect = label.AddComponent<RectTransform>();
                lRect.anchorMin = new Vector2(1, 0.5f);
                lRect.anchorMax = new Vector2(1, 0.5f);
                lRect.pivot = new Vector2(0, 0.5f);
                lRect.anchoredPosition = new Vector2(8, 0);
                lRect.sizeDelta = new Vector2(60, 22);

                var tmp = label.AddComponent<TextMeshProUGUI>();
                tmp.font = orbitronFont;
                tmp.text = angle > 0 ? $"+{angle}" : angle.ToString();
                tmp.fontSize = 12;
                tmp.color = new Color(themePrimary.r, themePrimary.g, themePrimary.b, 0.7f);
                tmp.alignment = TextAlignmentOptions.Left;
                tmp.raycastTarget = false;
            }
            Undo.RegisterCreatedObjectUndo(tick, "Create Pitch Tick");
        }
    }

    private static void CreateSplitLine(Transform parent, float totalWidth, float centerGap, float thickness, Color color)
    {
        float armWidth = Mathf.Max(8f, (totalWidth - centerGap) * 0.5f);

        var left = new GameObject("L");
        left.transform.SetParent(parent, false);
        var lRect = left.AddComponent<RectTransform>();
        lRect.anchorMin = new Vector2(0, 0.5f);
        lRect.anchorMax = new Vector2(0, 0.5f);
        lRect.pivot = new Vector2(0, 0.5f);
        lRect.sizeDelta = new Vector2(armWidth, thickness);
        var lImg = left.AddComponent<Image>();
        lImg.color = color;
        lImg.raycastTarget = false;

        var right = new GameObject("R");
        right.transform.SetParent(parent, false);
        var rRect = right.AddComponent<RectTransform>();
        rRect.anchorMin = new Vector2(1, 0.5f);
        rRect.anchorMax = new Vector2(1, 0.5f);
        rRect.pivot = new Vector2(1, 0.5f);
        rRect.sizeDelta = new Vector2(armWidth, thickness);
        var rImg = right.AddComponent<Image>();
        rImg.color = color;
        rImg.raycastTarget = false;
    }

    private void CreateFlightPathMarker(Transform parent)
    {
        var go = new GameObject("Flight_Path_Marker");
        go.transform.SetParent(parent, false);
        var rect = go.AddComponent<RectTransform>();
        rect.anchorMin = new Vector2(0.5f, 0.5f);
        rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = Vector2.zero;
        rect.sizeDelta = new Vector2(46, 46);
        Undo.RegisterCreatedObjectUndo(go, "Create Flight Path Marker");

        var symbol = new GameObject("FPV_Symbol");
        symbol.transform.SetParent(go.transform, false);
        var sRect = symbol.AddComponent<RectTransform>();
        sRect.anchorMin = Vector2.zero;
        sRect.anchorMax = Vector2.one;
        sRect.offsetMin = Vector2.zero;
        sRect.offsetMax = Vector2.zero;
        var sImg = symbol.AddComponent<Image>();
        sImg.sprite = _fpvSprite;
        sImg.color = new Color(themePrimary.r, themePrimary.g, themePrimary.b, 0.9f);
        sImg.raycastTarget = false;

        var fpm = go.AddComponent<SC_FlightPathMarker>();
        fpm.markerTransform = rect;
        fpm.fontAsset = orbitronFont;
        fpm.textColor = themePrimary;
    }

    private void CreateGunLeadPipper(Transform parent)
    {
        var go = new GameObject("Gun_Lead_Pipper");
        go.transform.SetParent(parent, false);
        var rect = go.AddComponent<RectTransform>();
        rect.anchorMin = new Vector2(0.5f, 0.5f);
        rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = Vector2.zero;
        rect.sizeDelta = new Vector2(80, 80);
        Undo.RegisterCreatedObjectUndo(go, "Create Gun Lead Pipper");

        var diamond = new GameObject("Pipper_Diamond");
        diamond.transform.SetParent(go.transform, false);
        var dRect = diamond.AddComponent<RectTransform>();
        dRect.anchorMin = new Vector2(0.5f, 0.5f);
        dRect.anchorMax = new Vector2(0.5f, 0.5f);
        dRect.pivot = new Vector2(0.5f, 0.5f);
        dRect.sizeDelta = new Vector2(36, 36);
        var dImg = diamond.AddComponent<Image>();
        dImg.sprite = _diamondSprite;
        dImg.color = themePrimary;
        dImg.raycastTarget = false;

        // Lock-on box (hollow L-brackets only — no filled interior Image)
        var lockBox = new GameObject("Lock_Box");
        lockBox.transform.SetParent(go.transform, false);
        var lbRect = lockBox.AddComponent<RectTransform>();
        lbRect.anchorMin = new Vector2(0.5f, 0.5f);
        lbRect.anchorMax = new Vector2(0.5f, 0.5f);
        lbRect.pivot = new Vector2(0.5f, 0.5f);
        lbRect.sizeDelta = new Vector2(100, 100);
        CreateCornerBrackets(lockBox.transform, themeWarning, 14f, 2f);

        var statusText = new GameObject("Lock_Status");
        statusText.transform.SetParent(go.transform, false);
        var stRect = statusText.AddComponent<RectTransform>();
        stRect.anchorMin = new Vector2(0.5f, 0.5f);
        stRect.anchorMax = new Vector2(0.5f, 0.5f);
        stRect.pivot = new Vector2(0.5f, 0.5f);
        stRect.anchoredPosition = new Vector2(0, -64);
        stRect.sizeDelta = new Vector2(180, 28);

        var tmp = statusText.AddComponent<TextMeshProUGUI>();
        tmp.font = orbitronFont;
        tmp.text = string.Empty;
        tmp.fontSize = 14;
        tmp.color = themeWarning;
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.raycastTarget = false;

        var glp = go.AddComponent<SC_GunLeadPipper>();
        glp.pipperTransform = rect;
        glp.diamondTransform = dRect;
        glp.lockBoxTransform = lbRect;
        glp.lockStatusText = tmp;
        glp.fontAsset = orbitronFont;
    }

    private void CreateCornerBrackets(Transform parent, Color color, float legLength = 16f, float thickness = 2.5f)
    {
        Vector2[] corners =
        {
            new Vector2(0, 1),
            new Vector2(1, 1),
            new Vector2(0, 0),
            new Vector2(1, 0)
        };

        foreach (var corner in corners)
        {
            var bracket = new GameObject($"Bracket_{corner.x}_{corner.y}");
            bracket.transform.SetParent(parent, false);
            var bRect = bracket.AddComponent<RectTransform>();
            bRect.anchorMin = corner;
            bRect.anchorMax = corner;
            bRect.pivot = corner;
            bRect.sizeDelta = new Vector2(legLength, legLength);

            var h = new GameObject("H");
            h.transform.SetParent(bracket.transform, false);
            var hRect = h.AddComponent<RectTransform>();
            hRect.anchorMin = new Vector2(0, corner.y);
            hRect.anchorMax = new Vector2(1, corner.y);
            hRect.pivot = new Vector2(0.5f, corner.y);
            hRect.sizeDelta = new Vector2(0, thickness);
            var hImg = h.AddComponent<Image>();
            hImg.color = color;
            hImg.raycastTarget = false;

            var v = new GameObject("V");
            v.transform.SetParent(bracket.transform, false);
            var vRect = v.AddComponent<RectTransform>();
            vRect.anchorMin = new Vector2(corner.x, 0);
            vRect.anchorMax = new Vector2(corner.x, 1);
            vRect.pivot = new Vector2(corner.x, 0.5f);
            vRect.sizeDelta = new Vector2(thickness, 0);
            var vImg = v.AddComponent<Image>();
            vImg.color = color;
            vImg.raycastTarget = false;
        }
    }

    private void CreateBoreCrosshair(Transform parent)
    {
        var go = new GameObject("Bore_Crosshair");
        go.transform.SetParent(parent, false);
        var rect = go.AddComponent<RectTransform>();
        rect.anchorMin = new Vector2(0.5f, 0.5f);
        rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = Vector2.zero;
        rect.sizeDelta = new Vector2(56, 56);
        Undo.RegisterCreatedObjectUndo(go, "Create Bore Crosshair");

        CreateSplitLine(go.transform, 56f, 30f, 1.5f, new Color(themeSecondary.r, themeSecondary.g, themeSecondary.b, 0.65f));

        var bc = go.AddComponent<SC_BoreCrosshair>();
        bc.crosshairTransform = rect;
    }

    private void CreateLeftTape(Transform parent)
    {
        var go = new GameObject("Left_Tape");
        go.transform.SetParent(parent, false);
        var rect = go.AddComponent<RectTransform>();
        // Slim compact top-left strip clear of score, throttle bar, and roll buttons
        rect.anchorMin = new Vector2(0, 1);
        rect.anchorMax = new Vector2(0, 1);
        rect.pivot = new Vector2(0, 1);
        rect.anchoredPosition = new Vector2(96, -18);
        rect.sizeDelta = new Vector2(360, 56);
        Undo.RegisterCreatedObjectUndo(go, "Create Left Tape");

        CreateCompactTapeCell(go.transform, "Speed_Tape", "SPD", "m/s", themePrimary, 0f);
        CreateCompactTapeCell(go.transform, "Throttle_Tape", "THR", "%", themeSecondary, 120f);
        CreateCompactTapeCell(go.transform, "G_Load_Tape", "G-LD", "G", themeWarning, 240f);

        var ltc = go.AddComponent<SC_TelemetryTapes>();
        ltc.isLeftTape = true;
        ltc.fontAsset = orbitronFont;
        ltc.primaryColor = themePrimary;
        ltc.secondaryColor = themeSecondary;
    }

    private void CreateCompactTapeCell(Transform parent, string name, string label, string unit, Color color, float xOffset)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        var rect = go.AddComponent<RectTransform>();
        rect.anchorMin = new Vector2(0, 0);
        rect.anchorMax = new Vector2(0, 1);
        rect.pivot = new Vector2(0, 0.5f);
        rect.anchoredPosition = new Vector2(xOffset, 0f);
        rect.sizeDelta = new Vector2(110, 0f);

        var bg = go.AddComponent<Image>();
        bg.color = themeBackground;
        bg.raycastTarget = false;

        var lbl = new GameObject("Label");
        lbl.transform.SetParent(go.transform, false);
        var lRect = lbl.AddComponent<RectTransform>();
        lRect.anchorMin = new Vector2(0, 1);
        lRect.anchorMax = new Vector2(1, 1);
        lRect.pivot = new Vector2(0.5f, 1);
        lRect.anchoredPosition = new Vector2(0, -3);
        lRect.sizeDelta = new Vector2(-6, 14);
        var tmp = lbl.AddComponent<TextMeshProUGUI>();
        tmp.font = orbitronFont;
        tmp.text = label;
        tmp.fontSize = 9;
        tmp.color = color;
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.raycastTarget = false;

        var val = new GameObject("Value");
        val.transform.SetParent(go.transform, false);
        var vRect = val.AddComponent<RectTransform>();
        vRect.anchorMin = new Vector2(0, 0.5f);
        vRect.anchorMax = new Vector2(1, 0.5f);
        vRect.pivot = new Vector2(0.5f, 0.5f);
        vRect.anchoredPosition = new Vector2(0, -1);
        vRect.sizeDelta = new Vector2(-6, 24);
        var vTmp = val.AddComponent<TextMeshProUGUI>();
        vTmp.font = orbitronFont;
        vTmp.text = "0";
        vTmp.fontSize = 18;
        vTmp.color = color;
        vTmp.alignment = TextAlignmentOptions.Center;
        vTmp.raycastTarget = false;

        var un = new GameObject("Unit");
        un.transform.SetParent(go.transform, false);
        var uRect = un.AddComponent<RectTransform>();
        uRect.anchorMin = new Vector2(0, 0);
        uRect.anchorMax = new Vector2(1, 0);
        uRect.pivot = new Vector2(0.5f, 0);
        uRect.anchoredPosition = new Vector2(0, 2);
        uRect.sizeDelta = new Vector2(-6, 14);
        var uTmp = un.AddComponent<TextMeshProUGUI>();
        uTmp.font = orbitronFont;
        uTmp.text = unit;
        uTmp.fontSize = 9;
        uTmp.color = color * 0.8f;
        uTmp.alignment = TextAlignmentOptions.Center;
        uTmp.raycastTarget = false;
    }

    private void CreateRightTape(Transform parent)
    {
        var go = new GameObject("Right_Tape");
        go.transform.SetParent(parent, false);
        var rect = go.AddComponent<RectTransform>();
        rect.anchorMin = new Vector2(1, 0.5f);
        rect.anchorMax = new Vector2(1, 0.5f);
        rect.pivot = new Vector2(1, 0.5f);
        rect.anchoredPosition = new Vector2(-40, 20);
        rect.sizeDelta = new Vector2(180, 390);
        Undo.RegisterCreatedObjectUndo(go, "Create Right Tape");

        CreateTapeSection(go.transform, "Altitude_Tape", "RANGE / ALT", "m", themePrimary, 0f, isLeftAccent: false);
        CreateTapeSection(go.transform, "Hull_Shield_Tape", "HULL", "%", themeSecondary, -132f, isLeftAccent: false);
        CreateTapeSection(go.transform, "Shield_Tape", "SHLD", "%", themeSecondary, -264f, isLeftAccent: false);

        var rtc = go.AddComponent<SC_TelemetryTapes>();
        rtc.isLeftTape = false;
        rtc.fontAsset = orbitronFont;
        rtc.primaryColor = themePrimary;
        rtc.secondaryColor = themeSecondary;
    }

    private void CreateTapeSection(Transform parent, string name, string label, string unit, Color color, float yOffset, bool isLeftAccent)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        var rect = go.AddComponent<RectTransform>();
        rect.anchorMin = new Vector2(0, 1);
        rect.anchorMax = new Vector2(1, 1);
        rect.pivot = new Vector2(0.5f, 1);
        rect.anchoredPosition = new Vector2(0, yOffset);
        rect.sizeDelta = new Vector2(0, 114);

        var bg = go.AddComponent<Image>();
        bg.color = themeBackground;
        bg.raycastTarget = false;

        // Vertical accent bar on inner screen edge
        var bar = new GameObject("AccentBar");
        bar.transform.SetParent(go.transform, false);
        var bRect = bar.AddComponent<RectTransform>();
        bRect.anchorMin = isLeftAccent ? new Vector2(1, 0) : new Vector2(0, 0);
        bRect.anchorMax = isLeftAccent ? new Vector2(1, 1) : new Vector2(0, 1);
        bRect.pivot = isLeftAccent ? new Vector2(1, 0.5f) : new Vector2(0, 0.5f);
        bRect.sizeDelta = new Vector2(3, 0);
        var bImg = bar.AddComponent<Image>();
        bImg.color = new Color(color.r, color.g, color.b, 0.8f);
        bImg.raycastTarget = false;

        var lbl = new GameObject("Label");
        lbl.transform.SetParent(go.transform, false);
        var lRect = lbl.AddComponent<RectTransform>();
        lRect.anchorMin = new Vector2(0, 1);
        lRect.anchorMax = new Vector2(1, 1);
        lRect.pivot = new Vector2(0.5f, 1);
        lRect.anchoredPosition = new Vector2(0, -6);
        lRect.sizeDelta = new Vector2(-12, 20);
        var tmp = lbl.AddComponent<TextMeshProUGUI>();
        tmp.font = orbitronFont;
        tmp.text = label;
        tmp.fontSize = 11;
        tmp.color = color;
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.raycastTarget = false;

        var val = new GameObject("Value");
        val.transform.SetParent(go.transform, false);
        var vRect = val.AddComponent<RectTransform>();
        vRect.anchorMin = new Vector2(0, 0.5f);
        vRect.anchorMax = new Vector2(1, 0.5f);
        vRect.pivot = new Vector2(0.5f, 0.5f);
        vRect.anchoredPosition = new Vector2(0, -2);
        vRect.sizeDelta = new Vector2(-12, 42);
        var vTmp = val.AddComponent<TextMeshProUGUI>();
        vTmp.font = orbitronFont;
        vTmp.text = "000";
        vTmp.fontSize = 28;
        vTmp.color = color;
        vTmp.alignment = TextAlignmentOptions.Center;
        vTmp.raycastTarget = false;

        var un = new GameObject("Unit");
        un.transform.SetParent(go.transform, false);
        var uRect = un.AddComponent<RectTransform>();
        uRect.anchorMin = new Vector2(0, 0);
        uRect.anchorMax = new Vector2(1, 0);
        uRect.pivot = new Vector2(0.5f, 0);
        uRect.anchoredPosition = new Vector2(0, 6);
        uRect.sizeDelta = new Vector2(-12, 20);
        var uTmp = un.AddComponent<TextMeshProUGUI>();
        uTmp.font = orbitronFont;
        uTmp.text = unit;
        uTmp.fontSize = 10;
        uTmp.color = color * 0.8f;
        uTmp.alignment = TextAlignmentOptions.Center;
        uTmp.raycastTarget = false;
    }

    private void CreateHeadingCompass(Transform parent)
    {
        var go = new GameObject("Heading_Compass");
        go.transform.SetParent(parent, false);
        var rect = go.AddComponent<RectTransform>();
        rect.anchorMin = new Vector2(0.5f, 1);
        rect.anchorMax = new Vector2(0.5f, 1);
        rect.pivot = new Vector2(0.5f, 1);
        rect.anchoredPosition = new Vector2(0, -104);
        rect.sizeDelta = new Vector2(680, 66);
        go.AddComponent<RectMask2D>();
        Undo.RegisterCreatedObjectUndo(go, "Create Heading Compass");

        var tape = new GameObject("Compass_Tape");
        tape.transform.SetParent(go.transform, false);
        var tRect = tape.AddComponent<RectTransform>();
        tRect.anchorMin = new Vector2(0.5f, 0.5f);
        tRect.anchorMax = new Vector2(0.5f, 0.5f);
        tRect.pivot = new Vector2(0.5f, 0.5f);
        tRect.anchoredPosition = Vector2.zero;
        tRect.sizeDelta = new Vector2(1920, 44);

        for (int i = 0; i < 36; i++)
        {
            float deg = i * 10;
            var marker = new GameObject($"HDG_{deg:000}");
            marker.transform.SetParent(tape.transform, false);
            var mRect = marker.AddComponent<RectTransform>();
            mRect.anchorMin = new Vector2(0.5f, 0.5f);
            mRect.anchorMax = new Vector2(0.5f, 0.5f);
            mRect.pivot = new Vector2(0.5f, 0.5f);
            mRect.anchoredPosition = new Vector2(i * 53.33f - 960, -6);
            mRect.sizeDelta = new Vector2(1.5f, deg % 30 == 0 ? 18 : 10);

            var mImg = marker.AddComponent<Image>();
            mImg.color = deg % 30 == 0 ? themePrimary : themePrimary * 0.5f;
            mImg.raycastTarget = false;

            if (deg % 30 == 0)
            {
                var label = new GameObject("Label");
                label.transform.SetParent(marker.transform, false);
                var lRect = label.AddComponent<RectTransform>();
                lRect.anchorMin = new Vector2(0.5f, 1);
                lRect.anchorMax = new Vector2(0.5f, 1);
                lRect.pivot = new Vector2(0.5f, 0);
                lRect.anchoredPosition = new Vector2(0, 4);
                lRect.sizeDelta = new Vector2(56, 18);
                var tmp = label.AddComponent<TextMeshProUGUI>();
                tmp.font = orbitronFont;
                tmp.text = deg.ToString("000");
                tmp.fontSize = 11;
                tmp.color = themePrimary;
                tmp.alignment = TextAlignmentOptions.Center;
                tmp.raycastTarget = false;
            }
        }

        var caret = new GameObject("Target_Caret");
        caret.transform.SetParent(go.transform, false);
        var cRect = caret.AddComponent<RectTransform>();
        cRect.anchorMin = new Vector2(0.5f, 1f);
        cRect.anchorMax = new Vector2(0.5f, 1f);
        cRect.pivot = new Vector2(0.5f, 1f);
        cRect.anchoredPosition = new Vector2(0, -2);
        cRect.sizeDelta = new Vector2(16, 14);
        var cImg = caret.AddComponent<Image>();
        cImg.sprite = _caretSprite;
        cImg.color = themeWarning;
        cImg.raycastTarget = false;

        var alert = new GameObject("Tactical_Alert");
        alert.transform.SetParent(go.transform, false);
        var aRect = alert.AddComponent<RectTransform>();
        aRect.anchorMin = new Vector2(0.5f, 0);
        aRect.anchorMax = new Vector2(0.5f, 0);
        aRect.pivot = new Vector2(0.5f, 0);
        aRect.anchoredPosition = new Vector2(0, 0);
        aRect.sizeDelta = new Vector2(320, 22);
        var aTmp = alert.AddComponent<TextMeshProUGUI>();
        aTmp.font = orbitronFont;
        aTmp.text = string.Empty;
        aTmp.fontSize = 13;
        aTmp.color = themeCritical;
        aTmp.alignment = TextAlignmentOptions.Center;
        aTmp.raycastTarget = false;

        var hc = go.AddComponent<SC_HeadingCompass>();
        hc.compassTape = tRect;
        hc.targetCaret = cRect;
        hc.tacticalAlertText = aTmp;
        hc.fontAsset = orbitronFont;
    }

    private void CreateTargetingSuite(Transform parent)
    {
        var go = new GameObject("Targeting_Suite");
        go.transform.SetParent(parent, false);
        var rect = go.AddComponent<RectTransform>();
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
        Undo.RegisterCreatedObjectUndo(go, "Create Targeting Suite");

        // Hollow target bracket (corner brackets only — unobstructed center!)
        var bracket = new GameObject("Target_Bracket");
        bracket.transform.SetParent(go.transform, false);
        var bRect = bracket.AddComponent<RectTransform>();
        bRect.anchorMin = new Vector2(0.5f, 0.5f);
        bRect.anchorMax = new Vector2(0.5f, 0.5f);
        bRect.pivot = new Vector2(0.5f, 0.5f);
        bRect.sizeDelta = new Vector2(96, 96);
        CreateCornerBrackets(bracket.transform, themePrimary, 18f, 2.5f);

        // Non-rotating Target_Info block cleanly separated vertically with no-wrap fit
        var info = new GameObject("Target_Info");
        info.transform.SetParent(go.transform, false);
        var iRect = info.AddComponent<RectTransform>();
        iRect.anchorMin = new Vector2(0.5f, 0.5f);
        iRect.anchorMax = new Vector2(0.5f, 0.5f);
        iRect.pivot = new Vector2(0.5f, 0.5f);
        iRect.anchoredPosition = new Vector2(0, -82);
        iRect.sizeDelta = new Vector2(360, 44);

        var nameText = new GameObject("Name");
        nameText.transform.SetParent(info.transform, false);
        var nRect = nameText.AddComponent<RectTransform>();
        nRect.anchorMin = new Vector2(0, 0.52f);
        nRect.anchorMax = new Vector2(1, 1f);
        nRect.offsetMin = Vector2.zero;
        nRect.offsetMax = Vector2.zero;
        var nTmp = nameText.AddComponent<TextMeshProUGUI>();
        nTmp.font = orbitronFont;
        nTmp.text = string.Empty;
        nTmp.fontSize = 13;
        nTmp.color = themePrimary;
        nTmp.alignment = TextAlignmentOptions.Center;
        nTmp.textWrappingMode = TextWrappingModes.NoWrap;
        nTmp.overflowMode = TextOverflowModes.Ellipsis;
        nTmp.raycastTarget = false;

        var distText = new GameObject("Distance");
        distText.transform.SetParent(info.transform, false);
        var dRect = distText.AddComponent<RectTransform>();
        dRect.anchorMin = new Vector2(0, 0f);
        dRect.anchorMax = new Vector2(1, 0.48f);
        dRect.offsetMin = Vector2.zero;
        dRect.offsetMax = Vector2.zero;
        var dTmp = distText.AddComponent<TextMeshProUGUI>();
        dTmp.font = orbitronFont;
        dTmp.text = string.Empty;
        dTmp.fontSize = 12;
        dTmp.color = themeSecondary;
        dTmp.alignment = TextAlignmentOptions.Center;
        dTmp.textWrappingMode = TextWrappingModes.NoWrap;
        dTmp.raycastTarget = false;

        var chevrons = new GameObject("Bogey_Chevrons");
        chevrons.transform.SetParent(go.transform, false);
        var chRect = chevrons.AddComponent<RectTransform>();
        chRect.anchorMin = new Vector2(0.5f, 0.5f);
        chRect.anchorMax = new Vector2(0.5f, 0.5f);
        chRect.pivot = new Vector2(0.5f, 0.5f);
        chRect.sizeDelta = new Vector2(700, 700);

        var ts = go.AddComponent<SC_TargetingSuite>();
        ts.targetBracket = bRect;
        ts.targetNameText = nTmp;
        ts.targetDistanceText = dTmp;
        ts.bogeyContainer = chRect;
        ts.fontAsset = orbitronFont;
    }

    private void CreateRWRThreatRing(Transform parent)
    {
        var go = new GameObject("RWR_Threat_Ring");
        go.transform.SetParent(parent, false);
        var rect = go.AddComponent<RectTransform>();
        rect.anchorMin = new Vector2(0.5f, 0);
        rect.anchorMax = new Vector2(0.5f, 0);
        rect.pivot = new Vector2(0.5f, 0);
        // Sits cleanly above PlayerStatusBars without blocking center reticle
        rect.anchoredPosition = new Vector2(0, 108);
        rect.sizeDelta = new Vector2(140, 140);
        Undo.RegisterCreatedObjectUndo(go, "Create RWR Threat Ring");

        var ring = new GameObject("Ring_Background");
        ring.transform.SetParent(go.transform, false);
        var rRect = ring.AddComponent<RectTransform>();
        rRect.anchorMin = Vector2.zero;
        rRect.anchorMax = Vector2.one;
        rRect.offsetMin = Vector2.zero;
        rRect.offsetMax = Vector2.zero;
        var rImg = ring.AddComponent<Image>();
        rImg.sprite = _rwrRingSprite;
        rImg.color = new Color(themePrimary.r, themePrimary.g, themePrimary.b, 0.06f);
        rImg.raycastTarget = false;

        var arcs = new GameObject("Threat_Arcs");
        arcs.transform.SetParent(go.transform, false);
        var aRect = arcs.AddComponent<RectTransform>();
        aRect.anchorMin = Vector2.zero;
        aRect.anchorMax = Vector2.one;
        aRect.offsetMin = Vector2.zero;
        aRect.offsetMax = Vector2.zero;

        var alert = new GameObject("Missile_Alert");
        alert.transform.SetParent(go.transform, false);
        var alRect = alert.AddComponent<RectTransform>();
        alRect.anchorMin = new Vector2(0.5f, 0.5f);
        alRect.anchorMax = new Vector2(0.5f, 0.5f);
        alRect.pivot = new Vector2(0.5f, 0.5f);
        alRect.sizeDelta = new Vector2(150, 32);
        var alTmp = alert.AddComponent<TextMeshProUGUI>();
        alTmp.font = orbitronFont;
        alTmp.text = "MISSILE";
        alTmp.fontSize = 15;
        alTmp.color = themeCritical;
        alTmp.alignment = TextAlignmentOptions.Center;
        alTmp.raycastTarget = false;
        alert.SetActive(false);

        var rwr = go.AddComponent<SC_RWRThreatRing>();
        rwr.ringBackground = rImg;
        rwr.threatContainer = aRect;
        rwr.missileAlertText = alTmp;
        rwr.fontAsset = orbitronFont;
        rwr.ringRadius = 60f;
        rwr.rwrAlarmClip = AssetDatabase.LoadAssetAtPath<AudioClip>(RwrAlarmClipPath);
    }

    private SC_HUDTheme CreateHUDThemeAssets()
    {
        string folder = "Assets/_project/Resources/HUDThemes";
        if (!AssetDatabase.IsValidFolder("Assets/_project/Resources"))
            AssetDatabase.CreateFolder("Assets/_project", "Resources");
        if (!AssetDatabase.IsValidFolder(folder))
            AssetDatabase.CreateFolder("Assets/_project/Resources", "HUDThemes");

        string[] themeNames = { "Cyan_StarCitizen", "Amber_BF6", "Green_A10", "Red_Hostile", "White_Clean" };
        Color[] primaryColors =
        {
            new Color(0.2f, 0.9f, 1f, 1f),
            new Color(1f, 0.85f, 0.2f, 1f),
            new Color(0.2f, 1f, 0.3f, 1f),
            new Color(1f, 0.2f, 0.2f, 1f),
            Color.white
        };
        Color[] secondaryColors =
        {
            new Color(0.1f, 0.72f, 0.98f, 1f),
            new Color(1f, 0.7f, 0.1f, 1f),
            new Color(0.1f, 0.8f, 0.2f, 1f),
            new Color(1f, 0.1f, 0.1f, 1f),
            new Color(0.8f, 0.8f, 0.8f, 1f)
        };

        SC_HUDTheme defaultTheme = null;

        for (int i = 0; i < themeNames.Length; i++)
        {
            string path = $"{folder}/HUDTheme_{themeNames[i]}.asset";
            SC_HUDTheme theme = AssetDatabase.LoadAssetAtPath<SC_HUDTheme>(path);
            if (theme == null)
            {
                theme = CreateInstance<SC_HUDTheme>();
                theme.name = $"HUDTheme_{themeNames[i]}";
                theme.PrimaryColor = primaryColors[i];
                theme.SecondaryColor = secondaryColors[i];
                theme.WarningColor = new Color(1f, 0.68f, 0.15f, 1f);
                theme.CriticalColor = new Color(1f, 0.18f, 0.18f, 1f);
                theme.FriendlyColor = new Color(0.2f, 0.95f, 0.45f, 1f);
                theme.HostileColor = new Color(1f, 0.22f, 0.22f, 1f);
                theme.BackgroundColor = themeBackground;
                theme.FontAsset = orbitronFont;
                AssetDatabase.CreateAsset(theme, path);
            }
            if (i == 0) defaultTheme = theme;
        }

        AssetDatabase.SaveAssets();
        return defaultTheme;
    }

    private void AddHUDController(GameObject canvas, Transform hudRoot, SC_HUDTheme defaultTheme)
    {
        var controller = canvas.GetComponent<SC_FlightHUD>() ?? canvas.AddComponent<SC_FlightHUD>();
        var parallax = canvas.GetComponent<SC_CockpitParallax>() ?? canvas.AddComponent<SC_CockpitParallax>();
        parallax.hudContainer = hudRoot as RectTransform;

        controller.pitchLadder = canvas.transform.Find("HUD_Root/Center_Suite")?.GetComponent<SC_PitchLadder>();
        controller.flightPathMarker = canvas.transform.Find("HUD_Root/Center_Suite/Flight_Path_Marker")?.GetComponent<SC_FlightPathMarker>();
        controller.gunLeadPipper = canvas.transform.Find("HUD_Root/Center_Suite/Gun_Lead_Pipper")?.GetComponent<SC_GunLeadPipper>();
        controller.boreCrosshair = canvas.transform.Find("HUD_Root/Center_Suite/Bore_Crosshair")?.GetComponent<SC_BoreCrosshair>();
        controller.leftTape = canvas.transform.Find("HUD_Root/Left_Tape")?.GetComponent<SC_TelemetryTapes>();
        controller.rightTape = canvas.transform.Find("HUD_Root/Right_Tape")?.GetComponent<SC_TelemetryTapes>();
        controller.headingCompass = canvas.transform.Find("HUD_Root/Heading_Compass")?.GetComponent<SC_HeadingCompass>();
        controller.targetingSuite = canvas.transform.Find("HUD_Root/Targeting_Suite")?.GetComponent<SC_TargetingSuite>();
        controller.rwrThreatRing = canvas.transform.Find("HUD_Root/RWR_Threat_Ring")?.GetComponent<SC_RWRThreatRing>();
        controller.cockpitParallax = parallax;
        controller.currentTheme = defaultTheme;
        controller.ApplyTheme(defaultTheme);

        EditorUtility.SetDirty(controller);
        EditorUtility.SetDirty(parallax);
        Debug.Log("[HUDLayoutBuilder] SC_FlightHUD constructed and bound cleanly.");
    }

    private void ValidateHUD()
    {
        var controller = FindFirstObjectByType<SC_FlightHUD>(FindObjectsInactive.Include);
        var canvas = controller != null ? controller.GetComponent<Canvas>() : (targetCanvas ?? FindFirstObjectByType<Canvas>(FindObjectsInactive.Include));
        if (canvas == null)
        {
            EditorUtility.DisplayDialog("No Canvas", "No FlightHUD Canvas found in scene.", "OK");
            return;
        }

        var issues = new List<string>();
        var ok = new List<string>();

        if (controller == null) issues.Add("Missing SC_FlightHUD controller"); else ok.Add("SC_FlightHUD present");

        var components = new (string, System.Type)[]
        {
            ("Flight Path Marker", typeof(SC_FlightPathMarker)),
            ("Gun Lead Pipper", typeof(SC_GunLeadPipper)),
            ("Bore Crosshair", typeof(SC_BoreCrosshair)),
            ("Telemetry Tapes", typeof(SC_TelemetryTapes)),
            ("Heading Compass", typeof(SC_HeadingCompass)),
            ("Targeting Suite", typeof(SC_TargetingSuite)),
            ("RWR Threat Ring", typeof(SC_RWRThreatRing)),
            ("Cockpit Parallax", typeof(SC_CockpitParallax))
        };

        foreach (var (name, type) in components)
        {
            var comp = canvas.GetComponentInChildren(type, true);
            if (comp == null) issues.Add($"Missing {name}"); else ok.Add($"{name} found");
        }

        string message = "HUD Validation:\n\n";
        if (ok.Count > 0) message += string.Join("\n", ok.Select(s => "OK: " + s)) + "\n\n";
        message += issues.Count > 0 ? string.Join("\n", issues.Select(s => "MISSING: " + s)) : "All components present!";
        EditorUtility.DisplayDialog("Validation", message, "OK");
    }
}
