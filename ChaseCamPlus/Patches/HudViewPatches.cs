using System;
using System.Collections.Generic;
using System.Reflection;
using ArcadeCam.Helpers;
using HarmonyLib;
using UnityEngine;

namespace ArcadeCam.Patches;

[HarmonyPatch]
internal static class HudViewNativeCycle
{
    private static CameraStateManager _updatingCamera;
    private static CameraBaseState _updatingState, _deferred;
    private static int _updateFrame;

    static IEnumerable<MethodBase> TargetMethods()
    {
        yield return AccessTools.Method(typeof(CameraCockpitState), nameof(CameraCockpitState.ChangeState));
        yield return AccessTools.Method(typeof(CameraChaseState), nameof(CameraChaseState.ChangeState));
    }

    static void Prefix(CameraBaseState __instance, CameraStateManager cam, out bool __state)
    {
        ResetExpired();
        __state = cam != null && _updatingCamera == null && cam.currentState == __instance;
        if (!__state) return;
        _updatingCamera = cam;
        _updatingState = __instance;
        _updateFrame = Time.frameCount;
    }

    internal static bool DeferRequest(CameraStateManager cam, CameraBaseState requested)
    {
        ResetExpired();
        if (_updatingCamera != cam) return false;
        var expected = _updatingState == cam.cockpitState ? (CameraBaseState)cam.orbitState : cam.TVState;
        if (_updatingState == cam.currentState && requested == expected && HudViewState.SwitchedByInputThisFrame(cam))
            return true;
        // These are the requests made by a native short press in these two
        // states. Chase's Center request is still handled as a recenter.
        if (!HudViewCycle.RouteNativeRequest(true, _updatingState == cam.currentState, requested == expected,
            HudViewState.CycleStep(cam, HudViewTransition.NativeCycle))) return false;

        _deferred = requested;
        return true;
    }

    [HarmonyPriority(Priority.Last)]
    static void Postfix(CameraStateManager cam, ref bool __state)
    {
        if (!__state) return;
        __state = false;
        var deferred = _deferred;
        var previous = _updatingState;
        Clear();
        if (deferred == null || cam.currentState != previous) return;

        try
        {
            // Finish the native ChangeState request before entering HUD view.
            if (!HudViewState.TryTransition(cam, HudViewTransition.NativeCycle))
                cam.SwitchState(deferred);
        }
        catch (Exception ex)
        {
            CameraHookGuard.Report("native HUD view cycle", ex);
            if (cam.currentState == previous)
                CameraHookGuard.Run("restore native view cycle", () => cam.SwitchState(deferred));
        }
    }

    static Exception Finalizer(bool __state, Exception __exception)
    {
        if (__state) Clear();
        return __exception;
    }

    private static void Clear()
    {
        _deferred = _updatingState = null;
        _updatingCamera = null;
    }

    internal static void ResetExpired()
    {
        if (_updateFrame != Time.frameCount) Clear();
    }
}

[HarmonyPatch]
internal static class RefreshNoseHud
{
    static IEnumerable<MethodBase> TargetMethods()
    {
        yield return AccessTools.Method(typeof(CameraStateManager), nameof(CameraStateManager.SwitchState));
        yield return AccessTools.Method(typeof(DynamicMap), nameof(DynamicMap.Maximize));
        yield return AccessTools.Method(typeof(DynamicMap), nameof(DynamicMap.Minimize));
        yield return AccessTools.Method(typeof(GameplayUI), nameof(GameplayUI.PauseGame));
        yield return AccessTools.Method(typeof(GameplayUI), nameof(GameplayUI.ResumeGame));
    }

    static void Postfix()
    {
        try { HudViewState.SyncIfCurrent(SceneSingleton<CameraStateManager>.i); }
        catch (Exception ex) { CameraHookGuard.Report("refresh nose HUD", ex); }
    }
}

[HarmonyPatch(typeof(PlayerSettings), nameof(PlayerSettings.ApplyPrefs))]
internal static class RefreshNoseFov
{
    static void Postfix()
    {
        try
        {
            var cam = SceneSingleton<CameraStateManager>.i;
            // The game's ApplyPrefs checks the cockpit state's identity.
            if (HudViewState.Showing(cam))
                cam.SetDesiredFoV(PlayerSettings.defaultFoV, PlayerSettings.defaultFoV);
        }
        catch (Exception ex) { CameraHookGuard.Report("refresh nose FOV", ex); }
    }
}
