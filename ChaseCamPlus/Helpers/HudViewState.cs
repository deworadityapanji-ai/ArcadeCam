using System;
using System.Reflection;
using System.Runtime.CompilerServices;
using HarmonyLib;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace ArcadeCam.Helpers;

internal sealed class HudViewState : CameraBaseState
{
    private sealed class NoseAnchor
    {
        internal Vector3 Position;
        internal Quaternion Rotation;
    }

    private static readonly HudViewState View = new();
    private static readonly ConditionalWeakTable<Aircraft, NoseAnchor> Anchors = new();
    private static readonly FieldInfo Exterior = AccessTools.Field(typeof(Aircraft), "exteriorRenderers");
    private static readonly FieldInfo FlightCanvas = AccessTools.Field(typeof(FlightHud), "canvas");
    private static bool _uiWasOpen;
    private static readonly HudCycleInputGate InputCycle = new();
    private CameraStateManager _manager;
    private Aircraft _aircraft;
    private Transform _pivotParent;
    private NoseAnchor _anchor;
    private HudViewReturn _previous;
    private HudViewTransition _exitSource;
    private string _pendingEntryLog;
    private readonly FreeLookInputState _freeLook = new();
    private readonly HudViewLook _look = new();

    internal static bool IsCurrent(CameraStateManager cam) => cam != null && cam.currentState == View;
    internal static bool SwitchedByInputThisFrame(CameraStateManager cam) => InputCycle.Switched(cam, Time.frameCount);
    internal static bool Showing(CameraStateManager cam) => IsCurrent(cam) && OwnsAircraft(cam);

    internal static bool OwnsAircraft(CameraStateManager cam) => Plugin.IsActive
        && Plugin.EnableHudView.Value && View._manager == cam && View._aircraft != null
        && View._anchor != null && View._pivotParent != null
        && View._aircraft == LivingAircraft(cam);

    internal static bool HasOwnedRig(CameraStateManager cam) =>
        cam.cameraPivot != null && cam.transform.parent == cam.cameraPivot && cam.cameraPivot.parent == View._pivotParent;

    internal static bool Available(CameraStateManager cam) => cam != null && Plugin.EnableHudView.Value
        && cam.mainCamera != null && cam.cameraPivot != null && LivingAircraft(cam) != null;

    private static bool LookInputAllowed() =>
        GameManager.playerInput != null && GameManager.flightControlsEnabled
        && !PlayerZoom.UiOwnsInput(requireLockedCursor: false);

    internal static bool IsManualLookActive(CameraStateManager cam) => Showing(cam)
        && ChaseFreeLook.ReadBinding(View._freeLook, Plugin.HudViewFreeLook.Value && LookInputAllowed());

    private static Aircraft LivingAircraft(CameraStateManager cam)
    {
        var aircraft = cam.followingUnit as Aircraft;
        return aircraft != null && GameManager.IsLocalAircraft(aircraft)
            && !aircraft.disabled && !aircraft.HasEjected() && aircraft.cockpit != null
            && aircraft.pilots != null && aircraft.pilots.Length > 0
            && aircraft.pilots[0] != null && !aircraft.pilots[0].dead
            && (GameManager.gameState == GameState.SinglePlayer || GameManager.gameState == GameState.Multiplayer)
            ? aircraft : null;
    }

    internal static void Poll() => CameraHookGuard.Run("HUD view input", PollInput);

    private static void PollInput()
    {
        HudViewVisibility.RestoreInterruptedRender();
        CameraStateManager cam = SceneSingleton<CameraStateManager>.i;
        if (IsCurrent(cam) && !Showing(cam))
        {
            TryTransition(cam, HudViewTransition.Lifecycle);
        }

        var player = GameManager.playerInput;
        int action = Plugin.HudViewActionId;
        if (player == null || action < 0) return;
        string modalReason = PlayerZoom.FlightModalBlockReason();
        bool uiWasOpen = _uiWasOpen;
        _uiWasOpen = modalReason != null;
        if (!player.GetButtonDown(action)) return;

        string blocked = HudViewCycle.DedicatedPressBlockReason(GameManager.flightControlsEnabled,
            modalReason, uiWasOpen, PlayerZoom.IsMousePressOverUi(player, action));
        if (blocked == null)
        {
            if (!Plugin.EnableHudView.Value) blocked = "EnableHudView is off";
            else if (cam == null) blocked = "no camera manager";
            else if (TryTransition(cam, HudViewTransition.Key)) return;
            else if (cam.currentState != cam.cockpitState && cam.currentState != cam.chaseState)
                blocked = $"current camera is {cam.currentState?.GetType().Name ?? "unset"}";
            else if (cam.mainCamera == null || cam.cameraPivot == null) blocked = "flight camera rig is unavailable";
            else blocked = "no living local aircraft in flight";
        }
        Plugin.Logger.LogInfo($"HUD view key rejected (Rewired action {action}): {blocked}.");
    }

