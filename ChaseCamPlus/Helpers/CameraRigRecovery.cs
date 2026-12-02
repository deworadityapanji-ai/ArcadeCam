using System;
using System.Collections.Generic;
using ArcadeCam.Patches;
using HarmonyLib;
using UnityEngine;

namespace ArcadeCam.Helpers;

internal static class CameraRigRecovery
{
    private static readonly HashSet<string> Reported = new();
    private static readonly CameraRigRecoveryGate Gate = new();
    private static bool _recovering;
    private static readonly CameraFrameScope Transitions = new();
    private static string _updateFault;
    private static CameraStateManager _faultCamera;
    private static CameraBaseState _faultState;
    private static Unit _faultUnit;
    internal static bool IsRecovering => _recovering;

    internal static bool IsEjecting(Unit unit) => unit is Aircraft aircraft && aircraft != null && aircraft.HasEjected();

    internal static bool MissingCockpit(Unit unit) =>
        unit is Aircraft aircraft && (aircraft == null || aircraft.cockpit == null);

    internal static bool MissingPilot(Aircraft aircraft) =>
        aircraft == null || aircraft.pilots == null || aircraft.pilots.Length == 0 || aircraft.pilots[0] == null;

    private static bool HasPose(Transform node) =>
        node != null && CameraPoseMath.Finite(node.position) && CameraPoseMath.Finite(node.localPosition)
        && CameraPoseMath.ValidRotation(node.rotation) && CameraPoseMath.ValidRotation(node.localRotation);

    internal static bool HasFlightPose(CameraStateManager cam) =>
        HasPose(cam.cameraPivot) && HasPose(cam.transform);

    internal static int BeginTransition() => Transitions.Begin(Time.frameCount);

    internal static void EndTransition(CameraStateManager cam, int token)
    {
        Transitions.End(token);
        if (!ReferenceEquals(cam, null) && cam != null && cam == SceneSingleton<CameraStateManager>.i)
        {
            Gate.ObserveContext(cam, cam.currentState, cam.followingUnit);
            CameraSeparation.EndTransition(cam);
        }
    }

    internal static void ResetChaseSession(CameraStateManager cam)
    {
        Transitions.Active(Time.frameCount);
        Gate.ObserveContext(cam, cam.currentState, cam.followingUnit);
        Gate.ResetPending();
        _faultCamera = null;
        _faultState = null;
        _faultUnit = null;
        _updateFault = null;
    }

    internal static void NoteUpdateFault(CameraStateManager cam, string reason)
    {
        _faultCamera = cam;
        _faultState = cam.currentState;
        _faultUnit = cam.followingUnit;
        _updateFault = reason;
    }

    private static bool RecoveryAllowed() => Plugin.IsActive && !_recovering && !Transitions.Active(Time.frameCount)
        && GameManager.gameState != GameState.Uninitialized && GameManager.gameState != GameState.Menu
        && GameManager.gameState != GameState.ServerWaiting && !CursorManager.GetFlag(CursorFlags.Loading);

    internal static bool SeparationAllowed() => RecoveryAllowed() && !KillCam.Active && !WeaponCamera.IsDisplaying
        && !GameplayUI.GameIsPaused && (GameManager.gameState == GameState.SinglePlayer || GameManager.gameState == GameState.Multiplayer);

    internal static void Check(CameraStateManager cam, bool afterUpdate = false)
    {
        try
        {
            if (cam == null || cam != SceneSingleton<CameraStateManager>.i) return;
            Gate.ObserveContext(cam, cam.currentState, cam.followingUnit);
            string updateFault = null;
            if (afterUpdate)
            {
                if (ReferenceEquals(_faultCamera, cam) && ReferenceEquals(_faultState, cam.currentState)
                    && ReferenceEquals(_faultUnit, cam.followingUnit))
                    updateFault = _updateFault;
                _faultCamera = null;
                _faultState = null;
                _faultUnit = null;
                _updateFault = null;
            }
            float now = Time.unscaledTime;
            if (!RecoveryAllowed() || cam.mainCamera == null)
            {
                Gate.Allow(now, false, null, false);
                return;
            }

            string hardProblem = HardProblem(cam);
            // Read structural symptoms once, after stock camera code has had a
            // chance to finish assigning its unit and rig.
            if (!afterUpdate && hardProblem == null) return;
            string reason = hardProblem ?? StructuralProblem(cam) ?? updateFault;
            if (reason == null)
            {
                string separation = CameraSeparation.Problem(cam, out float actual, out float expected);
                if (Gate.Allow(now, true, separation, false, CameraSeparationMath.DebounceSeconds))
                    CameraSeparation.Restore(cam, separation, actual, expected);
                return;
            }
            if (Gate.Allow(now, true, reason, hardProblem != null)) Recover(cam, reason);
        }
        catch (Exception ex) { CameraHookGuard.Report("validate camera rig", ex); }
    }

