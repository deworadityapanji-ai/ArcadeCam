using UnityEngine;

namespace ArcadeCam.Helpers;

internal static class CameraPoseMath
{
    internal static bool Finite(float value) => !float.IsNaN(value) && !float.IsInfinity(value);
    internal static bool Finite(Vector2 value) => Finite(value.x) && Finite(value.y);
    internal static bool Finite(Vector3 value) => Finite(value.x) && Finite(value.y) && Finite(value.z);

    internal static bool ValidRotation(Quaternion value)
    {
        float lengthSquared = value.x * value.x + value.y * value.y + value.z * value.z + value.w * value.w;
        return Finite(lengthSquared) && lengthSquared > 0.000001f;
    }

    internal static float Safe(float value, float fallback = 0f) => Finite(value) ? value : fallback;
    internal static Vector2 Safe(Vector2 value) => new Vector2(Safe(value.x), Safe(value.y));
    internal static float ScaleLook(float value, float zoom) => Safe(value) / Mathf.Max(1f, Safe(zoom, 1f));
}
