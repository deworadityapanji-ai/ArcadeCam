using System;
using System.Reflection;
using ArcadeCam.Helpers;
using HarmonyLib;
using UnityEngine;

namespace ArcadeCam.Patches;

public class CameraChaseStatePatches
{
    // Where we want to be, and where we currently are. Kept apart so the camera eases into the
    // orbit the same way the rest of the chase state eases, instead of snapping frame to frame.
    private static float _desiredPan;
    private static float _desiredTilt;
    private static float _pan;
    private static float _tilt;
    private static Vector2 _headLook;
    private static bool _wasFreeLookActive;
    private static bool _wasLookingAtTarget;
    private static bool _recenterRequested;
    private static bool _rebaseLook;
    private static bool _hasLookDirections;
    private static CameraStateManager _lookCamera;
    private static Unit _lookUnit;
    private static Vector3 _lastLookDirection, _lastDesiredDirection;
    private static readonly ChaseSessionState Session = new();

    internal static void PreserveLookForHorizonChange()
    {
        if (!_hasLookDirections) return;
        CameraStateManager cam = SceneSingleton<CameraStateManager>.i;
        if (cam != null && cam == _lookCamera
            && cam.currentState == cam.chaseState && cam.followingUnit == _lookUnit)
            _rebaseLook = true;
    }
    private static readonly CenteringInputState CenteringInput = new CenteringInputState();

    internal static void RecenterView()
    {
        ChaseViewReturn.Begin(SceneSingleton<CameraStateManager>.i);
        ChaseTargetLook.RestoreBasePose(SceneSingleton<CameraStateManager>.i);
        ChaseTargetLook.CancelUntilReleased();
        _recenterRequested = true;
    }

    internal static void ResetOrbit()
    {
        Session.Advance();
        _desiredPan = 0f;
        _desiredTilt = 0f;
        _pan = 0f;
        _tilt = 0f;
        _headLook = Vector2.zero;
        _wasFreeLookActive = false;
        _wasLookingAtTarget = false;
        _recenterRequested = false;
        _rebaseLook = false;
        _hasLookDirections = false;
        _lookCamera = null; _lookUnit = null;
        _lastLookDirection = _lastDesiredDirection = Vector3.zero;
        CenteringInput.Reset();
        ChaseViewReturn.Reset();
        ChaseCameraGeometry.Reset();
        ChaseCameraMotion.Reset();
        DynamicChaseCamera.Reset();
        ChasePivotSmoothing.Reset();
        MouseAimView.Reset();
        ChaseFreeLook.Reset();
        ChaseTargetLook.Reset();
    }

    internal static void ResetSession(CameraStateManager cam)
    {
        CameraHookGuard.Run("restore weapon camera entering chase", WeaponCamera.Cancel);
        CameraHookGuard.Run("clear kill camera entering chase", KillCam.ResetCameraSession);
        CameraHookGuard.Run("clear zoom entering chase", PlayerZoom.Dispose);
        CameraHookGuard.Run("release HUD render entering chase", HudViewVisibility.RestoreInterruptedRender);
        ResetOrbit();
        CameraRigRecovery.ResetChaseSession(cam);
        HudViewNativeCycle.ResetExpired();
        CameraSeparation.ResetPose();
        CinematicCamera.SetEnabled(Plugin.LevelHorizonByDefault.Value);
        CinematicCamera.Reset();
        CameraHookGuard.Run("restart chase free look", ChaseFreeLook.EnterChase);
    }

    internal static bool RecordSeparationRecovery(CameraStateManager cam) =>
        Session.RecordRecovery(cam, cam.gameObject.scene.handle, Time.unscaledTime);

