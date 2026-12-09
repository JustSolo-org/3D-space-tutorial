using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Procedural WAV synthesis for engine, blaster, missile, shield SFX layers.
/// Menu: Tools/Star Citizen Upgrade/Synthesize Missing SFX
/// </summary>
public class AudioClipSynthesizer : EditorWindow
{
    private int sampleRate = 44100;
    private string outputFolder = "Assets/_project/Generated/Audio";
    private bool overwriteExisting = false;

    [MenuItem("Tools/Star Citizen Upgrade/Synthesize Missing SFX", false, 106)]
    public static void ShowWindow()
    {
        var window = GetWindow<AudioClipSynthesizer>("Audio Clip Synthesizer");
        window.minSize = new Vector2(450, 550);
        window.Show();
    }

    private void OnGUI()
    {
        EditorGUILayout.Space(10);
        EditorGUILayout.LabelField("Procedural Audio Clip Synthesizer", EditorStyles.boldLabel);
        EditorGUILayout.LabelField("Generates WAV files for engine, blaster, missile, shield layers", EditorStyles.miniLabel);
        EditorGUILayout.Space(10);

        EditorGUILayout.BeginVertical(EditorStyles.helpBox);
        EditorGUILayout.LabelField("Settings", EditorStyles.boldLabel);
        sampleRate = EditorGUILayout.IntField("Sample Rate", sampleRate);
        outputFolder = EditorGUILayout.TextField("Output Folder", outputFolder);
        overwriteExisting = EditorGUILayout.Toggle("Overwrite Existing", overwriteExisting);
        EditorGUILayout.EndVertical();

        EditorGUILayout.Space(10);

        // Engine sounds
        EditorGUILayout.LabelField("Engine Sounds", EditorStyles.boldLabel);
        EditorGUILayout.BeginVertical(EditorStyles.helpBox);
        if (GUILayout.Button("Generate Engine_Idle (Turbine Hum)"))
            GenerateEngineIdle();
        if (GUILayout.Button("Generate Engine_Thrust (Pitch/Volume Modulated)"))
            GenerateEngineThrust();
        if (GUILayout.Button("Generate Engine_Boost (Afterburner Roar)"))
            GenerateEngineBoost();
        if (GUILayout.Button("Generate All Engine Layers"))
            GenerateAllEngine();
        EditorGUILayout.EndVertical();

        EditorGUILayout.Space(5);

        // Blaster sounds
        EditorGUILayout.LabelField("Blaster Sounds", EditorStyles.boldLabel);
        EditorGUILayout.BeginVertical(EditorStyles.helpBox);
        if (GUILayout.Button("Generate Blaster_Fire (Transient + Sub)"))
            GenerateBlasterFire();
        if (GUILayout.Button("Generate Blaster_Overheat (Steam/Alarm)"))
            GenerateBlasterOverheat();
        if (GUILayout.Button("Generate Blaster_ImpactShield (Zap)"))
            GenerateBlasterImpactShield();
        if (GUILayout.Button("Generate Blaster_ImpactHull (Thud)"))
            GenerateBlasterImpactHull();
        if (GUILayout.Button("Generate All Blaster Layers"))
            GenerateAllBlaster();
        EditorGUILayout.EndVertical();

        EditorGUILayout.Space(5);

        // Missile sounds
        EditorGUILayout.LabelField("Missile Sounds", EditorStyles.boldLabel);
        EditorGUILayout.BeginVertical(EditorStyles.helpBox);
        if (GUILayout.Button("Generate Missile_Launch (Eject Clunk)"))
            GenerateMissileLaunch();
        if (GUILayout.Button("Generate Missile_Ignition (Roar)"))
            GenerateMissileIgnition();
        if (GUILayout.Button("Generate Missile_ThrustLoop (Whoosh)"))
            GenerateMissileThrustLoop();
        if (GUILayout.Button("Generate Missile_Explosion (Sub+Body+Crackle)"))
            GenerateMissileExplosion();
        if (GUILayout.Button("Generate All Missile Layers"))
            GenerateAllMissile();
        EditorGUILayout.EndVertical();

        EditorGUILayout.Space(5);

        // Shield sounds
        EditorGUILayout.LabelField("Shield Sounds", EditorStyles.boldLabel);
        EditorGUILayout.BeginVertical(EditorStyles.helpBox);
        if (GUILayout.Button("Generate Shield_Hit (Crackle)"))
            GenerateShieldHit();
        if (GUILayout.Button("Generate Shield_Break (Power Down)"))
            GenerateShieldBreak();
        if (GUILayout.Button("Generate Shield_Recharge (Hum Sweep)"))
            GenerateShieldRecharge();
        if (GUILayout.Button("Generate All Shield Layers"))
            GenerateAllShield();
        EditorGUILayout.EndVertical();

        EditorGUILayout.Space(10);

        if (GUILayout.Button("🚀 Generate ALL Missing SFX", GUILayout.Height(40)))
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
        return $"{outputFolder}/{fileName}.wav";
    }

