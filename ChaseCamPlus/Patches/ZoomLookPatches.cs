using System;
using System.Collections.Generic;
using System.Reflection;
using ArcadeCam.Helpers;
using HarmonyLib;

namespace ArcadeCam.Patches;

[HarmonyPatch]
internal static class ZoomLookPatches
{
    private static bool _overridingSensitivity;

    static IEnumerable<MethodBase> TargetMethods()
    {
        yield return AccessTools.Method(typeof(CameraCockpitState), nameof(CameraCockpitState.UpdateState));
        yield return AccessTools.Method(typeof(CameraOrbitState), "Inputs");
    }

    // Keep the native instructions intact for mods that patch their look calculations.
    [HarmonyPriority(Priority.Last)]
    static void Prefix(out float? __state)
    {
        __state = null;
        try
        {
            float amount = PlayerZoom.Amount;
            float saved = PlayerSettings.viewSensitivity;
            if (_overridingSensitivity || !CameraPoseMath.Finite(amount) || amount <= 1f || !Plugin.ZoomSlowsLook.Value) return;

            __state = saved;
            _overridingSensitivity = true;
            PlayerSettings.viewSensitivity = CameraPoseMath.ScaleLook(saved, amount);
        }
        catch (Exception ex) { CameraHookGuard.Report("scale native look for zoom", ex); }
    }

    [HarmonyPriority(Priority.First)]
    static Exception Finalizer(float? __state, Exception __exception)
    {
        // Only the outer call that changed sensitivity owns the restore.
        if (__state is float savedSensitivity)
        {
            PlayerSettings.viewSensitivity = savedSensitivity;
            _overridingSensitivity = false;
        }
        return __exception;
    }
}
