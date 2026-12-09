using UnityEngine;

/// <summary>
/// Resolves the logical entity root for ships, stations, escorts, and asteroids
/// without accidentally climbing into scene container objects such as Managers.
/// </summary>
public static class EntityRootUtility
{
    public static Transform ResolveEntityRoot(Transform target)
    {
        if (target == null) return null;

        ShipControl ship = target.GetComponentInParent<ShipControl>(true);
        if (ship != null) return ship.transform;

        SpaceStationController station = target.GetComponentInParent<SpaceStationController>(true);
        if (station != null) return station.transform;

        EscortShipController escort = target.GetComponentInParent<EscortShipController>(true);
        if (escort != null) return escort.transform;

        DamageHandler damageHandler = target.GetComponentInParent<DamageHandler>(true);
        if (damageHandler != null) return damageHandler.transform;

        Asteroid asteroid = target.GetComponentInParent<Asteroid>(true);
        if (asteroid != null) return asteroid.transform;

        return target;
    }

    public static Transform ResolveShipTransform(Component component, Rigidbody rigidbody = null)
    {
        if (component != null)
        {
            ShipControl ship = component.GetComponentInParent<ShipControl>(true);
            if (ship != null) return ship.transform;
        }
        if (rigidbody != null) return rigidbody.transform;
        return component != null ? component.transform : null;
    }
}
