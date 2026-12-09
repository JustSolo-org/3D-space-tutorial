#if UNITY_EDITOR
using System.Reflection;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Test helper to verify engine trails/plumes and missile fire VFX in Play Mode.
/// Menu: Tools/Star Citizen Upgrade/Test VFX Play Mode
/// </summary>
public static class SC_VfxPlayModeTest
{
    [MenuItem("Tools/Star Citizen Upgrade/Test VFX Play Mode", false, 102)]
    public static void RunTest()
    {
        if (!Application.isPlaying)
        {
            Debug.Log("[SC_VfxPlayModeTest] Not in play mode. Start play mode first, then run this menu item.");
            return;
        }

        var playerGo = GameObject.FindWithTag("Player");
        if (playerGo == null)
        {
            Debug.LogError("[SC_VfxPlayModeTest] No player ship found in scene.");
            return;
        }

        var sc = playerGo.GetComponent<ShipControl>();
        if (sc == null)
        {
            Debug.LogError("[SC_VfxPlayModeTest] No ShipControl on player ship.");
            return;
        }

        // 1. Boost all engines
        var engines = playerGo.GetComponentsInChildren<ShipEngine>(true);
        int boosted = 0;
        foreach (var engine in engines)
        {
            if (engine != null)
            {
                engine.SetManualThrust(1f, true);
                boosted++;
            }
        }
        Debug.Log($"[SC_VfxPlayModeTest] SetManualThrust(1, true) on {boosted} engine(s)");

        // 2. Fire missile from first launcher
        var launchers = playerGo.GetComponentsInChildren<MissileLauncher>(true);
        int fired = 0;
        foreach (var launcher in launchers)
        {
            if (launcher == null) continue;

            // Find a target (any enemy ship)
            Transform target = null;
            var enemies = UnityEngine.Object.FindObjectsByType<EnemyShipController>();
            if (enemies.Length > 0) target = enemies[0].transform;

            if (target != null)
            {
                launcher.SetTarget(target);
            }

            // Fire via reflection (FireMissile is private)
            try
            {
                var fireMethod = launcher.GetType().GetMethod("FireMissile",
                    BindingFlags.NonPublic | BindingFlags.Instance);
                if (fireMethod != null)
                {
                    fireMethod.Invoke(launcher, null);
                    fired++;
                    Debug.Log($"[SC_VfxPlayModeTest] Fired missile from {launcher.gameObject.name}, target: {target?.name ?? "none"}");
                }
            }
            catch (System.Exception ex)
            {
                Debug.LogWarning($"[SC_VfxPlayModeTest] Could not fire missile: {ex.Message}");
            }
        }
        if (fired == 0)
        {
            Debug.LogWarning("[SC_VfxPlayModeTest] No missile launchers found or could not fire.");
        }

        // 3. Capture screenshot
        string path = System.IO.Path.Combine(Application.dataPath, "..", "VFX_Test_Screenshot.png");
        ScreenCapture.CaptureScreenshot(path);
        Debug.Log($"[SC_VfxPlayModeTest] Screenshot captured to {path}");
    }
}
#endif