    internal static bool RepairRig(CameraStateManager cam)
    {
        if (!CameraSeparation.HealthyAircraft(cam)) return false;
        Transform parent = cam.followingUnit.transform;
        Transform camera = cam.transform;
        if (cam.cameraPivot == null) cam.cameraPivot = new GameObject("cameraPivot").transform;
        Transform pivot = cam.cameraPivot;
        bool repair = camera.parent != pivot || pivot.parent != parent || !CameraRigRecovery.HasFlightPose(cam);
        if (pivot.parent != parent) pivot.SetParent(parent, false);
        if (repair)
        {
            pivot.localPosition = Vector3.zero;
            pivot.localRotation = Quaternion.identity;
            if (camera.parent != pivot) camera.SetParent(pivot, false);
            camera.localPosition = Vector3.zero;
            camera.localRotation = Quaternion.identity;
        }
        if (repair || !CameraPoseMath.UnitScale(pivot.lossyScale))
            pivot.localScale = CameraSeparationMath.InverseScale(parent.lossyScale);
        if (repair || !CameraPoseMath.UnitScale(camera.lossyScale))
            camera.localScale = CameraSeparationMath.InverseScale(pivot.lossyScale);

        // Stock chase entry only assigns followingRB for a detached cockpit.
        if (cam.followingUnit.rb != null) cam.followingRB = cam.followingUnit.rb;
        return repair;
    }

    // Native preset input can replace both vectors during UpdateState.
    [HarmonyPatch(typeof(CameraChaseState), nameof(CameraChaseState.CheckInput))]
    static class CheckInput
    {
        static void Postfix(CameraStateManager cam, float ___orbitDist, ref Vector3 ___posVector,
            ref Vector3 ___targetVector, ref float ___viewDistAdjust)
        {
            try
            {
                if (cam.currentState == cam.chaseState && CameraSeparation.HealthyAircraft(cam))
                {
                    StockChasePreset.Validate(cam, ___orbitDist, ref ___posVector, ref ___targetVector);
                    ___viewDistAdjust = CameraSeparationMath.ChaseZoom(___viewDistAdjust, Plugin.MinimumZoomFraction.Value);
                }
            }
            catch (Exception ex) { CameraHookGuard.Report("validate chase preset", ex); }
        }
    }

    /// <summary>Start every chase session from the default angle.</summary>
    [HarmonyPatch(typeof(CameraChaseState), nameof(CameraChaseState.EnterState))]
    static class EnterState
    {
        static void Prefix(CameraStateManager cam)
        {
            try
            {
                if (cam == null || cam.currentState != cam.chaseState) return;
                ResetSession(cam);
                if (CameraSeparation.HealthyAircraft(cam) && cam.cameraPivot == null)
                    cam.cameraPivot = new GameObject("cameraPivot").transform;
            }
            catch (Exception ex) { CameraHookGuard.Report("prepare chase rig", ex); }
        }

        static void Postfix(CameraStateManager cam, float ___orbitDist, float ___viewDistAdjust,
            ref Vector3 ___posVector, ref Vector3 ___targetVector)
        {
            try
            {
                if (cam == null || cam.currentState != cam.chaseState) return;
                if (!CameraSeparation.HealthyAircraft(cam) || cam.cameraPivot == null) return;
                RepairRig(cam);
                StockChasePreset.Validate(cam, ___orbitDist, ref ___posVector, ref ___targetVector);
                // HUD exit leaves camera and pivot together. Chase moves the
                // pivot to the airframe origin before placing the camera.
                Vector3 pivot = cam.cameraPivot.position;
                Transform aircraft = cam.followingUnit.transform;
                Vector3 offset = CameraSeparationMath.ChaseOffset(___posVector, aircraft.rotation, ___viewDistAdjust);
                if (CameraSeparationMath.Collapsed(Vector3.Distance(cam.transform.position, pivot), offset.magnitude)
                    && !CameraTerrainAvoidance.Obstructed(cam, pivot, offset))
                {
                    Quaternion rotation = CameraPoseMath.LookRotationOr(aircraft.rotation * ___targetVector, aircraft.up, cam.transform.rotation);
                    cam.transform.SetPositionAndRotation(pivot + offset, rotation);
                }
            }
            catch (Exception ex) { CameraHookGuard.Report("enter chase enhancements", ex); }
        }
    }

