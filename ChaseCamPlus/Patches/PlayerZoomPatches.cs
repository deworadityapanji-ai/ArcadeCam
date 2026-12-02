using System;
using System.Collections.Generic;
using System.Reflection;
using ArcadeCam.Helpers;
using HarmonyLib;

namespace ArcadeCam.Patches;

[HarmonyPatch(typeof(CameraStateManager), "LateUpdate")]
internal static class PlayerZoomLateUpdate
{
    private static CameraStateManager _pendingCamera;
    private static int? _zoomScope;

    [HarmonyPriority(Priority.First)]
    static void Prefix(CameraStateManager __instance)
    {
        try
        {
            if (!Plugin.IsActive || __instance != SceneSingleton<CameraStateManager>.i) return;
            _pendingCamera = __instance;
            _zoomScope = null;
            _zoomScope = PlayerZoom.BeginCameraUpdate(__instance);
        }
        catch (Exception ex) { CameraHookGuard.Report("begin camera FOV update", ex); }
        CameraRigRecovery.Check(__instance);
    }

    [HarmonyPriority(Priority.First)]
    static void Postfix(CameraStateManager __instance) => Finish(__instance, advanceZoom: true);

    internal static void Finish(CameraStateManager cam, bool advanceZoom)
    {
        if (_pendingCamera == null || _pendingCamera != cam) return;
        _pendingCamera = null;
        int? zoomScope = _zoomScope;
        _zoomScope = null;
        try
        {
            CameraRigRecovery.Check(cam, afterUpdate: true);
            if (advanceZoom)
            {
                try { KillCam.Tick(cam); }
                catch (Exception ex) { CameraHookGuard.Report("update kill camera", ex); }
                try { PlayerZoom.Tick(cam); }
                catch (Exception ex) { CameraHookGuard.Report("update player zoom", ex); }
            }
        }
        finally
        {
            if (zoomScope is int frame) CloseScope(cam, frame);
        }
    }

    internal static void CloseScope(CameraStateManager cam, int frame)
    {
        try { PlayerZoom.EndCameraUpdate(cam, frame); }
        catch (Exception ex) { CameraHookGuard.Report("restore zoom after camera update", ex); }
    }

    // Reapply the saved zoom if the native update throws before the postfix.
    [HarmonyPriority(Priority.First)]
    static Exception Finalizer(CameraStateManager __instance, Exception __exception)
    {
        Finish(__instance, advanceZoom: false);
        return __exception;
    }
}

[HarmonyPatch(typeof(CameraStateManager), nameof(CameraStateManager.CheckOriginShift))]
internal static class PlayerZoomBeforeOriginShift
{
    // LateUpdate has finished positioning the camera and updating FOV at this point.
    // UI Plus can replay Steady HUD markers before the origin moves, so publish the
    // zoom before its prefix. Calls from the weapon render have no pending update.
    [HarmonyPriority(Priority.First + 1)]
    static void Prefix(CameraStateManager __instance) => PlayerZoomLateUpdate.Finish(__instance, advanceZoom: true);
}

[HarmonyPatch]
internal static class PlayerZoomCameraChanges
{
    static IEnumerable<MethodBase> TargetMethods()
    {
        // View switches copy the main camera's FOV into desiredFOV. Following-unit
        // changes can also write an FOV from LeaveState before switching views.
        yield return AccessTools.Method(typeof(CameraStateManager), nameof(CameraStateManager.SwitchState));
        yield return AccessTools.Method(typeof(CameraStateManager), nameof(CameraStateManager.SetFollowingUnit));
        yield return AccessTools.Method(typeof(CameraStateManager), nameof(CameraStateManager.SetDesiredFoV));
    }

    [HarmonyPriority(Priority.First)]
    static void Prefix(CameraStateManager __instance, out int? __state)
    {
        __state = null;
        try { __state = PlayerZoom.BeginCameraUpdate(__instance); }
        catch (Exception ex) { CameraHookGuard.Report("begin camera switch FOV update", ex); }
    }

    [HarmonyPriority(Priority.First)]
    static Exception Finalizer(CameraStateManager __instance, int? __state, Exception __exception)
    {
        if (__state is int frame) PlayerZoomLateUpdate.CloseScope(__instance, frame);
        return __exception;
    }
}
