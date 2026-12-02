using HarmonyLib;
using UnityEngine;

namespace ArcadeCam.Helpers;

internal static class StockChasePreset
{
    private static readonly System.Reflection.FieldInfo Slot = AccessTools.Field(typeof(CameraChaseState), "currentPos");

    internal static Vector3 Validate(CameraStateManager cam, float orbitDistance, ref Vector3 preset, ref Vector3 direction)
    {
        var definition = cam.followingUnit.definition;
        float distance = definition != null ? CameraSeparationMath.OrbitDistance(definition.length, definition.width) : 0f;
        if (distance < 2f) distance = CameraSeparation.PresetFallbackDistance(cam.followingUnit, orbitDistance);
        if (distance < 2f) distance = 10f;

        // Rebuild the reference from the same dimensions and slot as Initialize.
        // Neither the mutable pose fields nor the shared preset table are a floor.
        string slot = Slot?.GetValue(cam.chaseState)?.ToString();
        return CameraSeparationMath.ValidatePreset(slot, distance, ref preset, ref direction);
    }
}
