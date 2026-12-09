using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Ship-agnostic mount point registry.
/// Auto-discovers transforms by child name convention, or binds explicitly assigned transforms.
/// Computes combined bounds for shield fitting and camera framing.
/// </summary>
[DisallowMultipleComponent]
[AddComponentMenu("3D Space Shooter/Ship Mount Rig")]
public class ShipMountRig : MonoBehaviour
{
    #region Mount Point Arrays (Auto-discovered or manually assigned)

    [Header("Engine Nozzles (thrust VFX + audio source positions)")]
    [SerializeField] private Transform[] m_engineNozzles = new Transform[0];
    public IReadOnlyList<Transform> EngineNozzles => m_engineNozzles;

    [Header("Blaster Muzzles (projectile spawn + muzzle flash)")]
    [SerializeField] private Transform[] m_blasterMuzzles = new Transform[0];
    public IReadOnlyList<Transform> BlasterMuzzles => m_blasterMuzzles;

    [Header("Missile Hardpoints (missile spawn + plume attach)")]
    [SerializeField] private Transform[] m_missileHardpoints = new Transform[0];
    public IReadOnlyList<Transform> MissileHardpoints => m_missileHardpoints;

    [Header("Wingtip Trail Emitters (high-G maneuver trails)")]
    [SerializeField] private Transform[] m_wingtipTrails = new Transform[0];
    public IReadOnlyList<Transform> WingtipTrails => m_wingtipTrails;

    [Header("Camera Anchors")]
    [Tooltip("Cockpit camera position (FPV).")]
    [SerializeField] private Transform m_cockpitAnchor;
    public Transform CockpitAnchor => m_cockpitAnchor;

    [Tooltip("Third-person chase camera pivot.")]
    [SerializeField] private Transform m_followAnchor;
    public Transform FollowAnchor => m_followAnchor;

    #endregion

    #region Bounds & Sizing

    [Header("Hull Renderers (for combined bounds calculation)")]
    [SerializeField] private Renderer[] m_hullRenderers = new Renderer[0];
    public IReadOnlyList<Renderer> HullRenderers => m_hullRenderers;

    /// <summary>
    /// Combined world-space bounds of all hull renderers.
    /// Updated in AutoDiscover() and Validate(). Used for shield dome sizing and camera framing.
    /// </summary>
    public Bounds CombinedBounds { get; private set; }

    /// <summary>
    /// Approximate ship radius (max extent from center).
    /// </summary>
    public float ShipRadius => CombinedBounds.extents.magnitude;

    /// <summary>
    /// Ship length (forward extent).
    /// </summary>
    public float ShipLength => CombinedBounds.size.z;

    /// <summary>
    /// Ship wingspan (right extent * 2).
    /// </summary>
    public float ShipWingspan => CombinedBounds.size.x * 2f;

    #endregion

    #region Public API

    private void Awake()
    {
        RecalculateBounds();
    }