    private void WriteWAV(string path, float[] samples, int channels = 1)
    {
        if (!overwriteExisting && File.Exists(path))
        {
            Debug.Log($"[AudioClipSynthesizer] Skipping existing: {path}");
            return;
        }

        using (var fs = new FileStream(path, FileMode.Create))
        using (var bw = new BinaryWriter(fs))
        {
            // RIFF header
            bw.Write("RIFF".ToCharArray());
            bw.Write(36 + samples.Length * channels * 2); // file size - 8
            bw.Write("WAVE".ToCharArray());

            // fmt chunk
            bw.Write("fmt ".ToCharArray());
            bw.Write(16); // chunk size
            bw.Write((short)1); // PCM
            bw.Write((short)channels);
            bw.Write(sampleRate);
            bw.Write(sampleRate * channels * 2); // byte rate
            bw.Write((short)(channels * 2)); // block align
            bw.Write((short)16); // bits per sample

            // data chunk
            bw.Write("data".ToCharArray());
            bw.Write(samples.Length * channels * 2);

            // Write samples
            foreach (float sample in samples)
            {
                short s = (short)Mathf.Clamp(sample * 32767f, -32768, 32767);
                bw.Write(s);
            }
        }

        AssetDatabase.ImportAsset(path);
        var importer = AssetImporter.GetAtPath(path) as AudioImporter;
        if (importer != null)
        {
            var settings = importer.defaultSampleSettings;
            settings.loadType = AudioClipLoadType.DecompressOnLoad;
            settings.compressionFormat = AudioCompressionFormat.PCM;
            importer.defaultSampleSettings = settings;
            importer.SaveAndReimport();
        }

        Debug.Log($"[AudioClipSynthesizer] Generated: {path} ({samples.Length / (float)sampleRate:F2}s)");
    }

    // ========== ENGINE ==========

    private void GenerateEngineIdle()
    {
        float duration = 5f; // Loopable
        int length = (int)(sampleRate * duration);
        float[] samples = new float[length];

        // Base turbine hum: multiple harmonics
        float fundamental = 80f; // Hz
        float[] harmonics = { 1f, 2f, 3f, 4f, 5f, 6f, 7f, 8f };
        float[] amplitudes = { 1f, 0.5f, 0.3f, 0.2f, 0.15f, 0.1f, 0.08f, 0.05f };

        for (int i = 0; i < length; i++)
        {
            float t = i / (float)sampleRate;
            float sum = 0f;

            for (int h = 0; h < harmonics.Length; h++)
            {
                float freq = fundamental * harmonics[h];
                sum += amplitudes[h] * Mathf.Sin(2 * Mathf.PI * freq * t);
            }

            // Add slight noise for texture
            sum += UnityEngine.Random.Range(-0.02f, 0.02f);

            // Slow amplitude modulation
            sum *= 0.3f + 0.1f * Mathf.Sin(2 * Mathf.PI * 0.5f * t);

            samples[i] = sum * 0.4f;
        }

        // Apply fade in/out for seamless loop
        int fadeSamples = sampleRate / 10; // 0.1s
        for (int i = 0; i < fadeSamples; i++)
        {
            float f = i / (float)fadeSamples;
            samples[i] *= f;
            samples[length - 1 - i] *= f;
        }

        WriteWAV(GetOutputPath("Engine_Idle"), samples);
    }