    private static bool TryNativeExit(CameraStateManager cam)
    {
        var player = GameManager.playerInput;
        var picker = SceneSingleton<CameraControlUI>.i;
        return player != null && GameManager.flightControlsEnabled && (picker == null || !picker.isOpen)
            && player.GetButtonTimedPressUp("Switch View", 0f, PlayerSettings.clickDelay)
            && TryTransition(cam, HudViewTransition.NativeCycle);
    }

    internal static HudViewCycleStep CycleStep(CameraStateManager cam, HudViewTransition source) =>
        HudViewCycle.Transition(cam.currentState == cam.cockpitState, cam.currentState == cam.chaseState,
            IsCurrent(cam), Plugin.HudViewInViewCycle.Value, Available(cam), source, Plugin.HudViewPositionInCycle.Value,
            GameManager.gameState != GameState.Editor && cam.followingUnit != null && cam.TVState != null);

    internal static bool TryTransition(CameraStateManager cam, HudViewTransition source)
    {
        if (source != HudViewTransition.Lifecycle && SwitchedByInputThisFrame(cam)) return true;
        var previousState = cam.currentState;
        var next = CycleStep(cam, source);
        if (next == HudViewCycleStep.ExistingRoute) return false;
        if (source != HudViewTransition.Lifecycle) InputCycle.Mark(cam, Time.frameCount);
        if (next == HudViewCycleStep.Hud)
        {
            View._previous = previousState == cam.cockpitState ? HudViewReturn.Cockpit : HudViewReturn.Chase;
            View._exitSource = HudViewTransition.Lifecycle;
            cam.SwitchState(View);
            if (!Showing(cam)) return true;

            // Activate after onSwitchCamera so UI Plus sees an active canvas in
            // its LateUpdate. Log after both mods have run their visibility work.
            SyncHud();
            View._pendingEntryLog = $"HUD view enter ({PathName(source)}) from {previousState?.GetType().Name}";
            return true;
        }

        View._exitSource = source;
        CameraBaseState destination = next == HudViewCycleStep.Cockpit ? cam.cockpitState
            : next == HudViewCycleStep.Chase ? cam.chaseState
            : next == HudViewCycleStep.Cinematic ? cam.TVState : View.ReturnDestination(cam);
        cam.SwitchState(destination);
        return true;
    }

    private CameraBaseState ReturnDestination(CameraStateManager cam)
    {
        Aircraft local = LivingAircraft(cam);
        switch (HudViewPlacement.ReturnView(_previous, local != null && local == _aircraft))
        {
            case HudViewReturn.Cockpit: return cam.cockpitState;
            case HudViewReturn.Chase: return cam.chaseState;
            default:
                return local != null ? (CameraBaseState)cam.orbitState : cam.freeState;
        }
    }

    internal static void Dispose()
    {
        var cam = SceneSingleton<CameraStateManager>.i;
        if (IsCurrent(cam)) TryTransition(cam, HudViewTransition.Lifecycle);
        else View.LeaveState(View._manager);
    }

    internal static void SceneUnloaded(Scene scene)
    {
        var cam = View._manager;
        if (cam == null || cam.gameObject.scene == scene)
        {
            View.LeaveState(cam);
            _uiWasOpen = false;
        }
    }

    public override void EnterState(CameraStateManager cam)
    {
        try { EnterHudView(cam); }
        catch (Exception ex)
        {
            CameraHookGuard.Report("enter HUD view", ex);
            if (IsCurrent(cam)) CameraRigRecovery.NoteUpdateFault(cam, "HUD view failed to enter");
        }
    }

