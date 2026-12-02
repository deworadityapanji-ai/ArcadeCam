using System;
using UnityEngine;

namespace ArcadeCam.Helpers;

internal static class CameraGeometryMath
{
    internal static float MinimumZoomAdjustment(float fraction) =>
        Math.Max(0.1f, Math.Min(1f, fraction)) - 1f;

    internal static Vector3 AdjustOffset(Vector3 offset, Vector3 up, float scale, float height) =>
        offset * Math.Max(0.1f, scale) + up * height;

    internal static Vector3 RotateBoom(Vector3 value, Vector3 right, Vector3 up, float pitch, float yaw)
    {
        if (pitch != 0f) value = Rotate(value, right, pitch);
        // Negative yaw moves a rear boom toward the aircraft's right.
        if (yaw != 0f) value = Rotate(value, up, -yaw);
        return value;
    }

    internal static Vector3 AdjustOffset(Vector3 offset, Vector3 right, Vector3 up,
        float scale, float height, float pitch, float yaw, float side)
    {
        Vector3 result = AdjustOffset(offset, up, scale, height);
        result = RotateBoom(result, right, up, pitch, yaw);
        return side == 0f ? result : result + right * side;
    }

    private static Vector3 Rotate(Vector3 value, Vector3 axis, float degrees)
    {
        axis = axis.normalized;
        double radians = degrees * Math.PI / 180.0;
        float cosine = (float)Math.Cos(radians);
        float sine = (float)Math.Sin(radians);
        return value * cosine + Vector3.Cross(axis, value) * sine
            + axis * Vector3.Dot(axis, value) * (1f - cosine);
    }
}