    private void GenerateEngineThrust()
    {
        float duration = 5f;
        int length = (int)(sampleRate * duration);
        float[] samples = new float[length];

        // Higher pitch, more harmonics, noise component
        float fundamental = 120f;
        float[] harmonics = { 1f, 2f, 3f, 4f, 5f, 6f, 7f, 8f, 9f, 10f };
        float[] amplitudes = { 1f, 0.6f, 0.4f, 0.3f, 0.25f, 0.2f, 0.15f, 0.1f, 0.08f, 0.05f };

        for (int i = 0; i < length; i++)
        {
            float t = i / (float)sampleRate;
            float sum = 0f;

            for (int h = 0; h < harmonics.Length; h++)
            {
                float freq = fundamental * harmonics[h];
                sum += amplitudes[h] * Mathf.Sin(2 * Mathf.PI * freq * t);
            }

            // Jet noise (filtered white noise)
            float noise = UnityEngine.Random.Range(-1f, 1f);
            // Simple low-pass
            if (i > 0) noise = noise * 0.3f + samples[i - 1] * 0.7f;
            sum += noise * 0.15f;

            // Amplitude modulation
            sum *= 0.5f + 0.2f * Mathf.Sin(2 * Mathf.PI * 1.2f * t);

            samples[i] = sum * 0.5f;
        }

        int fadeSamples = sampleRate / 10;
        for (int i = 0; i < fadeSamples; i++)
        {
            float f = i / (float)fadeSamples;
            samples[i] *= f;
            samples[length - 1 - i] *= f;
        }

        WriteWAV(GetOutputPath("Engine_Thrust"), samples);
    }

    private void GenerateEngineBoost()
    {
        float duration = 3f;
        int length = (int)(sampleRate * duration);
        float[] samples = new float[length];

        // Afterburner: low rumble + high scream + crackle
        float fundamental = 60f;

        for (int i = 0; i < length; i++)
        {
            float t = i / (float)sampleRate;
            float sum = 0f;

            // Low rumble
            sum += 1.5f * Mathf.Sin(2 * Mathf.PI * fundamental * t);
            sum += 0.8f * Mathf.Sin(2 * Mathf.PI * fundamental * 2f * t);
            sum += 0.5f * Mathf.Sin(2 * Mathf.PI * fundamental * 3f * t);

            // High scream (rising)
            float screamFreq = 800f + 400f * t / duration;
            sum += 0.6f * Mathf.Sin(2 * Mathf.PI * screamFreq * t);

            // Crackle noise
            float crackle = UnityEngine.Random.Range(-1f, 1f);
            crackle = Mathf.Sign(crackle) * Mathf.Pow(Mathf.Abs(crackle), 0.5f); // Shape
            sum += crackle * 0.3f * (1f - t / duration); // Fade crackle

            // Ignition transient at start
            if (t < 0.1f)
            {
                sum += Mathf.Sin(2 * Mathf.PI * 200f * t) * Mathf.Exp(-t * 50f) * 2f;
            }

            samples[i] = sum * 0.4f;
        }

        WriteWAV(GetOutputPath("Engine_Boost"), samples);
    }

    private void GenerateAllEngine()
    {
        GenerateEngineIdle();
        GenerateEngineThrust();
        GenerateEngineBoost();
    }

    // ========== BLASTER ==========

    private void GenerateBlasterFire()
    {
        float duration = 0.3f;
        int length = (int)(sampleRate * duration);
        float[] samples = new float[length];

        for (int i = 0; i < length; i++)
        {
            float t = i / (float)sampleRate;
            float sum = 0f;

            // Transient: high-frequency burst
            float transientEnv = Mathf.Exp(-t * 80f);
            float transientFreq = 2000f + 3000f * (1f - transientEnv);
            sum += Mathf.Sin(2 * Mathf.PI * transientFreq * t) * transientEnv * 0.8f;

            // Sub-bass punch
            float subEnv = Mathf.Exp(-t * 30f);
            sum += Mathf.Sin(2 * Mathf.PI * 60f * t) * subEnv * 0.6f;

            // Noise tail
            float noiseEnv = Mathf.Exp(-t * 15f);
            float noise = UnityEngine.Random.Range(-1f, 1f);
            sum += noise * noiseEnv * 0.3f;

            // Harmonics
            sum += 0.3f * Mathf.Sin(2 * Mathf.PI * transientFreq * 2f * t) * transientEnv;
            sum += 0.2f * Mathf.Sin(2 * Mathf.PI * transientFreq * 3f * t) * transientEnv;

            samples[i] = sum * 0.7f;
        }

        WriteWAV(GetOutputPath("Blaster_Fire"), samples);
    }

