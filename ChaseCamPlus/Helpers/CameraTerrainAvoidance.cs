using UnityEngine;

namespace ArcadeCam.Helpers;

internal static class CameraTerrainAvoidance
{
    internal static void Apply(CameraStateManager cam, Vector3 pivot)
    {
        Vector3 toPivot = pivot - cam.transform.position;
        if (toPivot.sqrMagnitude < 0.0001f)
            return;

        Vector3 outward = -toPivot.normalized;
        if (!TryHit(cam, pivot, outward, toPivot.magnitude * 2f, out RaycastHit hit))
            return;

        float distance = CameraSeparationMath.TerrainDistance(hit.distance, Vector3.Dot(-outward, hit.normal));
        if (distance > 0f && distance < toPivot.magnitude)
        {
            cam.transform.position = pivot + outward * distance;
            CameraSeparation.Mark(cam, "ArcadeCam terrain avoidance");
        }
    }

    internal static bool Obstructed(CameraStateManager cam, Vector3 pivot, Vector3 offset) =>
        CameraPoseMath.HasDirection(offset) && TryHit(cam, pivot, offset.normalized, offset.magnitude, out _);

    private static bool TryHit(CameraStateManager cam, Vector3 pivot, Vector3 direction, float distance, out RaycastHit hit)
    {
        if (!Physics.Raycast(pivot, direction, out hit, distance, PhysicsLayers.StaticsMask)) return false;
        if (!BelongsToAircraft(hit, cam.followingUnit as Aircraft)) return true;

        // A modded airframe can put one of its own colliders on a static layer.
        // Look past it for terrain. The extra cast only runs on a self-hit.
        float nearest = float.PositiveInfinity;
        foreach (var other in Physics.RaycastAll(pivot, direction, distance, PhysicsLayers.StaticsMask))
        {
            if (other.distance >= nearest || BelongsToAircraft(other, cam.followingUnit as Aircraft)) continue;
            nearest = other.distance;
            hit = other;
        }
        return CameraPoseMath.Finite(nearest);
    }

    internal static bool BelongsToAircraft(RaycastHit hit, Aircraft aircraft)
    {
        if (aircraft == null || hit.collider == null) return false;
        Transform node = hit.collider.transform;
        return node.IsChildOf(aircraft.transform) || node.GetComponentInParent<UnitPart>()?.parentUnit == aircraft;
    }
}
