using UnityEngine;

namespace ArcadeCam.Helpers;

internal static class ChaseCameraGeometry
{
    private static Transform _transform;
    private static Transform _parent;
    private static Unit _unit;
    private static Vector3 _localPosition;
    private static Quaternion _localRotation;
    private static bool _captured;

    internal static float MinimumZoomAdjustment() =>
        CameraGeometryMath.MinimumZoomAdjustment(Plugin.MinimumZoomFraction.Value);

    internal static void Reset()
    {
        _captured = false;
        _transform = _parent = null;
        _unit = null;
        _localPosition = Vector3.zero;
        _localRotation = Quaternion.identity;
    }

    internal static void Capture(CameraStateManager cam)
    {
        _transform = cam.transform;
        _parent = _transform.parent;
        _unit = cam.followingUnit;
        _localPosition = _transform.localPosition;
        _localRotation = _transform.localRotation;
        _captured = true;
    }

    internal static void Restore(CameraStateManager cam)
    {
        bool captured = _captured;
        _captured = false;
        if (captured && cam != null && _unit == cam.followingUnit && _transform == cam.transform && _parent == _transform.parent)
        {
            _transform.localPosition = _localPosition;
            _transform.localRotation = _localRotation;
        }
    }

    internal static void Apply(CameraStateManager cam)
    {
        ChaseDiagnostics.BeforeGeometry(cam);
        Vector3 pivot = cam.cameraPivot.position;
        Axes(cam, out Vector3 right, out Vector3 up);
        float pitch = Plugin.CameraOrbitPitch.Value;
        float yaw = Plugin.CameraOrbitYaw.Value;
        cam.transform.position = pivot + AdjustedOffset(cam, cam.transform.position - pivot);
        if (pitch != 0f || yaw != 0f)
        {
            Vector3 forward = CameraGeometryMath.RotateBoom(cam.transform.forward, right, up, pitch, yaw);
            Vector3 viewUp = CameraGeometryMath.RotateBoom(cam.transform.up, right, up, pitch, yaw);
            cam.transform.rotation = CameraPoseMath.LookRotationOr(forward, viewUp, cam.transform.rotation);
        }
        CameraSeparation.Mark(cam, "chase distance and height");
        CameraTerrainAvoidance.Apply(cam, pivot);
    }

    internal static Vector3 AdjustedOffset(CameraStateManager cam, Vector3 offset)
    {
        Axes(cam, out Vector3 right, out Vector3 up);
        return CameraGeometryMath.AdjustOffset(offset, right, up, Plugin.CameraDistanceScale.Value,
            Plugin.CameraHeightOffset.Value, Plugin.CameraOrbitPitch.Value, Plugin.CameraOrbitYaw.Value,
            Plugin.CameraSideOffset.Value);
    }

    internal static float ExpectedDistance(CameraStateManager cam, Vector3 offset)
    {
        Axes(cam, out Vector3 right, out Vector3 up);
        return CameraSeparationMath.GeometryDistance(offset, right, up, Plugin.CameraDistanceScale.Value,
            Plugin.CameraHeightOffset.Value, Plugin.CameraOrbitPitch.Value, Plugin.CameraOrbitYaw.Value,
            Plugin.CameraSideOffset.Value);
    }

    internal static void Axes(CameraStateManager cam, out Vector3 right, out Vector3 up)
    {
        Transform aircraft = cam.followingUnit.transform;
        up = CinematicCamera.Active ? Vector3.up : aircraft.up;
        right = CinematicCamera.Active
            ? Vector3.Cross(up, aircraft.forward).normalized : aircraft.right;
        if (!CameraPoseMath.HasDirection(right))
            right = Vector3.ProjectOnPlane(cam.transform.right, up).normalized;
        if (!CameraPoseMath.HasDirection(right)) right = Vector3.right;
    }

    internal static void ApplyFinalTilt(CameraStateManager cam)
    {
        float tilt = Plugin.CameraTilt.Value;
        if (tilt == 0f || cam.currentState != cam.chaseState || CinematicCamera.UsesOrbit
            || WeaponCamera.IsDisplaying || KillCam.Active) return;
        cam.transform.rotation *= Quaternion.Euler(tilt, 0f, 0f);
    }
}