    private void GenerateBlasterOverheat()
    {
        float duration = 1f;
        int length = (int)(sampleRate * duration);
        float[] samples = new float[length];

        for (int i = 0; i < length; i++)
        {
            float t = i / (float)sampleRate;
            float sum = 0f;

            // Steam hiss
            float noise = UnityEngine.Random.Range(-1f, 1f);
            sum += noise * 0.4f * (1f - t);

            // Alarm tone (rising)
            float alarmFreq = 800f + 400f * Mathf.Sin(2 * Mathf.PI * 2f * t);
            sum += Mathf.Sin(2 * Mathf.PI * alarmFreq * t) * 0.3f * (1f - t);

            samples[i] = sum;
        }

        WriteWAV(GetOutputPath("Blaster_Overheat"), samples);
    }

    private void GenerateBlasterImpactShield()
    {
        float duration = 0.2f;
        int length = (int)(sampleRate * duration);
        float[] samples = new float[length];

        for (int i = 0; i < length; i++)
        {
            float t = i / (float)sampleRate;
            float env = Mathf.Exp(-t * 25f);
            float sum = 0f;

            // Electric zap
            float zapFreq = 1500f + 2000f * (1f - env);
            sum += Mathf.Sin(2 * Mathf.PI * zapFreq * t) * env * 0.6f;
            sum += Mathf.Sin(2 * Mathf.PI * zapFreq * 1.5f * t) * env * 0.4f;
            sum += Mathf.Sin(2 * Mathf.PI * zapFreq * 2f * t) * env * 0.3f;

            // Crackle
            float crackle = UnityEngine.Random.Range(-1f, 1f);
            sum += crackle * env * 0.3f;

            samples[i] = sum * 0.5f;
        }

        WriteWAV(GetOutputPath("Blaster_ImpactShield"), samples);
    }

    private void GenerateBlasterImpactHull()
    {
        float duration = 0.3f;
        int length = (int)(sampleRate * duration);
        float[] samples = new float[length];

        for (int i = 0; i < length; i++)
        {
            float t = i / (float)sampleRate;
            float env = Mathf.Exp(-t * 15f);
            float sum = 0f;

            // Heavy thud
            sum += Mathf.Sin(2 * Mathf.PI * 80f * t) * env * 0.8f;
            sum += Mathf.Sin(2 * Mathf.PI * 120f * t) * env * 0.5f;

            // Debris rattle
            float rattle = UnityEngine.Random.Range(-1f, 1f);
            sum += rattle * env * 0.3f;

            // Metal ring
            sum += Mathf.Sin(2 * Mathf.PI * 500f * t) * Mathf.Exp(-t * 50f) * 0.4f;

            samples[i] = sum * 0.6f;
        }

        WriteWAV(GetOutputPath("Blaster_ImpactHull"), samples);
    }

    private void GenerateAllBlaster()
    {
        GenerateBlasterFire();
        GenerateBlasterOverheat();
        GenerateBlasterImpactShield();
        GenerateBlasterImpactHull();
    }

    // ========== MISSILE ==========

    private void GenerateMissileLaunch()
    {
        float duration = 0.15f;
        int length = (int)(sampleRate * duration);
        float[] samples = new float[length];

        for (int i = 0; i < length; i++)
        {
            float t = i / (float)sampleRate;
            float env = Mathf.Exp(-t * 40f);
            float sum = 0f;

            // Pneumatic clunk
            sum += Mathf.Sin(2 * Mathf.PI * 150f * t) * env * 1f;
            sum += Mathf.Sin(2 * Mathf.PI * 200f * t) * env * 0.7f;

            // Air rush
            float noise = UnityEngine.Random.Range(-1f, 1f);
            sum += noise * env * 0.4f;

            samples[i] = sum * 0.8f;
        }

        WriteWAV(GetOutputPath("Missile_Launch"), samples);
    }

