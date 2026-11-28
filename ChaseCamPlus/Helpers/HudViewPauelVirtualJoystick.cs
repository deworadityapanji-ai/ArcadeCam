using System;
using System.Linq;
using HarmonyLib;

namespace ArcadeCam.Helpers;

internal static class HudViewPauelVirtualJoystick
{
    private static bool _checked;
    internal static string Status { get; private set; } = "not checked";

    internal static void Initialize()
    {
        // The first HUD entry happens after optional plugins have installed their patches.
        if (_checked) return;
        _checked = true;
        var update = AccessTools.Method(typeof(PilotPlayerState), "UpdateState");
        var callback = Harmony.GetPatchInfo(update)?.Postfixes.Select(patch => patch.PatchMethod)
            .FirstOrDefault(method => method.DeclaringType?.FullName == "PRF.Fixes.FPSBoundMouseFix"
                && method.Name == "UpdateVirtualJoystick");
        if (callback == null)
        {
            Status = "not patched";
            return;
        }

        try
        {
            new Harmony(MyPluginInfo.PLUGIN_GUID).Patch(callback,
                prefix: new HarmonyMethod(typeof(HudViewPauelVirtualJoystick), nameof(Prefix)),
                finalizer: new HarmonyMethod(typeof(HudViewPauelVirtualJoystick), nameof(Finalizer)));
            Status = "HUD free-look handoff installed";
        }
        catch (Exception error)
        {
            Status = "HUD free-look handoff unavailable";
            Plugin.Logger.LogWarning($"HUD view: could not coordinate Pauel's virtual joystick update: {error.Message}");
        }
    }

    private static void Prefix(Pilot pilot, out bool __state)
    {
        var cam = SceneSingleton<CameraStateManager>.i;
        __state = PlayerSettings.virtualJoystickEnabled && CameraStateManager.cameraMode == CameraMode.cockpit
            && pilot != null && cam != null && cam.followingUnit == pilot.aircraft
            && HudViewState.IsManualLookActive(cam);
        if (__state)
        {
            // Pauel reads the global mode directly. In chase its callback still
            // centers the joystick, but skips accumulating the pan/tilt axes.
            CameraStateManager.cameraMode = CameraMode.chase;
        }
    }

    private static Exception Finalizer(bool __state, Exception __exception)
    {
        if (__state && CameraStateManager.cameraMode == CameraMode.chase)
            CameraStateManager.cameraMode = CameraMode.cockpit;
        return __exception;
    }
}
