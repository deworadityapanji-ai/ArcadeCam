using System.Linq;
using HarmonyLib;
using Rewired;

namespace ArcadeCam.Helpers;

internal static class HudViewLookDiagnostics
{
    internal static string Describe(CameraStateManager cam)
    {
        Player player = GameManager.playerInput;
        bool active = HudViewState.IsManualLookActive(cam);
        bool virtualJoystick = PlayerSettings.virtualJoystickEnabled;
        bool nativeReadsLook = player != null && virtualJoystick && !player.GetButton("Free Look")
            && PatchHelper.EffectiveCameraMode() == CameraMode.cockpit;
        string nativeRoute = !virtualJoystick ? "off"
            : nativeReadsLook ? "can read look axes" : "look axes withheld";
        var cockpitUpdate = AccessTools.Method(typeof(CameraCockpitState), nameof(CameraCockpitState.UpdateState));
        bool pauel = Harmony.GetPatchInfo(cockpitUpdate)?.Transpilers.Any(
            patch => patch.PatchMethod.DeclaringType?.FullName == "PRF.Fixes.RequireFreelookWithoutVJ") == true;
        return $"freeLookActive={active}, toggle={Plugin.ToggleFreeLook.Value}, autoOnEntry={Plugin.HudViewFreeLookOnEntry.Value}, "
            + $"panSource={AxisSources(player, "Pan View")}, tiltSource={AxisSources(player, "Tilt View")}, "
            + $"lastDevice={player?.controllers.GetLastActiveController()?.type.ToString() ?? "none"}, "
            + $"nativeVJ={nativeRoute}, PauelVJ={HudViewPauelVirtualJoystick.Status}, "
            + $"PauelCockpitFreeLook={(pauel ? "patched, cockpit update inactive" : "not patched")}, "
            + $"WTMouseFlightConfigured={WtMouseAimCompatibility.MouseFlightConfigured?.ToString() ?? "unknown"}";
    }

    private static string AxisSources(Player player, string action)
    {
        var sources = player?.GetCurrentInputSources(action);
        return sources == null || sources.Count == 0
            ? "none at entry"
            : string.Join("+", sources.Select(source => source.controllerType).Distinct());
    }
}