    /// <summary>
    /// Automatically discover mount points by child name conventions.
    /// Call from SetupWizard or ShipControl.Start().
    /// Name patterns (case-insensitive):
    ///   EngineNozzle*, Thruster*, Exhaust*
    ///   BlasterMuzzle*, GunMuzzle*, Muzzle*
    ///   MissileHardpoint*, MissilePylon*, MissileBay*
    ///   Wingtip*, WingTip*, Tip*
    ///   CockpitAnchor, CockpitCamera, PilotView
    ///   FollowAnchor, ChaseCamera, CameraPivot
    /// </summary>
    [ContextMenu("Auto Discover Mounts")]
    public void AutoDiscover()
    {
        var engines = new List<Transform>();
        var blasters = new List<Transform>();
        var missiles = new List<Transform>();
        var wingtips = new List<Transform>();
        var renderers = new List<Renderer>();

        Transform cockpit = null;
        Transform follow = null;

        // Search all children recursively
        foreach (Transform child in GetComponentsInChildren<Transform>(true))
        {
            if (child == transform) continue;

            string name = child.name;

            // Skip VFX/slipstream children inside engine/wingtip rigs so they don't duplicate mounts or inflate hull bounds
            if (child.GetComponentInParent<SC_EngineVfxController>(true) != null ||
                child.GetComponentInParent<SC_BoostSlipstreamController>(true) != null)
            {
                continue;
            }

            // Engine nozzles
            if (MatchesAny(name, "EngineNozzle", "Thruster", "Exhaust", "Nozzle"))
            {
                engines.Add(child);
                continue;
            }

            // Blaster muzzles
            if (MatchesAny(name, "BlasterMuzzle", "GunMuzzle", "Muzzle", "Barrel"))
            {
                blasters.Add(child);
                continue;
            }

            // Missile hardpoints
            if (MatchesAny(name, "MissileHardpoint", "MissilePylon", "MissileBay", "MissileLauncher"))
            {
                missiles.Add(child);
                continue;
            }

            // Wingtip trails (skip prefab instances already inside a wingtip socket)
            if (MatchesAny(name, "Wingtip", "WingTip", "Tip_"))
            {
                if (child.parent == null || !MatchesAny(child.parent.name, "Wingtip", "WingTip", "Tip_"))
                {
                    wingtips.Add(child);
                }
                continue;
            }

            // Camera anchors
            if (MatchesAny(name, "CockpitAnchor", "CockpitCamera", "PilotView", "FPVCamera"))
            {
                cockpit = child;
                continue;
            }

            if (MatchesAny(name, "FollowAnchor", "ChaseCamera", "CameraPivot", "ThirdPersonAnchor"))
            {
                follow = child;
                continue;
            }

            // Hull renderers for bounds (skip shields, VFX, trails, and inactive meshes)
            if (!child.gameObject.activeInHierarchy) continue;
            if (child.GetComponentInParent<Shield>(true) != null || MatchesAny(name, "Shield")) continue;
            var renderer = child.GetComponent<Renderer>();
            if (renderer != null && renderer.enabled && !renderer.isPartOfStaticBatch &&
                renderer is not ParticleSystemRenderer && renderer is not TrailRenderer && renderer is not LineRenderer)
            {
                renderers.Add(renderer);
            }
        }

        m_engineNozzles = engines.ToArray();
        m_blasterMuzzles = blasters.ToArray();
        m_missileHardpoints = missiles.ToArray();
        m_wingtipTrails = wingtips.ToArray();
        m_cockpitAnchor = cockpit;
        m_followAnchor = follow;
        m_hullRenderers = renderers.ToArray();

        RecalculateBounds();
        Validate();
    }

    /// <summary>
    /// Recalculate combined bounds from hull renderers in local space.
    /// </summary>
    public void RecalculateBounds()
    {
        if (m_hullRenderers.Length == 0)
        {
            CombinedBounds = new Bounds(Vector3.zero, Vector3.one);
            return;
        }

        bool first = true;
        Bounds combined = default;

        foreach (var r in m_hullRenderers)
        {
            if (r == null || !r.enabled || !r.gameObject.activeInHierarchy) continue;
            if (r.GetComponentInParent<Shield>(true) != null ||
                r.GetComponentInParent<SC_BoostSlipstreamController>(true) != null) continue;
            // Transform renderer's world bounds to rig's local space
            Bounds worldBounds = r.bounds;
            Vector3 localCenter = transform.InverseTransformPoint(worldBounds.center);
            Vector3 localSize = worldBounds.size;
            // Scale size by inverse of rig's lossy scale
            Vector3 lossyScale = transform.lossyScale;
            if (lossyScale.x != 0) localSize.x /= lossyScale.x;
            if (lossyScale.y != 0) localSize.y /= lossyScale.y;
            if (lossyScale.z != 0) localSize.z /= lossyScale.z;
            Bounds localBounds = new Bounds(localCenter, localSize);

            if (first)
            {
                combined = localBounds;
                first = false;
            }
            else
            {
                combined.Encapsulate(localBounds);
            }
        }

        CombinedBounds = first ? new Bounds(Vector3.zero, Vector3.one) : combined;
    }