    private void EnterHudView(CameraStateManager cam)
    {
        _manager = cam;
        _aircraft = LivingAircraft(cam);
        if (_aircraft == null)
        {
            cam.SwitchState(cam.freeState);
            return;
        }

        _anchor = Anchors.GetValue(_aircraft, FindNose);
        HudViewVisibility.BeginViewDiagnostics();
        // Native pilot input and blackout presentation read the mode enum. The
        // real cockpit state stays inactive, so it never enables its own model.
        CameraStateManager.cameraMode = CameraMode.cockpit;
        _pivotParent = _aircraft.transform;
        cam.cameraPivot.SetParent(_pivotParent, false);
        cam.transform.SetParent(cam.cameraPivot, false);
        cam.cameraPivot.localScale = CameraSeparationMath.InverseScale(_pivotParent.lossyScale);
        cam.transform.localScale = CameraSeparationMath.InverseScale(cam.cameraPivot.lossyScale);
        cam.transform.localPosition = Vector3.zero;
        cam.transform.localRotation = Quaternion.identity;
        _freeLook.Enter(Time.frameCount,
            Plugin.HudViewFreeLook.Value && Plugin.HudViewFreeLookOnEntry.Value, Plugin.ToggleFreeLook.Value);
        HudViewPauelVirtualJoystick.Initialize();
        _look.Reset();
        SetPose(cam);
        float fov = CameraPoseMath.Safe(PlayerSettings.defaultFoV, 60f);
        cam.SetDesiredFoV(fov, fov);
        _aircraft.onEject += AircraftEjected;
        _aircraft.onDisableUnit += AircraftDisabled;
        FlightHud hud = SceneSingleton<FlightHud>.i;
        if (hud != null) hud.SetAircraft(_aircraft);
        SyncHud();
    }

    public override void UpdateState(CameraStateManager cam)
    {
        try { UpdateHudView(cam); }
        catch (Exception ex)
        {
            CameraHookGuard.Report("update HUD view", ex);
            if (IsCurrent(cam)) CameraRigRecovery.NoteUpdateFault(cam, "HUD view update failed");
        }
    }

    private void UpdateHudView(CameraStateManager cam)
    {
        if (!Showing(cam))
        {
            TryTransition(cam, HudViewTransition.Lifecycle);
            return;
        }
        if (TryNativeExit(cam)) return;

        SetPose(cam);
        UpdateLook(cam);
        cam.mainCamera.fieldOfView = Mathf.Lerp(cam.mainCamera.fieldOfView, cam.desiredFOV, 0.2f);
        SyncHud();
    }

    public override void FixedUpdateState(CameraStateManager cam)
    {
        try
        {
            if (_aircraft == null || _aircraft.rb == null) return;
            Vector3 velocity = _aircraft.rb.GetPointVelocity(cam.transform.position) * Time.timeScale;
            cam.cameraVelocity = CameraPoseMath.Finite(velocity) ? velocity : Vector3.zero;
        }
        catch (Exception ex) { CameraHookGuard.Report("HUD view fixed update", ex); }
    }

    public override void LeaveState(CameraStateManager cam)
    {
        CameraHookGuard.Run("restore HUD view render", HudViewVisibility.RestoreInterruptedRender);
        if (ReferenceEquals(_manager, null)) return;

        CameraHookGuard.Run("log pending HUD view entry", () => LogPendingEntry(cam));
        Aircraft aircraft = _aircraft;
        Transform pivotParent = _pivotParent;
        HudViewReturn previous = _previous;
        _manager = null;
        _aircraft = null;
        _pivotParent = null;
        _anchor = null;
        _previous = HudViewReturn.Default;
        if (!ReferenceEquals(aircraft, null))
        {
            aircraft.onEject -= AircraftEjected;
            aircraft.onDisableUnit -= AircraftDisabled;
        }

        CameraHookGuard.Run("log HUD view exit", () =>
            Plugin.Logger.LogInfo($"HUD view exit ({PathName(_exitSource)}) from HUD view, previous flight view {previous}: {CanvasStatus(cam)}"));
        _pendingEntryLog = null;
        _freeLook.Reset(Time.frameCount);
        _look.Reset();
        if (cam == null) return;

        // Drop both links before the airframe can be destroyed. Leave another
        // state's parent alone if the game already moved the rig.
        if (CameraStateManager.cameraMode == CameraMode.cockpit) CameraStateManager.cameraMode = CameraMode.free;
        CameraHookGuard.Run("detach HUD view rig", () =>
        {
            if (cam.cameraPivot == null) return;
            if (cam.transform.parent == cam.cameraPivot)
            {
                cam.transform.SetParent(null, true);
                cam.transform.localScale = Vector3.one;
            }
            if (cam.cameraPivot.parent == pivotParent)
            {
                cam.cameraPivot.SetParent(null, true);
                cam.cameraPivot.localScale = Vector3.one;
            }
        });
        CameraHookGuard.Run("restore HUD view FOV", () =>
        {
            if (cam.mainCamera == null) return;
            float fov = CameraPoseMath.Safe(PlayerSettings.defaultExternalFoV, 60f);
            cam.SetDesiredFoV(fov, fov);
        });
        CameraHookGuard.Run("restore flight HUD visibility", () => SetHudVisible(false));
    }