    // A destroyed cockpit can interrupt the stock exit after it unparents
    // the pivot. Always clear our overlays and let the switch finish in that case.
    [HarmonyPatch(typeof(CameraChaseState), nameof(CameraChaseState.LeaveState))]
    static class LeaveState
    {
        static Exception Finalizer(Exception __exception, CameraStateManager cam)
        {
            CameraHookGuard.Run("reset chase on exit", ResetOrbit);

            if (__exception is (NullReferenceException or MissingReferenceException) && cam != null
                && (cam.followingUnit == null || CameraRigRecovery.MissingCockpit(cam.followingUnit)))
            {
                CameraHookGuard.Report("leave chase after aircraft or cockpit loss", __exception);
                return null;
            }

            return __exception;
        }

    }

    /// <summary>
    /// Vanilla <c>CameraChaseState</c> never reads "Pan View" / "Tilt View" / "Free Look" — chase is
    /// the only camera state in the game with no free look at all. Rather than reproduce the state's
    /// positioning maths, this runs after it and rotates the finished camera around the aircraft, so
    /// it composes with the numpad view presets, the zoom, and the existing smoothing.
    /// </summary>
    [HarmonyPatch(typeof(CameraChaseState), nameof(CameraChaseState.UpdateState))]
    static class UpdateState
    {
        // The stock update checks the rigidbody but can still dereference a missing unit.
        static bool Prefix(CameraStateManager cam, out int __state)
        {
            __state = 0;
            if (cam == null || cam.followingUnit == null || cam.currentState != cam.chaseState) return false;
            try
            {
                WeaponCamera.BeforeCameraUpdate(cam);
                if (WtMouseAimCompatibility.OwnsChase(cam) && _wasFreeLookActive
                    && !ChaseFreeLook.IsActive() && !WtMouseAimCompatibility.NativeFreeLookHeld)
                    ChaseViewReturn.Begin(cam);
                ChaseTargetLook.RestoreBasePose(cam);
                ChaseCameraGeometry.Restore(cam);
                if (cam.followingRB == null && CameraSeparation.HealthyAircraft(cam) && cam.followingUnit.rb != null)
                    cam.followingRB = cam.followingUnit.rb;
                if (!CameraRigRecovery.HasFlightPose(cam))
                {
                    CameraRigRecovery.Check(cam);
                    if (cam.currentState != cam.chaseState) return false;
                    if (!CameraRigRecovery.HasFlightPose(cam) && CameraRigRecovery.SeparationAllowed()
                        && CameraSeparation.HealthyAircraft(cam))
                        RepairRig(cam);
                    if (!CameraRigRecovery.HasFlightPose(cam)) return false;
                }
                __state = Session.Entry;
            }
            catch (Exception ex) { CameraHookGuard.Report("prepare chase update", ex); }
            return true;
        }

        static void Postfix(CameraStateManager cam, float ___viewDistAdjust, float ___orbitDist,
            ref Vector3 ___posVector, ref Vector3 ___targetVector, Quaternion ___cameraCustomRotation,
            ref Quaternion ___cameraRotationPrev, RaycastHit ___hit, int __state, bool __runOriginal)
        {
            try
            {
                if (cam == null || cam.currentState != cam.chaseState || cam.followingUnit == null
                    || CameraRigRecovery.IsEjecting(cam.followingUnit) || CameraRigRecovery.MissingCockpit(cam.followingUnit)
                    || !CameraRigRecovery.HasFlightPose(cam)) return;
                Vector3 reference = StockChasePreset.Validate(cam, ___orbitDist, ref ___posVector, ref ___targetVector);
                Transform aircraft = cam.followingUnit.transform;
                float zoom = CameraSeparationMath.ChaseZoom(___viewDistAdjust, Plugin.MinimumZoomFraction.Value);
                Vector3 expected = CameraSeparationMath.ChaseOffset(reference, aircraft.rotation, zoom);
                Vector3 offset = CameraSeparationMath.ChaseOffset(___posVector, aircraft.rotation, zoom);
                Quaternion rotation = CameraPoseMath.LookRotationOr(aircraft.rotation * ___targetVector,
                    aircraft.up, cam.transform.rotation) * ___cameraCustomRotation;
                bool canApply = Session.CanApply(__state, __runOriginal && cam.followingRB != null);
                string source = canApply ? "stock chase update"
                    : !__runOriginal ? "stock chase update suppressed"
                    : cam.followingRB == null ? "stock chase missing rigidbody"
                    : __state == 0 ? "chase prefix did not finish" : "chase session changed during update";
                CameraSeparation.Begin(cam, offset, rotation, source,
                    canApply ? ___hit : default, expected, allowChaseTransitions: !canApply);
                if (!canApply) return;
                ApplyChase(cam, zoom, ___targetVector, offset, rotation, ref ___cameraRotationPrev);
            }
            catch (Exception ex)
            {
                CameraHookGuard.Report("apply chase enhancements", ex);
                CameraHookGuard.Run("restore native chase pose", () =>
                {
                    ChaseTargetLook.RestoreBasePose(cam);
                    ChaseCameraGeometry.Restore(cam);
                    ResetOrbit();
                });
            }
        }

