#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;

/// <summary>
/// Adds SC_VfxAutoTest to the player ship and enters Play Mode.
/// Menu: Tools/Star Citizen Upgrade/Add VFX Test & Play
/// </summary>
public static class SC_AddVfxTestAndPlay
{
    [MenuItem("Tools/Star Citizen Upgrade/Add VFX Test & Play", false, 103)]
    public static void AddAndPlay()
    {
        var playerGo = GameObject.FindWithTag("Player");
        if (playerGo == null)
        {
            Debug.LogError("[SC_AddVfxTestAndPlay] No player ship found.");
            return;
        }

        // Remove existing test component if any
        var existing = playerGo.GetComponent<SC_VfxAutoTest>();
        if (existing != null)
            Object.DestroyImmediate(existing);

        playerGo.AddComponent<SC_VfxAutoTest>();
        Debug.Log("[SC_AddVfxTestAndPlay] Added SC_VfxAutoTest to player ship.");

        // Enter play mode
        EditorApplication.isPlaying = true;
    }
}
#endif
