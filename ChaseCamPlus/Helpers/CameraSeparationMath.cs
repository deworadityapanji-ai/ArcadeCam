using UnityEngine;

namespace ArcadeCam.Helpers;

internal static class CameraSeparationMath
{
    internal const float DebounceSeconds = 0.3f;
    internal const float HudAnchorTolerance = 3f;

    internal static float GeometryDistance(Vector3 offset, Vector3 right, Vector3 up,
        float scale, float height, float pitch, float yaw, float side) =>
        Mathf.Max(0.05f, CameraGeometryMath.AdjustOffset(offset, right, up, scale, height, pitch, yaw, side).magnitude);

    internal static float OrbitDistance(float length, float width)
    {
        length = Mathf.Max(0f, CameraPoseMath.Safe(length));
        width = Mathf.Max(0f, CameraPoseMath.Safe(width));
        return CameraPoseMath.Safe(Mathf.Max(length, width * 0.7f) + Mathf.Max(width, length * 0.7f));
    }

    internal static bool StockPreset(string slot, float distance, out Vector3 offset, out Vector3 forward)
    {
        forward = Vector3.forward;
        switch (slot)
        {
            case "Back": offset = new Vector3(0f, 0.1f, -1f); break;
            case "Front": offset = Vector3.forward; forward = Vector3.back; break;
            case "Top": offset = Vector3.up; forward = Vector3.down + 0.1f * Vector3.forward; break;
            case "Bottom": offset = Vector3.down; forward = Vector3.up + 0.1f * Vector3.forward; break;
            case "Belly": offset = new Vector3(0f, -0.1f, -0.25f); break;
            case "Tail": offset = new Vector3(0f, 0.1f, -0.25f); break;
            case "WingL": offset = Vector3.left; forward = Vector3.right; break;
            case "WingR": offset = Vector3.right; forward = Vector3.left; break;
            case "WingRootL": offset = new Vector3(-0.1f, 0.05f, 0f); break;
            case "WingRootR": offset = new Vector3(0.1f, 0.05f, 0f); break;
            default: offset = new Vector3(0f, 0.1f * distance, -distance); return false;
        }
        offset *= distance;
        return true;
    }

    internal static Vector3 InverseScale(Vector3 scale) => new(
        InverseAxis(scale.x), InverseAxis(scale.y), InverseAxis(scale.z));

    internal static Vector3 ValidatePreset(string slot, float distance, ref Vector3 preset, ref Vector3 direction)
    {
        bool named = StockPreset(slot, distance, out Vector3 reference, out Vector3 forward);
        if (!CameraPoseMath.HasDirection(preset) || (named && preset.sqrMagnitude < reference.sqrMagnitude * 0.4225f))
        {
            preset = reference;
            direction = forward;
        }
        else if (!named)
        {
            preset = SafePreset(preset, distance);
        }
        if (!CameraPoseMath.HasDirection(direction)) direction = forward;
        return named && reference.sqrMagnitude > preset.sqrMagnitude ? reference : preset;
    }

    private static float InverseAxis(float value) =>
        CameraPoseMath.Finite(value) && Mathf.Abs(value) > 0.0001f ? 1f / value : 1f;

    internal static Vector3 SafePreset(Vector3 preset, float fallbackDistance)
    {
        float nominal = Mathf.Max(0f, CameraPoseMath.Safe(fallbackDistance));
        float minimum = Mathf.Max(0.1f, nominal * 0.05f);
        if (CameraPoseMath.HasDirection(preset) && preset.sqrMagnitude >= minimum * minimum) return preset;

        float distance = nominal >= 2f ? nominal : 10f;
        return new Vector3(0f, distance * 0.1f, -distance);
    }

    internal static Vector3 ChaseOffset(Vector3 preset, Quaternion aircraftRotation, float zoom) =>
        (aircraftRotation * preset) * Mathf.Clamp(1f + CameraPoseMath.Safe(zoom), 0.1f, 11f);

    internal static float ChaseZoom(float zoom, float minimumFraction) =>
        Mathf.Clamp(CameraPoseMath.Safe(zoom),
            CameraGeometryMath.MinimumZoomAdjustment(CameraPoseMath.Safe(minimumFraction, 0.25f)), 10f);

    internal static bool Collapsed(float actual, float expected) =>
        CameraPoseMath.Finite(actual) && CameraPoseMath.Finite(expected) && expected > 0f
        && actual < Mathf.Max(0.05f, expected * 0.35f);

    internal static bool PastHudAnchor(float drift) =>
        CameraPoseMath.Finite(drift) && drift > HudAnchorTolerance;

    // The terrain clearance may put the camera exactly on, or beyond, the
    // pivot. Stay between the pivot and the hit when that happens.
    internal static float TerrainDistance(float hitDistance, float facing) =>
        Mathf.Max(hitDistance - 1f / Mathf.Max(facing, 0.1f), hitDistance * 0.25f);
}
