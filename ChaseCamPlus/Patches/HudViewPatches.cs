using System;
using System.Collections.Generic;
using System.Reflection;
using ArcadeCam.Helpers;
using HarmonyLib;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace ArcadeCam.Patches;

[HarmonyPatch(typeof(CameraCockpitState), nameof(CameraCockpitState.UpdateState))]
internal static class HudViewCockpitCycle
{
    private static CameraStateManager _cockpitUpdate;
    private static bool _deferred;

    static void Prefix(CameraStateManager cam, out bool __state)
    {
        __state = _cockpitUpdate == null && Plugin.HudViewInViewCycle.Value && HudViewState.Available(cam);
        if (__state) _cockpitUpdate = cam;
    }

    internal static bool DeferOrbitRequest(CameraStateManager cam, CameraBaseState requested)
    {
        if (_cockpitUpdate != cam) return false;

        // The actual state request is the evidence of a native short press.
        // Finish the cockpit update before entering HUD so its tail cannot move the nose camera.
        if (!HudViewCycle.RouteNativeCockpitRequest(true, cam.currentState == cam.cockpitState,
            requested == cam.orbitState, Plugin.HudViewInViewCycle.Value, HudViewState.Available(cam)))
            return false;

        _deferred = true;
        return true;
    }

    static void Postfix(CameraStateManager cam, ref bool __state)
    {
        if (!__state) return;
        __state = false;
        bool deferred = _deferred;
        Clear();
        if (!deferred || cam.currentState != cam.cockpitState) return;

        if (!HudViewState.TryTransition(cam, HudViewTransition.NativeCycle))
            cam.SwitchState(cam.orbitState);
    }

    static Exception Finalizer(bool __state, Exception __exception)
    {
        if (__state) Clear();
        return __exception;
    }

    private static void Clear()
    {
        _deferred = false;
        _cockpitUpdate = null;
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

    static void Postfix() => HudViewState.SyncIfCurrent(SceneSingleton<CameraStateManager>.i);
}

[HarmonyPatch(typeof(PlayerSettings), nameof(PlayerSettings.ApplyPrefs))]
internal static class RefreshNoseFov
{
    static void Postfix()
    {
        var cam = SceneSingleton<CameraStateManager>.i;
        // The game's ApplyPrefs checks the cockpit state's identity.
        if (HudViewState.Showing(cam))
            cam.SetDesiredFoV(PlayerSettings.defaultFoV, PlayerSettings.defaultFoV);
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
        bool active = HudViewVisibility.BeginWorldRender(ref cameraData, out Camera previousCamera);
        __state = (active, previousCamera);
    }

    static Exception Finalizer((bool active, Camera previousCamera) __state, Exception __exception)
    {
        var scope = __state;
        if (scope.active) HudViewVisibility.EndWorldRender(scope.previousCamera);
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
        if (HudViewVisibility.TrackingOpaqueDraw && IsOpaque.GetValue(data) is true)
            HudViewVisibility.ObserveOpaqueDraw(renderingData.cameraData.camera);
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
        if (HudViewVisibility.TrackingOpaqueDraw)
            HudViewVisibility.ObserveOpaqueDraw(renderingData.cameraData.camera);
    }
}
