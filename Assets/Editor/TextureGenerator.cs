using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Procedural texture generation: Noise3D, HexGrid, Flipbooks, Spark sprites.
/// Menu: Tools/Star Citizen Upgrade/Generate Procedural Textures
/// </summary>
public class TextureGenerator : EditorWindow
{
    private string outputFolder = "Assets/_project/Generated/Textures";
    private int noise3DSize = 128;
    private int hexGridSize = 512;
    private int flipbookCols = 8;
    private int flipbookRows = 8;
    private int sparkAtlasCols = 8;
    private int sparkAtlasRows = 8;
    private bool overwriteExisting = false;

    [MenuItem("Tools/Star Citizen Upgrade/Generate Procedural Textures", false, 107)]
    public static void ShowWindow()
    {
        var window = GetWindow<TextureGenerator>("Texture Generator");
        window.minSize = new Vector2(450, 500);
        window.Show();
    }

    private void OnGUI()
    {
        EditorGUILayout.Space(10);
        EditorGUILayout.LabelField("Procedural Texture Generator", EditorStyles.boldLabel);
        EditorGUILayout.LabelField("Generates Noise3D, HexGrid, Flipbooks, Spark Atlas for VFX/Shaders", EditorStyles.miniLabel);
        EditorGUILayout.Space(10);

        EditorGUILayout.BeginVertical(EditorStyles.helpBox);
        EditorGUILayout.LabelField("Settings", EditorStyles.boldLabel);
        outputFolder = EditorGUILayout.TextField("Output Folder", outputFolder);
        overwriteExisting = EditorGUILayout.Toggle("Overwrite Existing", overwriteExisting);
        EditorGUILayout.EndVertical();

        EditorGUILayout.Space(10);

        // Noise 3D
        EditorGUILayout.LabelField("3D Noise Texture (for shield distortion, heat haze)", EditorStyles.boldLabel);
        EditorGUILayout.BeginVertical(EditorStyles.helpBox);
        noise3DSize = EditorGUILayout.IntSlider("Resolution (cubic)", noise3DSize, 32, 256);
        if (GUILayout.Button("Generate Noise3D.asset"))
            GenerateNoise3D();
        EditorGUILayout.EndVertical();

        EditorGUILayout.Space(5);

        // Hex Grid
        EditorGUILayout.LabelField("Hex Grid Texture (for shield shader pattern)", EditorStyles.boldLabel);
        EditorGUILayout.BeginVertical(EditorStyles.helpBox);
        hexGridSize = EditorGUILayout.IntSlider("Resolution", hexGridSize, 128, 1024);
        if (GUILayout.Button("Generate HexGrid.asset"))
            GenerateHexGrid();
        EditorGUILayout.EndVertical();

        EditorGUILayout.Space(5);

        // Flipbook Baker
        EditorGUILayout.LabelField("Flipbook Baker (bakes VFX Graph to sprite sheet)", EditorStyles.boldLabel);
        EditorGUILayout.BeginVertical(EditorStyles.helpBox);
        flipbookCols = EditorGUILayout.IntSlider("Columns", flipbookCols, 2, 16);
        flipbookRows = EditorGUILayout.IntSlider("Rows", flipbookRows, 2, 16);
        if (GUILayout.Button("Bake Explosion Flipbook"))
            BakeExplosionFlipbook();
        if (GUILayout.Button("Bake Shield Hit Flipbook"))
            BakeShieldHitFlipbook();
        if (GUILayout.Button("Bake Muzzle Flash Flipbook"))
            BakeMuzzleFlashFlipbook();
        EditorGUILayout.EndVertical();

        EditorGUILayout.Space(5);

        // Spark Atlas
        EditorGUILayout.LabelField("Spark Sprite Atlas (for particle systems)", EditorStyles.boldLabel);
        EditorGUILayout.BeginVertical(EditorStyles.helpBox);
        sparkAtlasCols = EditorGUILayout.IntSlider("Columns", sparkAtlasCols, 4, 16);
        sparkAtlasRows = EditorGUILayout.IntSlider("Rows", sparkAtlasRows, 4, 16);
        if (GUILayout.Button("Generate Spark Atlas"))
            GenerateSparkAtlas();
        EditorGUILayout.EndVertical();

        EditorGUILayout.Space(10);

        if (GUILayout.Button("🚀 Generate ALL Procedural Textures", GUILayout.Height(40)))
        {
            GenerateAll();
        }
    }