    /// <summary>
    /// Validate rig and log warnings for missing critical mounts.
    /// </summary>
    public void Validate()
    {
        bool valid = true;

        if (m_engineNozzles.Length == 0)
        {
            Debug.LogWarning($"[ShipMountRig] {name}: No engine nozzles found. Thrust VFX/audio will not play.", this);
            valid = false;
        }

        if (m_blasterMuzzles.Length == 0)
        {
            Debug.LogWarning($"[ShipMountRig] {name}: No blaster muzzles found. Projectiles will spawn from ship center.", this);
        }

        if (m_missileHardpoints.Length == 0)
        {
            Debug.LogWarning($"[ShipMountRig] {name}: No missile hardpoints found. Missiles will spawn from ship center.", this);
        }

        if (m_cockpitAnchor == null)
        {
            Debug.LogWarning($"[ShipMountRig] {name}: No cockpit anchor found. FPV camera will use ship transform.", this);
        }

        if (m_followAnchor == null)
        {
            Debug.LogWarning($"[ShipMountRig] {name}: No follow anchor found. Chase camera will use ship transform.", this);
        }

        if (m_hullRenderers.Length == 0)
        {
            Debug.LogWarning($"[ShipMountRig] {name}: No hull renderers found. Shield bounds will be default.", this);
        }

        if (valid)
        {
            Debug.Log($"[ShipMountRig] {name}: Validated ✓ Engines:{m_engineNozzles.Length} Muzzles:{m_blasterMuzzles.Length} Hardpoints:{m_missileHardpoints.Length} Wingtips:{m_wingtipTrails.Length} Radius:{ShipRadius:F1}m", this);
        }
    }

    /// <summary>
    /// Get the best engine nozzle for a given thrust VFX (round-robin or nearest).
    /// </summary>
    public Transform GetEngineNozzle(int index = 0)
    {
        if (m_engineNozzles.Length == 0) return transform;
        return m_engineNozzles[Mathf.Clamp(index, 0, m_engineNozzles.Length - 1)];
    }

    /// <summary>
    /// Get the best blaster muzzle for a given barrel index.
    /// </summary>
    public Transform GetBlasterMuzzle(int barrelIndex)
    {
        if (m_blasterMuzzles.Length == 0) return transform;
        return m_blasterMuzzles[barrelIndex % m_blasterMuzzles.Length];
    }

    /// <summary>
    /// Get the best missile hardpoint for a given launcher index.
    /// </summary>
    public Transform GetMissileHardpoint(int launcherIndex)
    {
        if (m_missileHardpoints.Length == 0) return transform;
        return m_missileHardpoints[launcherIndex % m_missileHardpoints.Length];
    }

    /// <summary>
    /// Get wingtip trail emitters (left/right pair preferred).
    /// </summary>
    public (Transform left, Transform right) GetWingtipPair()
    {
        if (m_wingtipTrails.Length >= 2)
        {
            // Assume first is left (negative x), second is right (positive x) relative to ship
            Transform left = m_wingtipTrails[0];
            Transform right = m_wingtipTrails[1];

            // Verify by local position
            if (left.localPosition.x > right.localPosition.x)
            {
                (left, right) = (right, left);
            }
            return (left, right);
        }
        else if (m_wingtipTrails.Length == 1)
        {
            return (m_wingtipTrails[0], m_wingtipTrails[0]);
        }
        return (transform, transform);
    }

    #endregion

    #region Helpers

    private static bool MatchesAny(string name, params string[] patterns)
    {
        foreach (var p in patterns)
        {
            if (name.IndexOf(p, StringComparison.OrdinalIgnoreCase) >= 0)
                return true;
        }
        return false;
    }

    #endregion

    #region Editor

#if UNITY_EDITOR
    private void Reset()
    {
        AutoDiscover();
    }

    private void OnValidate()
    {
        RecalculateBounds();
    }

    private void OnDrawGizmosSelected()
    {
        // Draw combined bounds
        Gizmos.color = new Color(0f, 1f, 0.5f, 0.3f);
        Gizmos.matrix = Matrix4x4.TRS(CombinedBounds.center, Quaternion.identity, Vector3.one);
        Gizmos.DrawWireCube(Vector3.zero, CombinedBounds.size);

        // Draw mount points
        Gizmos.color = Color.cyan;
        foreach (var t in m_engineNozzles) if (t) Gizmos.DrawWireSphere(t.position, 0.25f);

        Gizmos.color = Color.yellow;
        foreach (var t in m_blasterMuzzles) if (t) Gizmos.DrawWireSphere(t.position, 0.15f);

        Gizmos.color = Color.magenta;
        foreach (var t in m_missileHardpoints) if (t) Gizmos.DrawWireSphere(t.position, 0.2f);

        Gizmos.color = Color.green;
        foreach (var t in m_wingtipTrails) if (t) Gizmos.DrawWireSphere(t.position, 0.15f);

        if (m_cockpitAnchor) { Gizmos.color = Color.blue; Gizmos.DrawWireSphere(m_cockpitAnchor.position, 0.3f); }
        if (m_followAnchor) { Gizmos.color = Color.white; Gizmos.DrawWireSphere(m_followAnchor.position, 0.3f); }
    }
#endif

    #endregion
}