    private static string HardProblem(CameraStateManager cam)
    {
        if (HudViewState.IsCurrent(cam) && !HudViewState.OwnsAircraft(cam))
            return "HUD view lost its aircraft";
        if (!HasPose(cam.transform)) return "invalid camera pose";
        if (cam.cameraPivot != null && !HasPose(cam.cameraPivot)) return "invalid pivot pose";
        if (!CameraPoseMath.Finite(cam.mainCamera.fieldOfView) || !CameraPoseMath.Finite(cam.desiredFOV))
            return "invalid field of view";
        return ParentProblem(cam, destroyedOnly: true);
    }

    private static string StructuralProblem(CameraStateManager cam)
    {
        var state = cam.currentState;
        var unit = cam.followingUnit;
        if (state == null) return "camera state lost";
        bool hud = HudViewState.IsCurrent(cam);
        if (hud && !HudViewState.HasOwnedRig(cam))
            return "HUD view lost its camera parents";

        bool chase = state == cam.chaseState;
        bool orbit = state == cam.orbitState;
        bool cockpit = state == cam.cockpitState;
        bool livingAircraft = unit is Aircraft trackedAircraft && trackedAircraft != null && !trackedAircraft.disabled;
        bool tracksAircraftRig = cockpit || ((chase || orbit) && livingAircraft);
        if (tracksAircraftRig)
        {
            if (cam.cameraPivot == null) return "missing camera pivot";
            if (cam.transform.parent != cam.cameraPivot) return "tracking camera lost its connection to the pivot";
        }
        // Map targets and wrecks may have no rigidbody. Chase itself can wait
        // for one. An aircraft with a missing cockpit is a different case.
        if (CameraRigRecoveryGate.LostTrackingCockpit(chase || orbit, livingAircraft, MissingCockpit(unit)))
            return "tracking view lost its aircraft cockpit";
        if (cockpit && (!(unit is Aircraft aircraft) || MissingPilot(aircraft)
            || aircraft.cockpit == null || aircraft.cockpitViewPoint == null))
            return "cockpit view lost its cockpit or pilot";
        // Preview cameras and other spectated units can have their own parents.
        return hud || tracksAircraftRig ? ParentProblem(cam, destroyedOnly: false) : null;
    }

    private static string ParentProblem(CameraStateManager cam, bool destroyedOnly)
    {
        if (BrokenParent(cam.transform, cam, destroyedOnly)
            || (cam.transform.parent != cam.cameraPivot && BrokenParent(cam.cameraPivot, cam, destroyedOnly)))
            return destroyedOnly ? "camera parent belongs to a destroyed aircraft" : "camera parent is a detached aircraft part";
        return null;
    }

    private static bool BrokenParent(Transform node, CameraStateManager cam, bool destroyedOnly)
    {
        for (var parent = node != null ? node.parent : null; !ReferenceEquals(parent, null); parent = parent.parent)
        {
            if (parent == null) return destroyedOnly;
            if (!parent.TryGetComponent<UnitPart>(out var part)) continue;
            if (!ReferenceEquals(part.parentUnit, null) && part.parentUnit == null) return true;
            if (destroyedOnly || !part.IsDetached()) continue;
            var unit = cam.followingUnit as Aircraft;
            bool nativeAirframeView = cam.currentState == cam.chaseState || cam.currentState == cam.orbitState
                                      || cam.currentState == cam.cockpitState;
            // Vanilla follows an escape capsule (and sometimes a broken-off cockpit)
            // until the game clears the aircraft or hands off to the ejected pilot.
            if (!nativeAirframeView || unit == null || unit.cockpit != part || part.rb == null)
                return true;
        }
        return false;
    }