    private string GetOutputPath(string fileName)
    {
        if (!AssetDatabase.IsValidFolder(outputFolder))
        {
            string[] parts = outputFolder.Split('/');
            string currentPath = parts[0];
            for (int i = 1; i < parts.Length; i++)
            {
                string nextPath = currentPath + "/" + parts[i];
                if (!AssetDatabase.IsValidFolder(nextPath))
                {
                    AssetDatabase.CreateFolder(currentPath, parts[i]);
                }
                currentPath = nextPath;
            }
        }
        return $"{outputFolder}/{fileName}.asset";
    }

    private void SaveTextureAsset(Texture texture, string assetName)
    {
        string path = GetOutputPath(assetName);
        if (!overwriteExisting && AssetDatabase.LoadAssetAtPath<Texture>(path) != null)
        {
            Debug.Log($"[TextureGenerator] Skipping existing: {path}");
            return;
        }

        AssetDatabase.CreateAsset(texture, path);
        AssetDatabase.SaveAssets();
        Debug.Log($"[TextureGenerator] Generated: {path}");
    }

    // ========== NOISE 3D ==========

    private void GenerateNoise3D()
    {
        var noise3D = new Texture3D(noise3DSize, noise3DSize, noise3DSize, TextureFormat.RGBA32, true);
        noise3D.name = "Noise3D";
        noise3D.wrapMode = TextureWrapMode.Repeat;
        noise3D.filterMode = FilterMode.Bilinear;
        noise3D.anisoLevel = 0;

        Color[] pixels = new Color[noise3DSize * noise3DSize * noise3DSize];

        // Perlin-style noise using multiple octaves
        System.Random rng = new System.Random(42);
        float[] perm = new float[512];
        for (int i = 0; i < 512; i++)
            perm[i] = (float)rng.NextDouble();

        for (int z = 0; z < noise3DSize; z++)
        {
            for (int y = 0; y < noise3DSize; y++)
            {
                for (int x = 0; x < noise3DSize; x++)
                {
                    float nx = x / (float)noise3DSize;
                    float ny = y / (float)noise3DSize;
                    float nz = z / (float)noise3DSize;

                    float value = 0f;
                    float amplitude = 1f;
                    float frequency = 1f;
                    float maxAmplitude = 0f;

                    // 4 octaves of noise
                    for (int o = 0; o < 4; o++)
                    {
                        float sampleX = nx * frequency * noise3DSize;
                        float sampleY = ny * frequency * noise3DSize;
                        float sampleZ = nz * frequency * noise3DSize;

                        value += amplitude * TrilinearNoise(sampleX, sampleY, sampleZ, perm, noise3DSize);
                        maxAmplitude += amplitude;
                        amplitude *= 0.5f;
                        frequency *= 2f;
                    }

                    value /= maxAmplitude;
                    value = value * 0.5f + 0.5f; // 0..1

                    // Pack into RGBA: R=value, G=value*0.5+0.5 (for derivative), B=0, A=1
                    int idx = (z * noise3DSize * noise3DSize) + (y * noise3DSize) + x;
                    pixels[idx] = new Color(value, value, value, 1f);
                }
            }
        }

        noise3D.SetPixels(pixels);
        noise3D.Apply();

        SaveTextureAsset(noise3D, "Noise3D");
    }

    private float TrilinearNoise(float x, float y, float z, float[] perm, int size)
    {
        int x0 = Mathf.FloorToInt(x) & (size - 1);
        int y0 = Mathf.FloorToInt(y) & (size - 1);
        int z0 = Mathf.FloorToInt(z) & (size - 1);
        int x1 = (x0 + 1) & (size - 1);
        int y1 = (y0 + 1) & (size - 1);
        int z1 = (z0 + 1) & (size - 1);

        float tx = x - Mathf.Floor(x);
        float ty = y - Mathf.Floor(y);
        float tz = z - Mathf.Floor(z);

        // Smoothstep
        tx = tx * tx * (3f - 2f * tx);
        ty = ty * ty * (3f - 2f * ty);
        tz = tz * tz * (3f - 2f * tz);

        // Hash coordinates
        float c000 = perm[(x0 + (int)perm[(y0 + (int)perm[z0 & 511]) & 511]) & 511];
        float c100 = perm[(x1 + (int)perm[(y0 + (int)perm[z0 & 511]) & 511]) & 511];
        float c010 = perm[(x0 + (int)perm[(y1 + (int)perm[z0 & 511]) & 511]) & 511];
        float c110 = perm[(x1 + (int)perm[(y1 + (int)perm[z0 & 511]) & 511]) & 511];
        float c001 = perm[(x0 + (int)perm[(y0 + (int)perm[z1 & 511]) & 511]) & 511];
        float c101 = perm[(x1 + (int)perm[(y0 + (int)perm[z1 & 511]) & 511]) & 511];
        float c011 = perm[(x0 + (int)perm[(y1 + (int)perm[z1 & 511]) & 511]) & 511];
        float c111 = perm[(x1 + (int)perm[(y1 + (int)perm[z1 & 511]) & 511]) & 511];

        // Trilinear interpolation
        float v00 = Mathf.Lerp(c000, c100, tx);
        float v10 = Mathf.Lerp(c010, c110, tx);
        float v01 = Mathf.Lerp(c001, c101, tx);
        float v11 = Mathf.Lerp(c011, c111, tx);

        float v0 = Mathf.Lerp(v00, v10, ty);
        float v1 = Mathf.Lerp(v01, v11, ty);

        return Mathf.Lerp(v0, v1, tz);
    }

