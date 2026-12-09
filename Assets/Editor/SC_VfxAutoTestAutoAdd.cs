#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;

/// <summary>
/// Manual menu trigger to add SC_VfxAutoTest to the player ship when desired.
/// Disabled from automatic [InitializeOnLoad] so it does not lock player engines or capture screenshots on every Play.
/// </summary>
public static class SC_VfxAutoTestAutoAdd
{
    [MenuItem("Tools/3D Space Shooter/Add VFX Auto Test To Player")]
    public static void AddToPlayerShip()
    {
        try
        {
            var playerGo = GameObject.FindWithTag("Player");
            if (playerGo == null)
            {
                Debug.Log("[SC_VfxAutoTestAutoAdd] No player ship found in scene.");
                return;
            }

            var existing = playerGo.GetComponent<SC_VfxAutoTest>();
            if (existing != null)
                Object.DestroyImmediate(existing);

            playerGo.AddComponent<SC_VfxAutoTest>();
            Debug.Log("[SC_VfxAutoTestAutoAdd] Added SC_VfxAutoTest to player ship.");
        }
        catch (System.Exception ex)
        {
            Debug.LogWarning("[SC_VfxAutoTestAutoAdd] Failed to add SC_VfxAutoTest: " + ex.Message);
        }
    }
}
#endif
