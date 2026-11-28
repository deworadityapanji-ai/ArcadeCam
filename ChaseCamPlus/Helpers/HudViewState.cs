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
    private CameraStateManager _manager;
    private Aircraft _aircraft;
    private NoseAnchor _anchor;
    private HudViewReturn _previous;
    private HudViewTransition _exitSource;
    private string _pendingEntryLog;
    private readonly FreeLookInputState _freeLook = new();
    private readonly HudViewLook _look = new();

    internal static bool IsCurrent(CameraStateManager cam) => cam != null && cam.currentState == View;
    internal static bool Showing(CameraStateManager cam) => Plugin.IsActive && IsCurrent(cam)
        && Plugin.EnableHudView.Value && View._manager == cam && View._aircraft != null
        && View._aircraft == LivingAircraft(cam);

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

    internal static void Poll()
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

    internal static bool TryTransition(CameraStateManager cam, HudViewTransition source)
    {
        var previousState = cam.currentState;
        var next = HudViewCycle.Transition(previousState == cam.cockpitState, previousState == cam.chaseState,
            IsCurrent(cam), Plugin.HudViewInViewCycle.Value, Available(cam), source);
        if (next == HudViewCycleStep.ExistingRoute) return false;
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
            : next == HudViewCycleStep.Chase ? cam.chaseState : View.ReturnDestination(cam);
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
        cam.cameraPivot.SetParent(_aircraft.transform, false);
        cam.transform.SetParent(cam.cameraPivot, false);
        cam.transform.localPosition = Vector3.zero;
        cam.transform.localRotation = Quaternion.identity;
        _freeLook.Enter(Time.frameCount,
            Plugin.HudViewFreeLook.Value && Plugin.HudViewFreeLookOnEntry.Value, Plugin.ToggleFreeLook.Value);
        HudViewPauelVirtualJoystick.Initialize();
        _look.Reset();
        SetPose(cam);
        cam.SetDesiredFoV(PlayerSettings.defaultFoV, PlayerSettings.defaultFoV);
        _aircraft.onEject += AircraftEjected;
        _aircraft.onDisableUnit += AircraftDisabled;
        FlightHud hud = SceneSingleton<FlightHud>.i;
        if (hud != null) hud.SetAircraft(_aircraft);
        SyncHud();
    }

    public override void UpdateState(CameraStateManager cam)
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
        if (_aircraft != null && _aircraft.rb != null)
            cam.cameraVelocity = _aircraft.rb.GetPointVelocity(cam.transform.position) * Time.timeScale;
    }

    public override void LeaveState(CameraStateManager cam)
    {
        HudViewVisibility.RestoreInterruptedRender();
        if (ReferenceEquals(_manager, null)) return;

        LogPendingEntry(cam);
        Plugin.Logger.LogInfo($"HUD view exit ({PathName(_exitSource)}) from HUD view, previous flight view {_previous}: {CanvasStatus(cam)}");
        if (!ReferenceEquals(_aircraft, null))
        {
            _aircraft.onEject -= AircraftEjected;
            _aircraft.onDisableUnit -= AircraftDisabled;
        }
        _manager = null;
        _aircraft = null;
        _anchor = null;
        _previous = HudViewReturn.Default;
        _freeLook.Reset(Time.frameCount);
        _look.Reset();
        if (cam == null) return;
        cam.transform.localRotation = Quaternion.identity;
        if (cam.cameraPivot != null) cam.cameraPivot.SetParent(null);
        if (cam.mainCamera != null)
            cam.SetDesiredFoV(PlayerSettings.defaultExternalFoV, PlayerSettings.defaultExternalFoV);
        SetHudVisible(false);
    }

    private static void AircraftEjected() => HudViewVisibility.RestoreInterruptedRender();

    private static void AircraftDisabled(Unit unit) => HudViewVisibility.RestoreInterruptedRender();

    private void SetPose(CameraStateManager cam)
    {
        cam.cameraPivot.localPosition = _anchor.Position
            + _anchor.Rotation * Vector3.forward * Plugin.HudViewForwardOffset.Value;
        cam.cameraPivot.localRotation = _anchor.Rotation;
    }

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
            float pan = player.GetAxis("Pan View");
            float tilt = player.GetAxis("Tilt View");
            axes = new Vector2(Mathf.Abs(pan) >= deadzone ? pan : 0f,
                Mathf.Abs(tilt) >= deadzone ? tilt : 0f);
            if (PlayerSettings.viewInvertPitch) axes.y = -axes.y;
        }

        float dt = Time.unscaledDeltaTime;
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
                extent = Mathf.Max(extent, HudViewPlacement.ForwardExtent(sight,
                    toAircraft.MultiplyPoint3x4(bounds.center) - seat,
                    toAircraft.MultiplyVector(Vector3.right * bounds.extents.x),
                    toAircraft.MultiplyVector(Vector3.up * bounds.extents.y),
                    toAircraft.MultiplyVector(Vector3.forward * bounds.extents.z)));
            }
        }

        return new NoseAnchor
        {
            Position = seat + sight * HudViewPlacement.NoseDistance(extent, aircraft.maxRadius),
            Rotation = Quaternion.LookRotation(sight, Vector3.up)
        };
    }
}