    // ========== HEX GRID ==========

    private void GenerateHexGrid()
    {
        var tex = new Texture2D(hexGridSize, hexGridSize, TextureFormat.RGBA32, false, true);
        tex.name = "HexGrid";
        tex.wrapMode = TextureWrapMode.Repeat;
        tex.filterMode = FilterMode.Bilinear;
        tex.anisoLevel = 0;

        float cellSize = hexGridSize / 16f; // 16 cells across
        float hexRadius = cellSize * 0.5f;
        float lineWidth = 2f;

        for (int y = 0; y < hexGridSize; y++)
        {
            for (int x = 0; x < hexGridSize; x++)
            {
                // Convert to hex coordinates
                float hx = x - hexGridSize * 0.5f;
                float hy = y - hexGridSize * 0.5f;

                // Hex grid math (axial coordinates)
                float q = (2f / 3f * hx) / cellSize;
                float r = (-1f / 3f * hx + Mathf.Sqrt(3f) / 3f * hy) / cellSize;

                float qRound = Mathf.Round(q);
                float rRound = Mathf.Round(r);
                float sRound = Mathf.Round(-q - r);

                float qDiff = Mathf.Abs(qRound - q);
                float rDiff = Mathf.Abs(rRound - r);
                float sDiff = Mathf.Abs(sRound - (-q - r));

                float cx, cy;
                if (qDiff > rDiff && qDiff > sDiff)
                {
                    cx = qRound;
                    cy = rRound;
                }
                else if (rDiff > sDiff)
                {
                    cx = -rRound - sRound;
                    cy = rRound;
                }
                else
                {
                    cx = qRound;
                    cy = -qRound - rRound;
                }

                // Center of this hex
                float centerX = (cx * 1.5f * cellSize) + hexGridSize * 0.5f;
                float centerY = (Mathf.Sqrt(3f) * (cy + cx * 0.5f) * cellSize) + hexGridSize * 0.5f;

                float dist = Mathf.Sqrt((x - centerX) * (x - centerX) + (y - centerY) * (y - centerY));

                // Also check edges
                float edgeDist = float.MaxValue;
                for (int corner = 0; corner < 6; corner++)
                {
                    float angle = corner * Mathf.PI / 3f;
                    float nx = centerX + hexRadius * Mathf.Cos(angle);
                    float ny = centerY + hexRadius * Mathf.Sin(angle);
                    float nangle = (corner + 1) * Mathf.PI / 3f;
                    float nx2 = centerX + hexRadius * Mathf.Cos(nangle);
                    float ny2 = centerY + hexRadius * Mathf.Sin(nangle);

                    // Distance to line segment
                    float l2 = (nx2 - nx) * (nx2 - nx) + (ny2 - ny) * (ny2 - ny);
                    if (l2 == 0) continue;
                    float t = Mathf.Clamp01(((x - nx) * (nx2 - nx) + (y - ny) * (ny2 - ny)) / l2);
                    float px = nx + t * (nx2 - nx);
                    float py = ny + t * (ny2 - ny);
                    float d = Mathf.Sqrt((x - px) * (x - px) + (y - py) * (y - py));
                    edgeDist = Mathf.Min(edgeDist, d);
                }

                float line = Mathf.SmoothStep(lineWidth * 0.5f, -lineWidth * 0.5f, edgeDist - hexRadius + lineWidth);
                float inside = dist < hexRadius - lineWidth ? 1f : 0f;

                Color col = new Color(line, line, line, inside > 0 ? 0f : line);
                tex.SetPixel(x, y, col);
            }
        }

        tex.Apply();
        SaveTextureAsset(tex, "HexGrid");
    }

