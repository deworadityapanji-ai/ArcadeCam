using System;
using System.Collections.Generic;
using System.Reflection;
using ArcadeCam.Helpers;
using HarmonyLib;
using UnityEngine;

namespace ArcadeCam.Patches;

[HarmonyPatch]
internal static class CameraRigTransitionScope
{
    static IEnumerable<MethodBase> TargetMethods()
    {
        yield return AccessTools.Method(typeof(CameraStateManager), nameof(CameraStateManager.SwitchState));
        yield return AccessTools.Method(typeof(CameraStateManager), nameof(CameraStateManager.SetFollowingUnit));
    }

    [HarmonyPriority(Priority.First)]
    static void Prefix(out int? __state) => __state = CameraRigRecovery.BeginTransition();

    static Exception Finalizer(CameraStateManager __instance, int? __state, Exception __exception)
    {
        if (__state is int frame)
        {
            try { CameraRigRecovery.EndTransition(__instance, frame); }
            catch (Exception ex) { CameraHookGuard.Report("finish camera rig transition", ex); }
        }
        return __exception;
    }
}

[HarmonyPatch(typeof(CameraStateManager), nameof(CameraStateManager.SwitchState))]
internal static class CameraSwitchDiagnostics
{
    [HarmonyPriority(Priority.First)]
    static void Prefix(CameraStateManager __instance, out CameraBaseState __state) =>
        __state = __instance.currentState;

    static void Postfix(CameraStateManager __instance, bool __runOriginal, CameraBaseState __state)
    {
        try
        {
            if (!__runOriginal) return;
            var current = __instance.currentState;
            Unit unit = __instance.followingUnit;
            if (__state is HudViewState || current is HudViewState
                || CameraRigRecovery.IsEjecting(unit) || unit is PilotDismounted)
                Plugin.Logger.LogInfo($"ArcadeCam camera switch: {__state?.GetType().Name ?? "none"} → "
                    + $"{current?.GetType().Name ?? "none"}, unit={CameraRigRecovery.Describe(unit)}, "
                    + $"ejecting={CameraRigRecovery.IsEjecting(unit)}, mode={CameraStateManager.cameraMode}");
        }
        catch (Exception ex) { CameraHookGuard.Report("log camera switch", ex); }
    }
}

[HarmonyPatch(typeof(CameraStateManager), nameof(CameraStateManager.SetFollowingUnit))]
internal static class CameraFollowDiagnostics
{
    static void Prefix(CameraStateManager __instance, Unit unit)
    {
        try
        {
            Unit previous = __instance.followingUnit;
            if (__instance.currentState is HudViewState || CameraRigRecovery.IsEjecting(previous)
                || previous is PilotDismounted || unit is PilotDismounted)
                Plugin.Logger.LogInfo($"ArcadeCam camera follow: {CameraRigRecovery.Describe(previous)} → "
                    + $"{CameraRigRecovery.Describe(unit)}, state={__instance.currentState?.GetType().Name ?? "none"}");
        }
        catch (Exception ex) { CameraHookGuard.Report("log camera follow", ex); }
    }
}

[HarmonyPatch(typeof(Aircraft), nameof(Aircraft.StartEjectionSequence))]
internal static class CameraEjectionDiagnostics
{
    static void Prefix(Aircraft __instance)
    {
        try
        {
            var cam = SceneSingleton<CameraStateManager>.i;
            if (cam != null && cam.followingUnit == __instance && !__instance.HasEjected())
                Plugin.Logger.LogInfo($"ArcadeCam camera ejection requested: unit={__instance.name}, "
                    + $"state={cam.currentState?.GetType().Name ?? "none"}, mode={CameraStateManager.cameraMode}");
        }
        catch (Exception ex) { CameraHookGuard.Report("log camera ejection", ex); }
    }
}