    private static void AircraftEjected() => CameraHookGuard.Run("leave HUD view on ejection", ExitLostAircraft);

    private static void AircraftDisabled(Unit unit) =>
        CameraHookGuard.Run("leave HUD view on unit disable", ExitLostAircraft);

    private static void ExitLostAircraft()
    {
        var cam = View._manager;
        if (!IsCurrent(cam)) return;
        // OnDestroy can notify before setting disabled. Don't return to a
        // cockpit or chase state on the airframe that is being removed.
        View._exitSource = HudViewTransition.Lifecycle;
        cam.SwitchState(cam.freeState);
    }

    private void SetPose(CameraStateManager cam)
    {
        Vector3 position = LocalNose();
        if (!CameraPoseMath.Finite(position) || !CameraPoseMath.ValidRotation(_anchor.Rotation))
            throw new InvalidOperationException("HUD view nose pose is invalid.");
        cam.cameraPivot.localPosition = position;
        cam.cameraPivot.localRotation = _anchor.Rotation;
    }

    private Vector3 LocalNose()
    {
        float offset = Mathf.Clamp(CameraPoseMath.Safe(Plugin.HudViewForwardOffset.Value, 0.25f), 0f, 5f);
        return _anchor.Position + _anchor.Rotation * Vector3.forward * offset;
    }

    internal static Vector3 ExpectedNose() => View._pivotParent.TransformPoint(View.LocalNose());

    private void UpdateLook(CameraStateManager cam)
    {
        bool allowed = LookInputAllowed();
        bool manualEnabled = Plugin.HudViewFreeLook.Value;
        bool active = ChaseFreeLook.ReadBinding(_freeLook, allowed && manualEnabled);
        var player = GameManager.playerInput;
        if (!manualEnabled || (allowed && player.GetButtonDown("Center")))
            _look.ResetManual();

        var axes = Vector2.zero;
        if (active)
        {
            float deadzone = player.controllers.GetLastActiveController()?.type == Rewired.ControllerType.Joystick
                ? Plugin.CenteringDeadzone.Value : 0.0001f;
            float pan = CameraPoseMath.Safe(player.GetAxis("Pan View"));
            float tilt = CameraPoseMath.Safe(player.GetAxis("Tilt View"));
            axes = new Vector2(Mathf.Abs(pan) >= deadzone ? pan : 0f,
                Mathf.Abs(tilt) >= deadzone ? tilt : 0f);
            if (PlayerSettings.viewInvertPitch) axes.y = -axes.y;
        }

        float dt = CameraPoseMath.Safe(Time.unscaledDeltaTime);
        float speed = PlayerZoom.ScaleLook(120f * PlayerSettings.viewSensitivity * Plugin.FreeLookSensitivity.Value);
        float blend = Mathf.Min(5f * dt / Mathf.Max(PlayerSettings.viewSmoothing, 0.01f), 1f);
        Vector2 head = allowed ? ChaseHeadTracking.Read(cam, hudView: true) : Vector2.zero;
        Vector2 angles = _look.Advance(axes * (speed * dt), axes != Vector2.zero, head, allowed,
            Plugin.HudViewCentering.Value ? Plugin.CenteringForce.Value : 0f,
            Plugin.CenteringDelay.Value, dt, blend);
        cam.transform.localRotation = Quaternion.Euler(angles.y, angles.x, 0f);
    }

    internal static void SyncIfCurrent(CameraStateManager cam)
    {
        if (Showing(cam)) SyncHud();
    }

    internal static void ReconcileAfterUi()
    {
        var cam = SceneSingleton<CameraStateManager>.i;
        if (!Showing(cam)) return;
        SyncHud();
        View.LogPendingEntry(cam);
    }