    private void GenerateMissileIgnition()
    {
        float duration = 0.3f;
        int length = (int)(sampleRate * duration);
        float[] samples = new float[length];

        for (int i = 0; i < length; i++)
        {
            float t = i / (float)sampleRate;
            float sum = 0f;

            // Rocket motor ignition - rising roar
            float freq = 80f + 120f * t / duration;
            sum += Mathf.Sin(2 * Mathf.PI * freq * t) * 1.5f;
            sum += Mathf.Sin(2 * Mathf.PI * freq * 2f * t) * 0.8f;
            sum += Mathf.Sin(2 * Mathf.PI * freq * 3f * t) * 0.5f;

            // High-pressure gas noise
            float noise = UnityEngine.Random.Range(-1f, 1f);
            sum += noise * 0.5f * (t / duration);

            // Crackle
            float crackle = Mathf.Sign(noise) * Mathf.Pow(Mathf.Abs(noise), 0.3f);
            sum += crackle * 0.3f * (t / duration);

            samples[i] = sum * 0.5f;
        }

        WriteWAV(GetOutputPath("Missile_Ignition"), samples);
    }

    private void GenerateMissileThrustLoop()
    {
        float duration = 5f; // Loopable
        int length = (int)(sampleRate * duration);
        float[] samples = new float[length];

        for (int i = 0; i < length; i++)
        {
            float t = i / (float)sampleRate;
            float sum = 0f;

            // Steady rocket tone
            float fundamental = 100f;
            sum += Mathf.Sin(2 * Mathf.PI * fundamental * t) * 1f;
            sum += Mathf.Sin(2 * Mathf.PI * fundamental * 2f * t) * 0.6f;
            sum += Mathf.Sin(2 * Mathf.PI * fundamental * 3f * t) * 0.4f;
            sum += Mathf.Sin(2 * Mathf.PI * fundamental * 4f * t) * 0.3f;

            // Jet noise
            float noise = UnityEngine.Random.Range(-1f, 1f);
            if (i > 0) noise = noise * 0.2f + samples[i - 1] * 0.8f; // Low-pass
            sum += noise * 0.3f;

            // Subtle modulation
            sum *= 0.9f + 0.1f * Mathf.Sin(2 * Mathf.PI * 0.8f * t);

            samples[i] = sum * 0.4f;
        }

        // Seamless loop
        int fadeSamples = sampleRate / 5;
        for (int i = 0; i < fadeSamples; i++)
        {
            float f = i / (float)fadeSamples;
            samples[i] *= f;
            samples[length - 1 - i] *= f;
        }

        WriteWAV(GetOutputPath("Missile_ThrustLoop"), samples);
    }

    private void GenerateMissileExplosion()
    {
        // Generate three layers
        GenerateExplosionSub();
        GenerateExplosionBody();
        GenerateExplosionCrackle();
    }

    private void GenerateExplosionSub()
    {
        float duration = 1.5f;
        int length = (int)(sampleRate * duration);
        float[] samples = new float[length];

        for (int i = 0; i < length; i++)
        {
            float t = i / (float)sampleRate;
            float env = Mathf.Exp(-t * 2f);
            float sum = 0f;

            // Deep sub-bass
            sum += Mathf.Sin(2 * Mathf.PI * 30f * t) * env * 2f;
            sum += Mathf.Sin(2 * Mathf.PI * 45f * t) * env * 1.5f;
            sum += Mathf.Sin(2 * Mathf.PI * 60f * t) * env * 1f;

            samples[i] = sum * 0.5f;
        }

        WriteWAV(GetOutputPath("Missile_Explosion_Sub"), samples);
    }

    private void GenerateExplosionBody()
    {
        float duration = 1f;
        int length = (int)(sampleRate * duration);
        float[] samples = new float[length];

        for (int i = 0; i < length; i++)
        {
            float t = i / (float)sampleRate;
            float env = Mathf.Exp(-t * 3f);
            float sum = 0f;

            // Mid-range explosion body
            float noise = UnityEngine.Random.Range(-1f, 1f);
            sum += noise * env * 1f;

            // Resonant frequencies
            sum += Mathf.Sin(2 * Mathf.PI * 120f * t) * env * 0.8f;
            sum += Mathf.Sin(2 * Mathf.PI * 180f * t) * env * 0.6f;
            sum += Mathf.Sin(2 * Mathf.PI * 250f * t) * env * 0.5f;

            samples[i] = sum * 0.6f;
        }

        WriteWAV(GetOutputPath("Missile_Explosion_Body"), samples);
    }

