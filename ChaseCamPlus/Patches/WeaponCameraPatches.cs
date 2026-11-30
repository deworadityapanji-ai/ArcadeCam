using System;
using ArcadeCam.Helpers;
using HarmonyLib;

namespace ArcadeCam.Patches;

[HarmonyPatch(typeof(CameraStateManager), nameof(CameraStateManager.CheckOriginShift))]
internal static class WeaponViewOrigin
{
    [HarmonyPrefix]
    static bool Prefix(CameraStateManager __instance)
    {
        try { return !WeaponCamera.ManagesOrigin(__instance); }
        catch (Exception ex)
        {
            CameraHookGuard.Report("route weapon camera origin shift", ex);
            return true;
        }
    }
}

[HarmonyPatch(typeof(CameraStateManager), nameof(CameraStateManager.SwitchState))]
internal static class CancelWeaponViewOnCameraSwitch
{
    [HarmonyPrefix]
    static void Prefix(CameraStateManager __instance) =>
        CameraHookGuard.Run("cancel weapon camera on view switch", () => WeaponCamera.CancelFor(__instance));
}

[HarmonyPatch(typeof(CameraStateManager), nameof(CameraStateManager.SetFollowingUnit))]
internal static class CancelWeaponViewOnUnitSwitch
{
    [HarmonyPrefix]
    static void Prefix(CameraStateManager __instance) =>
        CameraHookGuard.Run("cancel weapon camera on unit switch", () => WeaponCamera.CancelFor(__instance));
}
