using System;
using System.Collections;
using System.Reflection;
using System.Text;
using ArcadeCam.Patches;
using UnityEngine;

namespace ArcadeCam.Helpers;

internal static class ChaseResetDiagnostics
{
    private static readonly Type[] Owners =
    {
        typeof(CameraChaseStatePatches), typeof(CinematicCamera), typeof(OrbitCamera),
        typeof(ChaseCameraMotion), typeof(DynamicChaseCamera), typeof(ChaseTargetLook),
        typeof(ChaseViewReturn), typeof(ChasePivotSmoothing), typeof(ChaseCameraGeometry),
        typeof(ChaseFreeLook), typeof(MouseAimView), typeof(CameraSeparation), typeof(CameraRigRecovery),
        typeof(HudViewState), typeof(HudViewNativeCycle), typeof(PlayerZoom), typeof(PlayerZoomLateUpdate),
        typeof(ZoomLookPatches), typeof(WeaponCamera), typeof(KillCam)
    };

    internal static string Describe(CameraStateManager cam)
    {
        var text = new StringBuilder();
        text.Append($"camera parent={DescribeValue(cam.transform.parent, 0)}, scale={cam.transform.lossyScale}, ")
            .Append($"pivot parent={DescribeValue(cam.cameraPivot.parent, 0)}, scale={cam.cameraPivot.lossyScale}, ")
            .Append($"rig finite={CameraRigRecovery.HasFlightPose(cam)}, rb={DescribeValue(cam.followingRB, 0)}, ")
            .Append($"mode={CameraStateManager.cameraMode}, timeScale={Time.timeScale}, "
                + $"viewSmoothing={PlayerSettings.viewSmoothing}, viewSensitivity={PlayerSettings.viewSensitivity}");
        foreach (Type owner in Owners)
        {
            text.Append($" | {owner.Name} ");
            AppendFields(text, owner, null, BindingFlags.Static, 2);
        }
        return text.ToString();
    }

    private static void AppendFields(StringBuilder text, Type type, object instance, BindingFlags scope, int depth)
    {
        text.Append('{');
        foreach (FieldInfo field in type.GetFields(scope | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly))
        {
            if (field.IsLiteral || typeof(MemberInfo).IsAssignableFrom(field.FieldType)) continue;
            text.Append(field.Name).Append('=');
            try { text.Append(DescribeValue(field.GetValue(instance), depth)); }
            catch (Exception ex) { text.Append(ex.GetType().Name); }
            text.Append(", ");
        }
        text.Append('}');
    }

    private static string DescribeValue(object value, int depth)
    {
        if (value == null) return "null";
        if (value is UnityEngine.Object unity) return unity != null ? unity.name : "destroyed";
        if (value is ICollection collection) return $"count:{collection.Count}";

        Type type = value.GetType();
        if (type.IsPrimitive || type.IsEnum || value is string || value is Vector2 || value is Vector3 || value is Quaternion)
            return value.ToString();
        if (depth == 0 || type.Assembly != typeof(ChaseResetDiagnostics).Assembly) return type.Name;
        var text = new StringBuilder();
        AppendFields(text, type, value, BindingFlags.Instance, depth - 1);
        return text.ToString();
    }
}
