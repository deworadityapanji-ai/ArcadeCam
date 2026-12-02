using ArcadeCam.Patches;
using UnityEngine;

namespace ArcadeCam.Helpers;

internal static class CameraSeparation
{
    internal const string ChaseCollapsed = "external camera collapsed toward its pivot";
    internal const string HudDisplaced = "HUD camera displaced from its nose anchor";

    private static CameraStateManager _camera;
    private static CameraBaseState _state;
    private static Unit _unit;
    private static int _frame;
    private static Vector3 _nativeOffset, _expectedOffset, _position;
    private static Quaternion _nativeRotation;
    private static float _nativeDistance;
    private static string _lastMover;
    private static string _loggedReason;
    private static bool _stockSelfHit, _correctStockSelfHit;
    private static bool _allowChaseTransitions;

    internal static bool HealthyAircraft(CameraStateManager cam) => cam != null
        && cam.followingUnit is Aircraft aircraft && aircraft != null && !aircraft.disabled
        && !aircraft.HasEjected() && aircraft.cockpit != null && !aircraft.cockpit.IsDetached();

    internal static float PresetFallbackDistance(Unit unit, float orbitDistance) =>
        Mathf.Max(CameraPoseMath.Safe(orbitDistance), 2f * CameraPoseMath.Safe(unit.maxRadius, 5f));

    internal static void EndTransition(CameraStateManager cam)
    {
        if (_camera != cam || Matches(cam)) return;
        ResetPose();
    }

    internal static void ResetPose()
    {
        _camera = null;
        _state = null;
        _unit = null;
        _frame = -1;
        _nativeOffset = _expectedOffset = _position = Vector3.zero;
        _nativeRotation = Quaternion.identity;
        _nativeDistance = 0f;
        _stockSelfHit = _allowChaseTransitions = false;
        _correctStockSelfHit = false;
        _loggedReason = null;
        _lastMover = null;
    }

    internal static void Begin(CameraStateManager cam, Vector3 nativeOffset, Quaternion rotation,
        string mover, RaycastHit stockHit, Vector3? expectedOffset = null, bool allowChaseTransitions = false)
    {
        if (!Matches(cam))
        {
            _loggedReason = null;
            _correctStockSelfHit = false;
        }
        _camera = cam;
        _state = cam.currentState;
        _unit = cam.followingUnit;
        _frame = Time.frameCount;
        _nativeOffset = nativeOffset;
        _expectedOffset = expectedOffset ?? nativeOffset;
        _allowChaseTransitions = allowChaseTransitions;
        _nativeRotation = rotation;
        _position = cam.transform.position;
        _nativeDistance = Vector3.Distance(_position, cam.cameraPivot.position);
        _stockSelfHit = cam.followingRB != null && CameraSeparationMath.Collapsed(_nativeDistance, _expectedOffset.magnitude)
            && CameraTerrainAvoidance.BelongsToAircraft(stockHit, cam.followingUnit as Aircraft);
        _lastMover = mover;
        if (!_stockSelfHit) _correctStockSelfHit = false;

        // A recovery confirmed that the stock cast was shortening the boom on
        // this aircraft. Don't let that same self-hit undo the repaired pose.
        if (_correctStockSelfHit && CameraRigRecovery.SeparationAllowed() && StableView(cam)
            && !CameraTerrainAvoidance.Obstructed(cam, cam.cameraPivot.position, nativeOffset))
        {
            ApplyNativePose(cam);
            Mark(cam, "stock self-hit correction");
        }
    }

    private static bool Matches(CameraStateManager cam) =>
        _camera == cam && _state == cam.currentState && ReferenceEquals(_unit, cam.followingUnit);

    private static bool StableView(CameraStateManager cam) => cam.currentState != cam.chaseState || _allowChaseTransitions
        || (!CinematicCamera.IsTransitioning && !ChaseViewReturn.IsActive && !ChaseTargetLook.IsTransitioning);

    internal static void Mark(CameraStateManager cam, string mover)
    {
        if (_frame != Time.frameCount || !Matches(cam)) return;
        Vector3 position = cam.transform.position;
        if ((position - _position).sqrMagnitude <= 0.000001f) return;
        _position = position;
        _lastMover = mover;
    }

