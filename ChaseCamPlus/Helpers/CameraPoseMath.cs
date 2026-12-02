using UnityEngine;

namespace ArcadeCam.Helpers;

internal static class CameraPoseMath
{
    internal static bool Finite(float value) => !float.IsNaN(value) && !float.IsInfinity(value);
    internal static bool Finite(Vector2 value) => Finite(value.x) && Finite(value.y);
    internal static bool Finite(Vector3 value) => Finite(value.x) && Finite(value.y) && Finite(value.z);
    internal static bool UnitScale(Vector3 value) => Finite(value) && (value - Vector3.one).sqrMagnitude <= 0.0001f;

    internal static bool HasDirection(Vector3 value)
    {
        float lengthSquared = value.sqrMagnitude;
        return Finite(value) && Finite(lengthSquared) && lengthSquared > 0.000001f;
    }

    internal static bool TryLookAxes(Vector3 direction, Vector3 up, out Vector3 forward, out Vector3 orthogonalUp)
    {
        forward = default;
        orthogonalUp = default;
        if (!HasDirection(direction)) return false;
        forward = direction.normalized;
        if (HasDirection(up))
            orthogonalUp = Vector3.ProjectOnPlane(up.normalized, forward);
        if (!HasDirection(orthogonalUp))
            orthogonalUp = Vector3.ProjectOnPlane(Mathf.Abs(forward.y) < 0.9f ? Vector3.up : Vector3.right, forward);
        orthogonalUp = orthogonalUp.normalized;
        return true;
    }

    internal static Quaternion LookRotationOr(Vector3 direction, Vector3 up, Quaternion fallback) =>
        TryLookAxes(direction, up, out var forward, out var orthogonalUp)
            ? Quaternion.LookRotation(forward, orthogonalUp)
            : ValidRotation(fallback) ? fallback : Quaternion.identity;

    internal static bool ValidRotation(Quaternion value)
    {
        float lengthSquared = value.x * value.x + value.y * value.y + value.z * value.z + value.w * value.w;
        return Finite(lengthSquared) && lengthSquared > 0.000001f;
    }

    internal static float Safe(float value, float fallback = 0f) => Finite(value) ? value : fallback;
    internal static Vector2 Safe(Vector2 value) => new Vector2(Safe(value.x), Safe(value.y));
    internal static float ScaleLook(float value, float zoom) => Safe(value) / Mathf.Max(1f, Safe(zoom, 1f));
}