    // ========== FLIPBOOK BAKER ==========

    private void BakeExplosionFlipbook()
    {
        // Create a procedural explosion sequence
        int frameCount = flipbookCols * flipbookRows;
        int frameSize = 256;
        int atlasWidth = frameSize * flipbookCols;
        int atlasHeight = frameSize * flipbookRows;

        var atlas = new Texture2D(atlasWidth, atlasHeight, TextureFormat.RGBA32, false, true);
        atlas.name = "Flipbook_Explosion";
        atlas.wrapMode = TextureWrapMode.Clamp;
        atlas.filterMode = FilterMode.Bilinear;

        for (int frame = 0; frame < frameCount; frame++)
        {
            float progress = frame / (float)(frameCount - 1);
            int col = frame % flipbookCols;
            int row = frame / flipbookCols;

            // Render frame
            var frameTex = RenderExplosionFrame(frameSize, progress);

            // Copy to atlas
            for (int y = 0; y < frameSize; y++)
            {
                for (int x = 0; x < frameSize; x++)
                {
                    atlas.SetPixel(col * frameSize + x, (flipbookRows - 1 - row) * frameSize + y, frameTex.GetPixel(x, y));
                }
            }
        }

        atlas.Apply();
        SaveTextureAsset(atlas, "Flipbook_Explosion");
    }

