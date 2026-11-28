using System;
using UnityEngine;

namespace ArcadeCam.Helpers;

internal enum HudViewReturn { Default, Cockpit, Chase }

internal static class HudViewPlacement
{
    // The axes are the transformed half-extents of the mesh's local bounding box.
    internal static float ForwardExtent(Vector3 direction, Vector3 centerFromSeat,
        Vector3 xExtent, Vector3 yExtent, Vector3 zExtent) =>
        Vector3.Dot(direction, centerFromSeat)
        + Math.Abs(Vector3.Dot(direction, xExtent))
        + Math.Abs(Vector3.Dot(direction, yExtent))
        + Math.Abs(Vector3.Dot(direction, zExtent));

    internal static float NoseDistance(float furthestExtent, float aircraftRadius)
    {
        float radius = aircraftRadius > 0f && !float.IsInfinity(aircraftRadius) ? aircraftRadius : 4f;
        if (furthestExtent > 0f && furthestExtent <= Math.Max(3f, radius * 2f))
            return furthestExtent;

        return Math.Max(0.5f, Math.Min(8f, radius * 0.5f));
    }

    internal static HudViewReturn ReturnView(HudViewReturn remembered, bool sameLivingAircraft) =>
        sameLivingAircraft ? remembered : HudViewReturn.Default;
}