    private void LogPendingEntry(CameraStateManager cam)
    {
        if (_pendingEntryLog == null) return;
        Plugin.Logger.LogInfo($"{_pendingEntryLog}: {CanvasStatus(cam)}; {HudViewLookDiagnostics.Describe(cam)}");
        _pendingEntryLog = null;
    }

    private static void SyncHud()
    {
        Canvas canvas = GetFlightCanvas();
        if (canvas == null) return;
        bool mapOpen = DynamicMap.mapMaximized;
        bool gameMenuOpen = PlayerZoom.GameMenuBlockReason() != null;
        bool? active = HudViewCycle.FlightHudActivation(mapOpen, gameMenuOpen, canvas.gameObject.activeSelf);
        if (active.HasValue) FlightHud.EnableCanvas(active.Value);
    }

    private static Canvas GetFlightCanvas()
    {
        var hud = SceneSingleton<FlightHud>.i;
        return hud != null ? FlightCanvas?.GetValue(hud) as Canvas : null;
    }

    private static void SetHudVisible(bool visible)
    {
        Canvas canvas = GetFlightCanvas();
        if (canvas == null) return;
        if (canvas.gameObject.activeSelf != visible) FlightHud.EnableCanvas(visible);
    }

    private static string CanvasStatus(CameraStateManager cam)
    {
        Canvas canvas = GetFlightCanvas();
        if (canvas == null) return "FlightHud canvas missing";
        return $"FlightHud activeSelf={canvas.gameObject.activeSelf}, activeInHierarchy={canvas.gameObject.activeInHierarchy}, "
            + $"enabled={canvas.enabled}, map={DynamicMap.mapMaximized}, "
            + $"menu={PlayerZoom.GameMenuBlockReason() ?? "none"}, HudViewShowing={Showing(cam)}";
    }

    private static string PathName(HudViewTransition source) => source switch
    {
        HudViewTransition.Key => "key",
        HudViewTransition.NativeCycle => "native cycle",
        HudViewTransition.ViewToggle => "toggle",
        _ => "game/lifecycle"
    };

    private static NoseAnchor FindNose(Aircraft aircraft)
    {
        Transform root = aircraft.transform;
        Vector3 seat = aircraft.cockpitViewPoint != null
            ? root.InverseTransformPoint(aircraft.cockpitViewPoint.position) : Vector3.zero;
        // The game aligns the seat viewpoint to the cockpit transform on entry.
        Vector3 sight = root.InverseTransformDirection(aircraft.cockpit.transform.forward).normalized;
        if (!CameraPoseMath.Finite(seat)) seat = Vector3.zero;
        if (!CameraPoseMath.Finite(sight) || sight.sqrMagnitude < 0.0001f) sight = Vector3.forward;
        float extent = float.NegativeInfinity;
        var exterior = Exterior?.GetValue(aircraft) as Renderer[];
        if (exterior != null)
        {
            foreach (Renderer renderer in exterior)
            {
                if (!(renderer is MeshRenderer) || !renderer.transform.IsChildOf(root)
                    || renderer.GetComponentInParent<LandingGear>() != null
                    || renderer.GetComponentInParent<RotorShaft>() != null
                    || renderer.GetComponentInParent<Weapon>() != null
                    || renderer.GetComponentInParent<TailHook>() != null)
                    continue;
                UnitPart part = renderer.GetComponentInParent<UnitPart>();
                if (part != null && part.IsDetached()) continue;

                Matrix4x4 toAircraft = root.worldToLocalMatrix * renderer.localToWorldMatrix;
                Bounds bounds = renderer.localBounds;
                float projected = HudViewPlacement.ForwardExtent(sight,
                    toAircraft.MultiplyPoint3x4(bounds.center) - seat,
                    toAircraft.MultiplyVector(Vector3.right * bounds.extents.x),
                    toAircraft.MultiplyVector(Vector3.up * bounds.extents.y),
                    toAircraft.MultiplyVector(Vector3.forward * bounds.extents.z));
                if (CameraPoseMath.Finite(projected)) extent = Mathf.Max(extent, projected);
            }
        }

        return new NoseAnchor
        {
            Position = seat + sight * HudViewPlacement.NoseDistance(extent, aircraft.maxRadius),
            Rotation = CameraPoseMath.LookRotationOr(sight, Vector3.up, Quaternion.identity)
        };
    }
}
