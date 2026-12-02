using System;
using System.Collections.Generic;
using System.Reflection;
using ArcadeCam.Helpers;
using HarmonyLib;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace ArcadeCam.Patches;

[HarmonyPatch]
internal static class HudViewNativeCycle
{
    private static CameraStateManager _updatingCamera;
    private static CameraBaseState _updatingState, _deferred;
    private static int _updateFrame;

    static IEnumerable<MethodBase> TargetMethods()
    {
        yield return AccessTools.Method(typeof(CameraCockpitState), nameof(CameraCockpitState.UpdateState));
        yield return AccessTools.Method(typeof(CameraChaseState), nameof(CameraChaseState.UpdateState));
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
            // Enter after the native update tail, which still writes pose/FOV.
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
[HarmonyPatch]
internal static class HudViewWorldRender
{
    static MethodBase TargetMethod() => AccessTools.Method(typeof(UniversalRenderPipeline),
        "RenderSingleCamera", new[] { typeof(ScriptableRenderContext), typeof(CameraData).MakeByRefType() });

    static bool Prepare() => TargetMethod() != null;

    static void Prefix(ref CameraData cameraData, out (bool active, Camera previousCamera) __state)
    {
        __state = default;
        try
        {
            bool active = HudViewVisibility.BeginWorldRender(ref cameraData, out Camera previousCamera);
            __state = (active, previousCamera);
        }
        catch (Exception ex) { CameraHookGuard.Report("begin HUD view world render", ex); }
    }

    static Exception Finalizer((bool active, Camera previousCamera) __state, Exception __exception)
    {
        var scope = __state;
        try
        {
            if (scope.active) HudViewVisibility.EndWorldRender(scope.previousCamera);
        }
        catch (Exception ex) { CameraHookGuard.Report("end HUD view world render", ex); }
        return __exception;
    }
}

[HarmonyPatch]
internal static class HudViewForwardOpaqueDraw
{
    private static readonly Type Pass = AccessTools.TypeByName("UnityEngine.Rendering.Universal.Internal.DrawObjectsPass");
    private static readonly FieldInfo IsOpaque = AccessTools.Field(AccessTools.Inner(Pass, "PassData"), "m_IsOpaque");

    static MethodBase TargetMethod() => AccessTools.Method(Pass, "ExecutePass");

    static bool Prepare() => IsOpaque != null && TargetMethod() != null;

    static void Prefix(object data, ref RenderingData renderingData)
    {
        try
        {
            if (HudViewVisibility.TrackingOpaqueDraw && IsOpaque.GetValue(data) is true)
                HudViewVisibility.ObserveOpaqueDraw(renderingData.cameraData.camera);
        }
        catch (Exception ex) { CameraHookGuard.Report("observe HUD view forward draw", ex); }
    }
}

[HarmonyPatch]
internal static class HudViewDeferredOpaqueDraw
{
    static MethodBase TargetMethod() => AccessTools.Method(
        AccessTools.TypeByName("UnityEngine.Rendering.Universal.Internal.GBufferPass"), "ExecutePass");

    static bool Prepare() => TargetMethod() != null;

    static void Prefix(ref RenderingData renderingData)
    {
        try
        {
            if (HudViewVisibility.TrackingOpaqueDraw)
                HudViewVisibility.ObserveOpaqueDraw(renderingData.cameraData.camera);
        }
        catch (Exception ex) { CameraHookGuard.Report("observe HUD view deferred draw", ex); }
    }
}