        private static void ApplyChase(CameraStateManager cam, float zoom, Vector3 ___targetVector,
            Vector3 stockOffset, Quaternion stockRotation,
            ref Quaternion ___cameraRotationPrev)
        {
            // Frame-rate independent replacement for the game's pivot rotation smoothing.
            ChasePivotSmoothing.Apply(cam, ___targetVector, ref ___cameraRotationPrev);

            ChaseCameraGeometry.Capture(cam);
            float dt = CameraPoseMath.Safe(Time.unscaledDeltaTime);
            bool inputAllowed = ChaseInput.IsAllowed(cam);
            bool wtMouseAim = WtMouseAimCompatibility.OwnsChase(cam);
            bool active = ChaseFreeLook.IsActive() || (wtMouseAim && WtMouseAimCompatibility.NativeFreeLookHeld);
            float panInput = inputAllowed ? GameManager.playerInput.GetAxis("Pan View") : 0f;
            float tiltInput = inputAllowed ? GameManager.playerInput.GetAxis("Tilt View") : 0f;
            var controller = GameManager.playerInput?.controllers.GetLastActiveController();
            bool usingStick = controller != null && controller.type == Rewired.ControllerType.Joystick;
            // WT captures mouse input outside Rewired, so its raw deltas may
            // leave Rewired's last-controller type at Joystick. A live look
            // stick still wins; an idle stick must not block mouse free look.
            float stickLookDeadzone = Mathf.Max(0.0001f, Plugin.CenteringDeadzone.Value);
            bool stickLook = usingStick && (Mathf.Abs(panInput) >= stickLookDeadzone
                || Mathf.Abs(tiltInput) >= stickLookDeadzone);
            bool wtMouseLook = wtMouseAim && !stickLook;
            if (wtMouseLook)
            {
                Vector2 step = WtMouseAimCompatibility.FreeLookStep();
                panInput = step.x; tiltInput = step.y;
            }
            panInput = CameraPoseMath.Safe(panInput);
            tiltInput = CameraPoseMath.Safe(tiltInput);
            float deadzone = usingStick ? Plugin.CenteringDeadzone.Value : 0.0001f;
            if (Mathf.Abs(panInput) < deadzone) panInput = 0f;
            if (Mathf.Abs(tiltInput) < deadzone) tiltInput = 0f;
            bool movingLook = panInput != 0f || tiltInput != 0f;
            bool lookingAtTarget = ChaseTargetLook.TryGetTargetPosition(cam, out Vector3 targetPosition);
            CenteringAction centering = CenteringInput.Read(Plugin.CenteringMode.Value, active,
                lookingAtTarget || ChaseTargetLook.IsTransitioning || ChaseViewReturn.IsActive
                    || _rebaseLook || CinematicCamera.IsTransitioning, movingLook,
                Plugin.CenteringEnabled.Value ? Plugin.CenteringForce.Value : 0f, Plugin.CenteringDelay.Value, dt);
            bool targetEnded = _wasLookingAtTarget && !lookingAtTarget;
            bool recentered = _recenterRequested || (targetEnded && Plugin.CenterAfterTargetLook.Value)
                              || centering == CenteringAction.Snap;
            if (recentered)
            {
                _desiredPan = _pan = 0f;
                _desiredTilt = _tilt = 0f;
                _wasFreeLookActive = false;
                cam.transform.SetPositionAndRotation(cam.cameraPivot.position + stockOffset, stockRotation);
                CameraSeparation.Mark(cam, "chase recenter");
                // Keep the uncollided preset as the next stock frame's input.
                ChaseCameraGeometry.Capture(cam);
                KeepOutOfTerrain(cam, cam.cameraPivot.position);
                CinematicCamera.Recenter();
                // An explicit Center press suppresses a held target button until release.
                if (!_recenterRequested && !targetEnded)
                    ChaseTargetLook.Reset();
                _recenterRequested = false;
                _rebaseLook = false;
                _hasLookDirections = false;
                _lookCamera = null; _lookUnit = null;
            }
            _wasLookingAtTarget = lookingAtTarget;

            if (CinematicCamera.Apply(cam, zoom))
            {
                CameraSeparation.Mark(cam, "cinematic / level orbit");
                KeepOutOfTerrain(cam, cam.cameraPivot.position);
            }

            ChaseCameraGeometry.Apply(cam);
            ChaseCameraMotion.Apply(cam, movingLook || Mathf.Abs(_pan) > 1f || Mathf.Abs(_tilt) > 1f,
                lookingAtTarget || ChaseTargetLook.IsTransitioning || ChaseViewReturn.IsActive);
            CameraSeparation.Mark(cam, "chase motion");
            // Leans the camera into manoeuvres. Free look keeps it: the orbit below swings the
            // already-moved camera, so a held look angle still feels the aircraft's motion. Target
            // look and the return from it re-aim the camera, so those pause it. With WT Mouse Aim,
            // WT's aim view keeps this offset because it preserves the camera's relative framing.
            DynamicChaseCamera.Apply(cam,
                lookingAtTarget || ChaseTargetLook.IsTransitioning || ChaseViewReturn.IsActive);
            CameraSeparation.Mark(cam, "dynamic chase");
            MouseAimView.Apply(cam);
            Vector3 referenceUp = wtMouseAim ? MouseAimView.ReferenceUp : CinematicCamera.OrbitReferenceUp(cam);
            Vector3 orbitUp = FreeLookAngles.YawAxis(cam.transform.forward, cam.transform.up, referenceUp);
            Vector3 baseForward = cam.transform.forward;
            float baseElevation = FreeLookAngles.Elevation(baseForward, orbitUp);
            if (_rebaseLook && _hasLookDirections)
            {
                Vector2 current = FreeLookAngles.Rebase(_lastLookDirection, cam.transform.forward, orbitUp);
                Vector2 desired = FreeLookAngles.Rebase(_lastDesiredDirection, cam.transform.forward, orbitUp);
                _pan = current.x; _tilt = current.y;
                _desiredPan = desired.x; _desiredTilt = desired.y;
                _rebaseLook = CinematicCamera.IsTransitioning;
            }
            if (lookingAtTarget)
            {
                _desiredPan = _pan;
                _desiredTilt = _tilt;
            }
            else if (active && !recentered)
            {
                float invert = PlayerSettings.viewInvertPitch ? -1f : 1f;
                panInput = PlayerZoom.ScaleLook(panInput);
                tiltInput = PlayerZoom.ScaleLook(tiltInput);
                float sensitivity = PlayerSettings.viewSensitivity * Plugin.FreeLookSensitivity.Value;
                _desiredPan += wtMouseLook ? panInput * Plugin.FreeLookSensitivity.Value : panInput * 120f * sensitivity * dt;
                _desiredTilt += wtMouseLook ? tiltInput * Plugin.FreeLookSensitivity.Value : tiltInput * 120f * sensitivity * dt * invert;
                _desiredPan = FreeLookAngles.Wrap(_desiredPan);
                _desiredTilt = FreeLookAngles.ClampTilt(_desiredTilt, baseElevation);
                if (centering == CenteringAction.Pull)
                {
                    _desiredPan = CameraCentering.Decay(_desiredPan, Plugin.CenteringForce.Value, dt);
                    _desiredTilt = CameraCentering.Decay(_desiredTilt, Plugin.CenteringForce.Value, dt);
                }
            }
            else if (inputAllowed && !active && (wtMouseAim || !Plugin.KeepFreeLookAngle.Value))
            {
                _desiredPan = 0f;
                _desiredTilt = 0f;
            }
            else if (inputAllowed && !active && _wasFreeLookActive)
            {
                _desiredPan = _pan;
                _desiredTilt = _tilt;
            }
            if (inputAllowed) _wasFreeLookActive = active;

            float t = Mathf.Min(5f * dt / Mathf.Max(CameraPoseMath.Safe(PlayerSettings.viewSmoothing, 0.01f), 0.01f), 1f);
            _pan = FreeLookAngles.Step(_pan, _desiredPan, t);
            _desiredTilt = FreeLookAngles.ClampTilt(_desiredTilt, baseElevation);
            _tilt = FreeLookAngles.StepTilt(_tilt, _desiredTilt, t, baseElevation);

            if (WeaponCamera.IsDisplaying || KillCam.Active)
                _headLook = Vector2.zero;
            else
            {
                // Smooth head pose separately so centering and retained free-look
                // angles only ever act on mouse and stick input.
                Vector2 head = inputAllowed ? ChaseHeadTracking.Read(cam) : Vector2.zero;
                _headLook = new Vector2(FreeLookAngles.Step(_headLook.x, head.x, t),
                    Mathf.Lerp(CameraPoseMath.Safe(_headLook.y), head.y, t));
                if (head == Vector2.zero && _headLook.sqrMagnitude < 0.0001f)
                    _headLook = Vector2.zero;
            }
            bool hasHeadOffset = _headLook.sqrMagnitude > 0f;
            Vector2 orbitLook = hasHeadOffset
                ? FreeLookAngles.CombineHeadLook(_pan, _tilt, _headLook, baseElevation)
                : new Vector2(_pan, _tilt);

            Vector3 pivot = cam.cameraPivot.position;
            Vector3 offset = cam.transform.position - pivot;
            if ((Mathf.Abs(orbitLook.x) >= 0.01f || Mathf.Abs(orbitLook.y) >= 0.01f)
                && offset.sqrMagnitude >= 0.0001f)
            {
                // Build an upright orbit frame before pitching. The limit includes the
                // native camera elevation, so a raised/tilted rig cannot cross a pole.
                Quaternion basis = CameraPoseMath.LookRotationOr(cam.transform.forward, orbitUp, cam.transform.rotation);
                Quaternion orbit = Quaternion.AngleAxis(orbitLook.x, orbitUp)
                                   * Quaternion.AngleAxis(orbitLook.y, basis * Vector3.right);
                Vector3 position = pivot + orbit * offset;
                Quaternion rotation = orbit * basis;
                if (CameraPoseMath.Finite(position) && CameraPoseMath.ValidRotation(rotation))
                {
                    cam.transform.SetPositionAndRotation(position, rotation);
                    CameraSeparation.Mark(cam, "chase free look / head tracking");
                    KeepOutOfTerrain(cam, pivot);
                }
            }

            // Remember manual directions before target tracking/centering overlays.
            _lastLookDirection = hasHeadOffset
                ? FreeLookAngles.Direction(_pan, _tilt, baseForward, orbitUp)
                : cam.transform.forward;
            _lastDesiredDirection = FreeLookAngles.Direction(_desiredPan, _desiredTilt,
                // The orbit was applied to this frame's native base forward.
                baseForward, orbitUp);
            _lookCamera = cam; _lookUnit = cam.followingUnit; _hasLookDirections = true;
            ChaseTargetLook.Apply(cam, lookingAtTarget, targetPosition);
            ChaseViewReturn.Apply(cam);
            ChaseCameraGeometry.ApplyFinalTilt(cam);
        }
        /// <summary>
        /// Orbiting can swing the camera through the ground. This repeats the collision pull-in the
        /// chase state does for its own placement, using the same cast and the same layer mask.
        /// </summary>
        private static void KeepOutOfTerrain(CameraStateManager cam, Vector3 pivot) =>
            CameraTerrainAvoidance.Apply(cam, pivot);
    }
}