    internal static string Describe(Unit unit) => unit != null ? $"{unit.name} ({unit.GetType().Name})"
        : ReferenceEquals(unit, null) ? "none" : "destroyed";

    private static string Describe(Transform node) => node != null
        ? $"parent={(node.parent != null ? node.parent.name : "none")}, pos={node.position}, rot={node.rotation}"
        : ReferenceEquals(node, null) ? "none" : "destroyed";

    private static void Recover(CameraStateManager cam, string reason)
    {
        if (_recovering || cam == null || cam.mainCamera == null) return;
        _recovering = true;
        try
        {
            var previous = cam.currentState;
            string stateName = previous?.GetType().Name ?? "none";
            if (Reported.Add($"{stateName}: {reason}"))
                Plugin.Logger.LogWarning($"ArcadeCam camera rig recovery ({reason}): state={stateName}, "
                    + $"unit={Describe(cam.followingUnit)}, mode={CameraStateManager.cameraMode}, "
                    + $"pivot[{Describe(cam.cameraPivot)}], camera[{Describe(cam.transform)}], "
                    + $"FOV={cam.mainCamera.fieldOfView}/{cam.desiredFOV}");

            // Preserve the stock ejection hand-off, which tests followingUnit
            // before following the pilot. Repair the rig without changing the unit.
            var unit = cam.followingUnit;
            bool canOrbit = unit != null && !unit.disabled && unit.rb != null && HasPose(unit.transform)
                && !IsEjecting(unit) && !MissingCockpit(unit);
            CameraBaseState destination = previous == cam.selectionState || previous == cam.encyclopediaState
                ? previous : canOrbit ? (CameraBaseState)cam.orbitState : cam.freeState;

            CameraHookGuard.Run("cancel weapon camera during recovery", () => WeaponCamera.CancelFor(cam));
            CameraHookGuard.Run("clear zoom during recovery", PlayerZoom.Dispose);
            CameraHookGuard.Run("reset chase during recovery", CameraChaseStatePatches.ResetOrbit);
            CameraHookGuard.Run("restore HUD view render during recovery", HudViewVisibility.RestoreInterruptedRender);

            Transform camera = cam.transform;
            bool keepPose = HasPose(camera);
            Vector3 position = keepPose ? camera.position
                : unit != null && HasPose(unit.transform)
                    ? unit.transform.position - unit.transform.forward * Mathf.Max(10f, CameraPoseMath.Safe(unit.maxRadius) * 2f)
                    : Vector3.zero;
            if (!CameraPoseMath.Finite(position)) position = Vector3.zero;
            Quaternion rotation = keepPose ? camera.rotation : Quaternion.identity;

            camera.SetParent(null, false);
            camera.SetPositionAndRotation(position, rotation);
            if (cam.cameraPivot == null) cam.cameraPivot = new GameObject("cameraPivot").transform;
            cam.cameraPivot.SetParent(null, false);
            cam.cameraPivot.SetPositionAndRotation(position, rotation);
            cam.cameraVelocity = Vector3.zero;
            float fov = Mathf.Clamp(CameraPoseMath.Safe(PlayerSettings.defaultExternalFoV, 60f), 1f, 179f);
            cam.SetDesiredFoV(fov, fov);

            try { cam.SwitchState(destination); }
            catch (Exception ex)
            {
                CameraHookGuard.Report("switch camera during rig recovery", ex);
                // A partially destroyed old state can throw in LeaveState.
                // Clear that state so the stock free view can still initialize.
                if (cam.currentState == previous)
                    AccessTools.PropertySetter(typeof(CameraStateManager), nameof(CameraStateManager.currentState))
                        .Invoke(cam, new object[] { null });
                if (cam.currentState != cam.freeState) cam.SwitchState(cam.freeState);
            }
        }
        catch (Exception ex) { CameraHookGuard.Report("repair camera rig", ex); }
        finally { _recovering = false; }
    }
}