    private Texture2D RenderExplosionFrame(int size, float progress)
    {
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        float center = size * 0.5f;
        float maxRadius = center * 0.9f;

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float dx = x - center;
                float dy = y - center;
                float dist = Mathf.Sqrt(dx * dx + dy * dy);
                float normDist = dist / maxRadius;

                Color col = Color.clear;

                // Core fireball
                if (progress < 0.3f)
                {
                    float coreRadius = maxRadius * 0.3f * (progress / 0.3f);
                    float coreEdge = Mathf.SmoothStep(coreRadius - 5, coreRadius + 5, dist);
                    col = Color.Lerp(new Color(1, 0.9f, 0.3f, 1), new Color(1, 0.4f, 0.1f, 0), coreEdge);
                }

                // Expanding ring
                float ringRadius = maxRadius * progress;
                float ringWidth = maxRadius * 0.05f;
                float ringEdge = Mathf.SmoothStep(ringRadius - ringWidth, ringRadius + ringWidth, dist);
                Color ringColor = new Color(1, 0.6f, 0.1f, 1 - progress);
                col = Color.Lerp(col, ringColor, ringEdge * (1 - progress));

                // Smoke/dissipation
                if (progress > 0.4f)
                {
                    float smokeAlpha = (progress - 0.4f) / 0.6f;
                    float noise = Mathf.PerlinNoise(x * 0.02f + progress * 2, y * 0.02f);
                    float smokeMask = Mathf.SmoothStep(0.3f, 0.7f, noise);
                    col = Color.Lerp(col, new Color(0.3f, 0.3f, 0.3f, smokeAlpha * smokeMask * 0.5f), smokeMask);
                }

                // Ember particles
                if (progress > 0.2f)
                {
                    float emberNoise = Mathf.PerlinNoise(x * 0.05f + progress * 5, y * 0.05f);
                    if (emberNoise > 0.95f && dist < maxRadius * progress * 1.2f)
                    {
                        col = Color.Lerp(col, new Color(1, 0.5f, 0.1f, 1), 0.8f);
                    }
                }

                tex.SetPixel(x, y, col);
            }
        }

        tex.Apply();
        return tex;
    }

    private void BakeShieldHitFlipbook()
    {
        int frameCount = flipbookCols * flipbookRows;
        int frameSize = 256;
        int atlasWidth = frameSize * flipbookCols;
        int atlasHeight = frameSize * flipbookRows;

        var atlas = new Texture2D(atlasWidth, atlasHeight, TextureFormat.RGBA32, false, true);
        atlas.name = "Flipbook_ShieldHit";
        atlas.wrapMode = TextureWrapMode.Clamp;
        atlas.filterMode = FilterMode.Bilinear;

        for (int frame = 0; frame < frameCount; frame++)
        {
            float progress = frame / (float)(frameCount - 1);
            int col = frame % flipbookCols;
            int row = frame / flipbookCols;

            var frameTex = RenderShieldHitFrame(frameSize, progress);

            for (int y = 0; y < frameSize; y++)
            {
                for (int x = 0; x < frameSize; x++)
                {
                    atlas.SetPixel(col * frameSize + x, (flipbookRows - 1 - row) * frameSize + y, frameTex.GetPixel(x, y));
                }
            }
        }

        atlas.Apply();
        SaveTextureAsset(atlas, "Flipbook_ShieldHit");
    }

    private Texture2D RenderShieldHitFrame(int size, float progress)
    {
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        float center = size * 0.5f;
        float maxRadius = center * 0.9f;

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float dx = x - center;
                float dy = y - center;
                float dist = Mathf.Sqrt(dx * dx + dy * dy);
                float normDist = dist / maxRadius;

                Color col = Color.clear;

                // Expanding ripple ring
                float ringRadius = maxRadius * progress;
                float ringWidth = maxRadius * 0.08f;
                float ringEdge = Mathf.SmoothStep(ringRadius - ringWidth, ringRadius + ringWidth, dist);
                float alpha = ringEdge * (1f - progress) * 0.8f;
                col = new Color(0.2f, 1f, 1f, alpha);

                // Hex grid distortion
                float hexDist = Mathf.Sin(dist * 0.1f + progress * 10f) * 0.5f + 0.5f;
                col.a *= hexDist;

                // Central flash
                if (progress < 0.15f)
                {
                    float flashRadius = maxRadius * 0.4f * (1f - progress / 0.15f);
                    float flashEdge = Mathf.SmoothStep(flashRadius - 10, flashRadius + 10, dist);
                    col = Color.Lerp(col, Color.white, flashEdge * (1f - progress / 0.15f));
                }

                tex.SetPixel(x, y, col);
            }
        }

        tex.Apply();
        return tex;
    }

    private void BakeMuzzleFlashFlipbook()
    {
        int frameCount = flipbookCols * flipbookRows;
        int frameSize = 128;
        int atlasWidth = frameSize * flipbookCols;
        int atlasHeight = frameSize * flipbookRows;

        var atlas = new Texture2D(atlasWidth, atlasHeight, TextureFormat.RGBA32, false, true);
        atlas.name = "Flipbook_MuzzleFlash";
        atlas.wrapMode = TextureWrapMode.Clamp;
        atlas.filterMode = FilterMode.Bilinear;

        for (int frame = 0; frame < frameCount; frame++)
        {
            float progress = frame / (float)(frameCount - 1);
            int col = frame % flipbookCols;
            int row = frame / flipbookCols;

            var frameTex = RenderMuzzleFlashFrame(frameSize, progress);

            for (int y = 0; y < frameSize; y++)
            {
                for (int x = 0; x < frameSize; x++)
                {
                    atlas.SetPixel(col * frameSize + x, (flipbookRows - 1 - row) * frameSize + y, frameTex.GetPixel(x, y));
                }
            }
        }

        atlas.Apply();
        SaveTextureAsset(atlas, "Flipbook_MuzzleFlash");
    }

    private Texture2D RenderMuzzleFlashFrame(int size, float progress)
    {
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        float center = size * 0.5f;
        float maxRadius = center * 0.8f;

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float dx = x - center;
                float dy = y - center;
                float dist = Mathf.Sqrt(dx * dx + dy * dy);
                float normDist = dist / maxRadius;

                Color col = Color.clear;

                // Fast flash (first 2 frames)
                if (progress < 0.1f)
                {
                    float flashRadius = maxRadius * (1f - progress / 0.1f);
                    float flashEdge = Mathf.SmoothStep(flashRadius - 5, flashRadius + 5, dist);
                    float alpha = flashEdge * (1f - progress / 0.1f);
                    col = new Color(1f, 0.9f, 0.3f, alpha);
                }

                // Spark burst
                float sparkNoise = Mathf.PerlinNoise(x * 0.1f + progress * 20, y * 0.1f);
                if (sparkNoise > 0.98f && dist < maxRadius)
                {
                    col = Color.Lerp(col, new Color(1, 0.8f, 0.2f, 1), 0.9f);
                }

                // Smoke puff (later frames)
                if (progress > 0.2f)
                {
                    float smokeAlpha = (progress - 0.2f) / 0.8f * 0.3f;
                    float smokeNoise = Mathf.PerlinNoise(x * 0.03f, y * 0.03f + progress);
                    float smokeMask = Mathf.SmoothStep(0.4f, 0.7f, smokeNoise);
                    col = Color.Lerp(col, new Color(0.5f, 0.5f, 0.5f, smokeAlpha), smokeMask);
                }

                tex.SetPixel(x, y, col);
            }
        }

        tex.Apply();
        return tex;
    }

    // ========== SPARK ATLAS ==========

    private void GenerateSparkAtlas()
    {
        int atlasWidth = 256 * sparkAtlasCols;
        int atlasHeight = 256 * sparkAtlasRows;

        var atlas = new Texture2D(atlasWidth, atlasHeight, TextureFormat.RGBA32, false, true);
        atlas.name = "Spark_Atlas";
        atlas.wrapMode = TextureWrapMode.Clamp;
        atlas.filterMode = FilterMode.Bilinear;

        int frameCount = sparkAtlasCols * sparkAtlasRows;
        int frameSize = 256;

        for (int frame = 0; frame < frameCount; frame++)
        {
            int col = frame % sparkAtlasCols;
            int row = frame / sparkAtlasCols;

            // Each frame is a different spark variant
            var frameTex = RenderSparkVariant(frameSize, frame);

            for (int y = 0; y < frameSize; y++)
            {
                for (int x = 0; x < frameSize; x++)
                {
                    atlas.SetPixel(col * frameSize + x, (sparkAtlasRows - 1 - row) * frameSize + y, frameTex.GetPixel(x, y));
                }
            }
        }

        atlas.Apply();
        SaveTextureAsset(atlas, "Spark_Atlas");
    }

    private Texture2D RenderSparkVariant(int size, int variant)
    {
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        float center = size * 0.5f;

        // Different spark shapes based on variant
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float dx = x - center;
                float dy = y - center;
                float dist = Mathf.Sqrt(dx * dx + dy * dy);
                float angle = Mathf.Atan2(dy, dx);

                Color col = Color.clear;

                switch (variant % 6)
                {
                    case 0: // Point spark
                        {
                            float radius = size * 0.15f;
                            float edge = Mathf.SmoothStep(radius + 3, radius - 3, dist);
                            col = new Color(1, 0.9f, 0.3f, edge);
                        }
                        break;
                    case 1: // Cross spark
                        {
                            float cross = Mathf.Max(
                                Mathf.Abs(dx) < 2 ? 1 - Mathf.Abs(dy) / (size * 0.3f) : 0,
                                Mathf.Abs(dy) < 2 ? 1 - Mathf.Abs(dx) / (size * 0.3f) : 0
                            );
                            col = new Color(1, 0.8f, 0.2f, cross);
                        }
                        break;
                    case 2: // Line spark
                        {
                            float lineDist = Mathf.Abs(Mathf.Sin(angle * 4) * dist - size * 0.2f);
                            float edge = Mathf.SmoothStep(5, 0, lineDist);
                            col = new Color(1, 0.7f, 0.1f, edge);
                        }
                        break;
                    case 3: // Ring spark
                        {
                            float ringRadius = size * 0.2f;
                            float ringEdge = Mathf.SmoothStep(ringRadius - 3, ringRadius + 3, dist);
                            col = new Color(1, 0.9f, 0.4f, ringEdge);
                        }
                        break;
                    case 4: // Star spark
                        {
                            float star = 0;
                            for (int i = 0; i < 5; i++)
                            {
                                float a = i * Mathf.PI * 2 / 5;
                                float proj = dx * Mathf.Cos(a) + dy * Mathf.Sin(a);
                                if (proj > 0 && Mathf.Abs(dx * Mathf.Sin(a) - dy * Mathf.Cos(a)) < 3)
                                {
                                    star = Mathf.Max(star, 1 - proj / (size * 0.3f));
                                }
                            }
                            col = new Color(1, 0.8f, 0.2f, star);
                        }
                        break;
                    case 5: // Glow spark
                        {
                            float glow = Mathf.Exp(-dist * dist / (size * size * 0.02f));
                            col = new Color(1, 0.9f, 0.3f, glow);
                        }
                        break;
                }

                tex.SetPixel(x, y, col);
            }
        }

        tex.Apply();
        return tex;
    }

    // ========== ALL ==========

    private void GenerateAll()
    {
        GenerateNoise3D();
        GenerateHexGrid();
        BakeExplosionFlipbook();
        BakeShieldHitFlipbook();
        BakeMuzzleFlashFlipbook();
        GenerateSparkAtlas();
        EditorUtility.DisplayDialog("Complete", "All procedural textures generated!\nCheck " + outputFolder, "OK");
    }
}