    private void GenerateExplosionCrackle()
    {
        float duration = 0.8f;
        int length = (int)(sampleRate * duration);
        float[] samples = new float[length];

        for (int i = 0; i < length; i++)
        {
            float t = i / (float)sampleRate;
            float env = Mathf.Exp(-t * 4f);
            float sum = 0f;

            // High-frequency crackle
            float noise = UnityEngine.Random.Range(-1f, 1f);
            noise = Mathf.Sign(noise) * Mathf.Pow(Mathf.Abs(noise), 0.4f);
            sum += noise * env * 0.5f;

            // Occasional pops
            if (UnityEngine.Random.value < 0.001f * env)
            {
                sum += UnityEngine.Random.Range(-1f, 1f) * env * 2f;
            }

            samples[i] = sum * 0.4f;
        }

        WriteWAV(GetOutputPath("Missile_Explosion_Crackle"), samples);
    }

    private void GenerateAllMissile()
    {
        GenerateMissileLaunch();
        GenerateMissileIgnition();
        GenerateMissileThrustLoop();
        GenerateMissileExplosion();
    }

    // ========== SHIELD ==========

    private void GenerateShieldHit()
    {
        float duration = 0.2f;
        int length = (int)(sampleRate * duration);
        float[] samples = new float[length];

        for (int i = 0; i < length; i++)
        {
            float t = i / (float)sampleRate;
            float env = Mathf.Exp(-t * 30f);
            float sum = 0f;

            // Energy zap
            float freq = 2000f + 3000f * (1f - env);
            sum += Mathf.Sin(2 * Mathf.PI * freq * t) * env * 0.5f;
            sum += Mathf.Sin(2 * Mathf.PI * freq * 1.5f * t) * env * 0.4f;

            // Crackle
            float crackle = UnityEngine.Random.Range(-1f, 1f);
            crackle = Mathf.Sign(crackle) * Mathf.Pow(Mathf.Abs(crackle), 0.5f);
            sum += crackle * env * 0.3f;

            samples[i] = sum * 0.5f;
        }

        WriteWAV(GetOutputPath("Shield_Hit"), samples);
    }

    private void GenerateShieldBreak()
    {
        float duration = 1f;
        int length = (int)(sampleRate * duration);
        float[] samples = new float[length];

        for (int i = 0; i < length; i++)
        {
            float t = i / (float)sampleRate;
            float env = 1f - t; // Linear fade
            float sum = 0f;

            // Power-down sweep
            float freq = 800f * env + 200f * (1f - env);
            sum += Mathf.Sin(2 * Mathf.PI * freq * t) * env * 0.5f;

            // Collapse noise
            float noise = UnityEngine.Random.Range(-1f, 1f);
            sum += noise * env * 0.3f;

            // Final thud
            if (t > 0.8f)
            {
                float thudEnv = Mathf.Exp(-(t - 0.8f) * 50f);
                sum += Mathf.Sin(2 * Mathf.PI * 60f * t) * thudEnv * 1f;
            }

            samples[i] = sum * 0.6f;
        }

        WriteWAV(GetOutputPath("Shield_Break"), samples);
    }

    private void GenerateShieldRecharge()
    {
        float duration = 2f;
        int length = (int)(sampleRate * duration);
        float[] samples = new float[length];

        for (int i = 0; i < length; i++)
        {
            float t = i / (float)sampleRate;
            float progress = t / duration;
            float sum = 0f;

            // Rising hum
            float freq = 100f + 300f * progress;
            sum += Mathf.Sin(2 * Mathf.PI * freq * t) * 0.3f * progress;
            sum += Mathf.Sin(2 * Mathf.PI * freq * 2f * t) * 0.2f * progress;
            sum += Mathf.Sin(2 * Mathf.PI * freq * 3f * t) * 0.15f * progress;

            // Shimmer
            sum += Mathf.Sin(2 * Mathf.PI * 1000f * t) * 0.1f * Mathf.Sin(2 * Mathf.PI * 5f * t) * progress;

            samples[i] = sum * 0.4f;
        }

        WriteWAV(GetOutputPath("Shield_Recharge"), samples);
    }

    private void GenerateAllShield()
    {
        GenerateShieldHit();
        GenerateShieldBreak();
        GenerateShieldRecharge();
    }

    // ========== ALL ==========

    private void GenerateAll()
    {
        GenerateAllEngine();
        GenerateAllBlaster();
        GenerateAllMissile();
        GenerateAllShield();
        EditorUtility.DisplayDialog("Complete", "All procedural SFX generated!\nCheck " + outputFolder, "OK");
    }
}