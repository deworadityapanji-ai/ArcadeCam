using System;
using UnityEngine;

namespace ArcadeCam.Helpers;

internal static class ChaseDiagnosticMath
{
    // Rear is zero yaw, aircraft right is positive yaw, and above is positive
    // pitch. For level-horizon views the caller supplies world up and level right.
    internal static Vector2 BoomAngles(Vector3 offset, Vector3 right, Vector3 up)
    {
        if (!CameraPoseMath.HasDirection(offset) || !CameraPoseMath.HasDirection(right)
            || !CameraPoseMath.HasDirection(up)) return Vector2.zero;
        Vector3 back = Vector3.Cross(up, right).normalized;
        float x = Vector3.Dot(offset, right.normalized);
        float y = Vector3.Dot(offset, up.normalized);
        float z = Vector3.Dot(offset, back);
        return new Vector2((float)(Math.Atan2(x, z) * 180.0 / Math.PI),
            (float)(Math.Atan2(y, Math.Sqrt((double)x * x + (double)z * z)) * 180.0 / Math.PI));
    }

    internal static float AimOff(Vector3 forward, Vector3 toPivot)
    {
        if (!CameraPoseMath.HasDirection(forward) || !CameraPoseMath.HasDirection(toPivot)) return 0f;
        forward = forward.normalized;
        toPivot = toPivot.normalized;
        return (float)(Math.Atan2(Vector3.Cross(forward, toPivot).magnitude,
            Vector3.Dot(forward, toPivot)) * 180.0 / Math.PI);
    }
}
