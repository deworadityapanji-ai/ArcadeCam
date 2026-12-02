using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace ArcadeCam.Helpers;

internal static class ChaseDiagnostics
{
    private static readonly FieldInfo Slot = AccessTools.Field(typeof(CameraChaseState), "currentPos");
    private static readonly Dictionary<object, string> SlotNames = new();
    private static readonly Snapshot State = new();
    private static CameraStateManager _camera;
    private static Unit _unit;
    private static int _nativeFrame = -1;
    private static Vector2 _nativeAngles;
    private static Vector3 _right, _up;
    private static float _cfgYaw, _cfgPitch;
    private static long _numpadSeen, _numpadPassed;
    private static bool _sampleReady;

    // One reusable object is serialized immediately by the framework. Updating
    // its numeric fields avoids a dictionary and boxed numbers on every frame.
    internal sealed class Snapshot
    {
        public bool in_chase;
        public string chase_slot = "";
        public float native_yaw_deg, native_pitch_deg;
        public float final_yaw_deg, final_pitch_deg;
        public float boom_m, aim_off_deg;
        public float cfg_yaw, cfg_pitch;
        public long numpad_down_seen, numpad_passed;
    }

    internal static void BeforeGeometry(CameraStateManager cam)
    {
        try
        {
            _camera = cam;
            _unit = cam.followingUnit;
            _nativeFrame = Time.frameCount;
            ChaseCameraGeometry.Axes(cam, out _right, out _up);
            _nativeAngles = ChaseDiagnosticMath.BoomAngles(cam.transform.position - cam.cameraPivot.position, _right, _up);
            _cfgYaw = Plugin.CameraOrbitYaw.Value;
            _cfgPitch = Plugin.CameraOrbitPitch.Value;
        }
        catch (Exception ex)
        {
            _nativeFrame = -1;
            CameraHookGuard.Report("capture pre-geometry diagnostics", ex);
        }
    }

    // Called by the order-10002 updater, after camera recovery, final tilt,
    // weapon preparation and the HUD updaters have finished for this frame.
    internal static void EndLateUpdate()
    {
        _sampleReady = false;
        State.in_chase = false;
        try
        {
            var cam = SceneSingleton<CameraStateManager>.i;
            if (!Plugin.IsActive || cam == null || cam != _camera || cam.followingUnit != _unit
                || cam.currentState != cam.chaseState || cam.cameraPivot == null || _nativeFrame != Time.frameCount)
                return;

            Vector3 offset = cam.transform.position - cam.cameraPivot.position;
            Vector2 angles = ChaseDiagnosticMath.BoomAngles(offset, _right, _up);
            State.native_yaw_deg = _nativeAngles.x;
            State.native_pitch_deg = _nativeAngles.y;
            State.final_yaw_deg = angles.x;
            State.final_pitch_deg = angles.y;
            State.boom_m = CameraPoseMath.Safe(offset.magnitude);
            State.aim_off_deg = ChaseDiagnosticMath.AimOff(cam.transform.forward, -offset);
            State.cfg_yaw = _cfgYaw;
            State.cfg_pitch = _cfgPitch;
            State.chase_slot = ReadSlot(cam.chaseState);
            State.in_chase = _sampleReady = true;
        }
        catch (Exception ex) { CameraHookGuard.Report("capture final chase diagnostics", ex); }
    }

    private static string ReadSlot(CameraChaseState chase)
    {
        object slot = Slot?.GetValue(chase);
        if (slot == null) return "unknown";
        if (SlotNames.TryGetValue(slot, out string name)) return name;
        name = slot.ToString();
        SlotNames.Add(slot, name);
        return name;
    }

    internal static void ObserveNumpad(KeyCode key, bool keyDown, bool passed)
    {
        if (key < KeyCode.Keypad0 || key > KeyCode.Keypad9 || !keyDown) return;
        _numpadSeen++;
        if (passed) _numpadPassed++;
    }

    internal static object AgenticState()
    {
        try
        {
            var cam = SceneSingleton<CameraStateManager>.i;
            State.in_chase = _sampleReady && Plugin.IsActive && cam != null && cam == _camera
                && cam.followingUnit == _unit && cam.currentState == cam.chaseState;
        }
        catch (Exception ex)
        {
            State.in_chase = false;
            CameraHookGuard.Report("read chase diagnostics", ex);
        }
        if (!State.in_chase)
        {
            State.chase_slot = "";
            State.native_yaw_deg = State.native_pitch_deg = State.final_yaw_deg = State.final_pitch_deg = 0f;
            State.boom_m = State.aim_off_deg = State.cfg_yaw = State.cfg_pitch = 0f;
        }
        State.numpad_down_seen = _numpadSeen;
        State.numpad_passed = _numpadPassed;
        return State;
    }
}