    internal static string Problem(CameraStateManager cam, out float actual, out float expected)
    {
        actual = expected = 0f;
        if (HealthyAircraft(cam) && cam.cameraPivot != null && CameraRigRecovery.SeparationAllowed())
        {
            if (HudViewState.Showing(cam))
            {
                actual = Vector3.Distance(cam.transform.position, HudViewState.ExpectedNose());
                expected = CameraSeparationMath.HudAnchorTolerance;
                if (CameraSeparationMath.PastHudAnchor(actual)) return HudDisplaced;
            }
            else if ((cam.currentState == cam.chaseState || cam.currentState == cam.orbitState)
                && _frame == Time.frameCount && Matches(cam) && StableView(cam))
            {
                Vector3 pivot = cam.cameraPivot.position;
                Vector3 offset = cam.transform.position - pivot;
                actual = offset.magnitude;
                expected = _expectedOffset.magnitude;
                if (cam.currentState == cam.chaseState)
                {
                    expected = ChaseCameraGeometry.ExpectedDistance(cam, _expectedOffset);
                }
                if (CameraSeparationMath.Collapsed(actual, expected)
                    && !CameraTerrainAvoidance.Obstructed(cam, pivot, _nativeOffset)
                    && !CameraTerrainAvoidance.Obstructed(cam, pivot, offset.normalized * expected))
                    return ChaseCollapsed;
            }
        }
        _loggedReason = null;
        return null;
    }

    internal static void Restore(CameraStateManager cam, string reason, float actual, float expected)
    {
        bool hud = reason == HudDisplaced;
        bool fullReset = !hud && cam.currentState == cam.chaseState && CameraChaseStatePatches.RecordSeparationRecovery(cam);
        string mover = hud ? "HUD nose pose (or an untracked later writer)"
            : (cam.transform.position - _position).sqrMagnitude > 0.000001f ? "untracked writer after " + _lastMover : _lastMover;
        if (!fullReset && _loggedReason != reason)
        {
            Plugin.Logger.LogWarning($"ArcadeCam camera separation recovery ({reason}): state={cam.currentState.GetType().Name}, "
                + $"unit={CameraRigRecovery.Describe(cam.followingUnit)}, distance={actual:F2} m, "
                + $"{(hud ? "anchor tolerance" : "expected distance")}={expected:F2} m, "
                + $"{(hud ? "" : $"distance after stock update={_nativeDistance:F2} m, stock self-hit={_stockSelfHit}, ")}last mover={mover}");
            _loggedReason = reason;
        }
        if (hud)
        {
            // The native cockpit dereferences its viewpoint on entry. A
            // modded aircraft can have a HUD anchor without that transform.
            cam.SwitchState(cam.followingUnit.cockpitViewPoint != null
                ? (CameraBaseState)cam.cockpitState : cam.chaseState);
            return;
        }

        if (cam.currentState == cam.chaseState)
        {
            if (fullReset)
            {
                CameraHookGuard.Run("log full chase reset", () =>
                    Plugin.Logger.LogWarning($"ArcadeCam chase reset after four recoveries in ten seconds, "
                        + $"unit={CameraRigRecovery.Describe(cam.followingUnit)}, distance={actual:F2}/{expected:F2} m, "
                        + $"last mover={mover}, {ChaseResetDiagnostics.Describe(cam)}"));
                Vector3 offset = _nativeOffset;
                Vector3 reference = _expectedOffset;
                Quaternion rotation = _nativeRotation;
                bool selfHit = _stockSelfHit;
                CameraChaseStatePatches.ResetSession(cam);
                CameraChaseStatePatches.RepairRig(cam);
                Begin(cam, offset, rotation, "full chase reset", default, reference);
                _stockSelfHit = selfHit;
            }
            else
            {
                CameraChaseStatePatches.ResetOrbit();
                CinematicCamera.Recenter();
            }
        }
        _correctStockSelfHit = _stockSelfHit;
        ApplyNativePose(cam);
    }

    private static void ApplyNativePose(CameraStateManager cam)
    {
        Quaternion rotation = CameraPoseMath.ValidRotation(_nativeRotation) ? _nativeRotation : cam.transform.rotation;
        cam.transform.SetPositionAndRotation(cam.cameraPivot.position + _nativeOffset, rotation);
    }
}
