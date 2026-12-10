#if UNITY_EDITOR
using UnityEngine;

/// <summary>
/// Auto-test MonoBehaviour: boosts engines, fires missile, captures screenshot on Start.
/// Add this to the player ship before entering Play Mode.
/// </summary>
[RequireComponent(typeof(ShipEngine))]
public class SC_VfxAutoTest : MonoBehaviour
{
    [SerializeField] private bool _runOnStart = true;
    [SerializeField] private float _testDelay = 1.0f;

    private async void Start()
    {
        if (!_runOnStart) return;

        await System.Threading.Tasks.Task.Delay((int)(_testDelay * 1000));
        if (this == null || !Application.isPlaying) return;
        RunTest();
    }

    private void RunTest()
    {
        Debug.Log("[SC_VfxAutoTest] Running VFX auto-test...");

        // 1. Boost engines
        var engines = GetComponentsInChildren<ShipEngine>(true);
        int boosted = 0;
        foreach (var engine in engines)
        {
            if (engine != null)
            {
                engine.SetManualThrust(1f, true);
                boosted++;
            }
        }
        Debug.Log($"[SC_VfxAutoTest] SetManualThrust(1, true) on {boosted} engine(s)");

        // 2. Fire missile
        var launchers = GetComponentsInChildren<MissileLauncher>(true);
        int fired = 0;
        Transform target = null;
        var enemies = UnityEngine.Object.FindObjectsByType<EnemyShipController>();
        if (enemies.Length > 0) target = enemies[0].transform;

        foreach (var launcher in launchers)
        {
            if (launcher == null) continue;
            if (target != null)
            {
                launcher.SetTarget(target);
            }
            try
            {
                var fireMethod = launcher.GetType().GetMethod("FireMissile",
                    System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                if (fireMethod != null)
                {
                    fireMethod.Invoke(launcher, null);
                    fired++;
                    Debug.Log($"[SC_VfxAutoTest] Fired missile from {launcher.gameObject.name}, target: {target?.name ?? "none"}");
                }
            }
            catch (System.Exception ex)
            {
                Debug.LogWarning($"[SC_VfxAutoTest] Could not fire missile: {ex.Message}");
            }
        }
        if (fired == 0)
        {
            Debug.LogWarning("[SC_VfxAutoTest] No missile launchers found or could not fire.");
        }

        // 3. Capture screenshot
        string projectRoot = System.IO.Path.GetFullPath(System.IO.Path.Combine(Application.dataPath, ".."));
        string path = System.IO.Path.Combine(projectRoot, "VFX_Test_Screenshot.png");
        ScreenCapture.CaptureScreenshot(path);
        Debug.Log($"[SC_VfxAutoTest] Screenshot captured to {path}");
        Debug.Log("[SC_VfxAutoTest] VFX auto-test complete.");
    }
}
#endif