[HarmonyPatch]
internal static class CameraTrackingUpdateRecovery
{
    static IEnumerable<MethodBase> TargetMethods()
    {
        yield return AccessTools.Method(typeof(CameraChaseState), nameof(CameraChaseState.UpdateState));
        yield return AccessTools.Method(typeof(CameraOrbitState), nameof(CameraOrbitState.UpdateState));
        yield return AccessTools.Method(typeof(CameraCockpitState), nameof(CameraCockpitState.UpdateState));
    }

    static Exception Finalizer(CameraBaseState __instance, CameraStateManager cam, Exception __exception)
    {
        if (__exception is not (NullReferenceException or MissingReferenceException)) return __exception;
        try
        {
            if (cam == null || (cam.followingUnit != null && !CameraRigRecovery.IsEjecting(cam.followingUnit)
                && !CameraRigRecovery.MissingCockpit(cam.followingUnit))) return __exception;
            CameraHookGuard.Report($"{__instance.GetType().Name} update during aircraft loss", __exception);
            if (cam.currentState == __instance)
                CameraRigRecovery.NoteUpdateFault(cam, "tracking camera threw during aircraft loss");
            return null;
        }
        catch (Exception ex)
        {
            CameraHookGuard.Report("recover tracking camera update", ex);
            return __exception;
        }
    }
}

[HarmonyPatch(typeof(CameraOrbitState), nameof(CameraOrbitState.UpdateState))]
internal static class CameraOrbitSeparation
{
    static void Postfix(CameraStateManager cam, float ___viewDistAdjust, float ___lookAtTargetLerp, RaycastHit ___hit)
    {
        try
        {
            if (!CameraSeparation.HealthyAircraft(cam) || cam.currentState != cam.orbitState
                || cam.cameraPivot == null || (___lookAtTargetLerp > 0f && ___lookAtTargetLerp < 1f)) return;
            float distance = OrbitCourse.Distance(cam.followingUnit.maxRadius, ___viewDistAdjust);
            Vector3 offset = -cam.cameraPivot.forward * distance;
            Quaternion rotation = CameraPoseMath.LookRotationOr(-offset, Vector3.up, cam.transform.rotation);
            CameraSeparation.Begin(cam, offset, rotation, "stock orbit update", ___hit);
        }
        catch (Exception ex) { CameraHookGuard.Report("observe stock orbit distance", ex); }
    }
}

[HarmonyPatch(typeof(CameraOrbitState), nameof(CameraOrbitState.LeaveState))]
internal static class CameraOrbitLeaveRecovery
{
    static Exception Finalizer(CameraStateManager cam, Exception __exception)
    {
        // Native orbit unsubscribes through aircraft.cockpit even if that part
        // is gone. The pivot has already been detached at this point.
        if (__exception is (NullReferenceException or MissingReferenceException)
            && cam != null && CameraRigRecovery.MissingCockpit(cam.followingUnit))
        {
            CameraHookGuard.Report("leave orbit after cockpit loss", __exception);
            return null;
        }
        return __exception;
    }
}

[HarmonyPatch(typeof(CameraCockpitState), nameof(CameraCockpitState.LeaveState))]
internal static class CameraCockpitLeaveRecovery
{
    static Exception Finalizer(CameraStateManager cam, Aircraft ___aircraft, Exception __exception)
    {
        if (__exception is not (NullReferenceException or MissingReferenceException) || cam == null) return __exception;
        // The stock leave loop assumes every pilot object still exists.
        // Only continue the switch if the old aircraft or a pilot was actually lost.
        if (___aircraft != null && ___aircraft.pilots != null
            && !Array.Exists(___aircraft.pilots, pilot => pilot == null)) return __exception;
        CameraHookGuard.Report("leave cockpit after aircraft or pilot loss", __exception);
        try
        {
            if (cam.cockpitCamRender != null) cam.cockpitCamRender.enabled = false;
            if (___aircraft != null)
            {
                ___aircraft.SetCockpitRenderers(false);
                ___aircraft.SetDoppler(true);
            }
        }
        catch (Exception ex) { CameraHookGuard.Report("clean up cockpit after aircraft loss", ex); }
        return null;
    }
}
