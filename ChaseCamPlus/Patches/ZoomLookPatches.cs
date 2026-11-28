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
        float amount = PlayerZoom.Amount;
        if (_overridingSensitivity || amount <= 1f || !Plugin.ZoomSlowsLook.Value) return;

        __state = PlayerSettings.viewSensitivity;
        _overridingSensitivity = true;
        PlayerSettings.viewSensitivity = __state.Value / amount;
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
