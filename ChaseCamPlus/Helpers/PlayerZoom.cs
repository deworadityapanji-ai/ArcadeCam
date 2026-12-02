using NuclearOption.MissionEditorScripts;
using NuclearOption.UI;
using Rewired;
using UnityEngine;
using UnityEngine.EventSystems;

namespace ArcadeCam.Helpers;

internal static class PlayerZoom
{
    private static readonly ZoomInputState Input = new ZoomInputState();
    private static CameraStateManager _manager;
    private static CameraBaseState _view;
    private static Unit _unit;
    private static float _progress;
    internal static float Amount { get; private set; } = 1f;
    internal static float ScaleLook(float value) =>
        CameraPoseMath.ScaleLook(value, Plugin.ZoomSlowsLook.Value ? Amount : 1f);

    private static Camera _main, _cockpit;
    private static float _mainFov, _cockpitFov;
    private static readonly CameraFrameScope CameraUpdates = new();

    internal static int? BeginCameraUpdate(CameraStateManager cam)
    {
        if (!Plugin.IsActive || cam == null || cam != SceneSingleton<CameraStateManager>.i) return null;
        int frame = Time.frameCount;
        if (!CameraUpdates.Active(frame))
        {
            WeaponCamera.BeforeCameraUpdate(cam);
            Restore();
        }
        return CameraUpdates.Begin(frame);
    }

    internal static void EndCameraUpdate(CameraStateManager cam, int token)
    {
        if (CameraUpdates.End(token)) Apply(cam);
    }

    internal static float BaseFieldOfView(Camera camera) => camera == _main ? _mainFov : camera.fieldOfView;

    // Advance once after the native camera update so the HUD and render use the same amount.
    internal static void Tick(CameraStateManager cam)
    {
        var player = GameManager.playerInput;
        int action = Plugin.ZoomActionId;
        bool bound = player != null && action >= 0;
        bool changed = _manager != cam || (cam != null && (_view != cam.currentState || _unit != cam.followingUnit));
        _manager = cam;
        _view = cam != null ? cam.currentState : null;
        _unit = cam != null ? cam.followingUnit : null;
        bool allowed = bound && !changed && cam != null && cam.mainCamera != null
            && (_view == cam.chaseState || _view == cam.cockpitState || _view == cam.orbitState
                || HudViewState.IsCurrent(cam))
            && _unit is Aircraft aircraft && GameManager.IsLocalAircraft(aircraft)
            && !aircraft.disabled && !aircraft.HasEjected()
            && aircraft.pilots != null && aircraft.pilots.Length > 0
            && aircraft.pilots[0] != null && !aircraft.pilots[0].dead
            && GameManager.gameState != GameState.Menu && GameManager.gameState != GameState.Editor
            && GameManager.flightControlsEnabled
            && !WeaponCamera.IsDisplaying && !KillCam.Active;
        bool uiOpen = UiOwnsInput();
        bool pressed = bound && player.GetButtonDown(action);
        bool mouseOverUi = allowed && !uiOpen && pressed && IsMousePressOverUi(player, action);
        bool zoom = Input.Read(allowed, bound && player.GetButton(action), pressed,
            Plugin.ZoomModeSetting.Value, uiOpen, mouseOverUi);
        float target = zoom ? 1f : 0f;
        float seconds = CameraPoseMath.Safe(Plugin.ZoomTime.Value);
        _progress = seconds <= 0f ? target
            : Mathf.MoveTowards(CameraPoseMath.Safe(_progress), target, CameraPoseMath.Safe(Time.unscaledDeltaTime) / seconds);
        Amount = Mathf.SmoothStep(1f, Mathf.Clamp(CameraPoseMath.Safe(Plugin.ZoomFactor.Value, 1f), 1f, 6f), _progress);
        if (!CameraUpdates.Active(Time.frameCount))
        {
            Restore();
            Apply(cam);
        }
    }

    internal static bool UiOwnsInput(bool requireLockedCursor = true)
        => FlightModalOpen() || CursorManager.GetFlags() != CursorFlags.None
            || Cursor.visible || (requireLockedCursor && Cursor.lockState != CursorLockMode.Locked);

    internal static bool FlightModalOpen() => FlightModalBlockReason() != null;

    internal static string GameMenuBlockReason()
    {
        // Pause, settings and the leaderboard can leave the mission and aircraft active.
        if (GameplayUI.GameIsPaused) return "game is paused";
        if (LeaderboardMenu.IsOpen()) return "leaderboard, join or settings panel is open";
        if (CursorManager.GetFlag(CursorFlags.GameMenu)) return "game menu owns input";
        return null;
    }

    internal static string FlightModalBlockReason()
    {
        string menu = GameMenuBlockReason();
        if (menu != null) return menu;
        if (DynamicMap.mapMaximized || CursorManager.GetFlag(CursorFlags.Map)) return "full map is open";
        if (CursorManager.GetFlag(CursorFlags.Chat | CursorFlags.Dialogue)) return "chat or dialogue is open";
        if (InputFieldChecker.InsideInputField) return "text input is focused";
        if (SceneSingleton<RadialMenuMain>.i != null && RadialMenuMain.IsInUse()) return "radial menu is open";
        var picker = SceneSingleton<CameraControlUI>.i;
        if (picker != null && picker.isOpen) return "camera picker is open";
        if (CursorManager.GetFlag(CursorFlags.SelectionMenu | CursorFlags.Loading))
            return "selection menu or loading screen is open";
        // Chat also reserves input until the game restores the keyboard and mouse maps.
        if (!GameplayUI.AllowPauseKeybind) return "game has reserved pause input";
        return null;
    }

    internal static bool IsMousePressOverUi(Player player, int action)
    {
        var events = EventSystem.current;
        if (events == null || !events.IsPointerOverGameObject()) return false;

        // Check which binding drove this action. The last active device may have
        // only moved the cursor while a keyboard or controller button was pressed.
        var sources = player.GetCurrentInputSources(action);
        if (sources == null || sources.Count == 0) return false;
        foreach (var source in sources)
        {
            if (source.controllerType != ControllerType.Mouse
                || source.actionElementMap.elementType != ControllerElementType.Button)
                return false;
        }
        return true;
    }

    // Leave the divided FOV on the cameras for both screen projection and rendering.
    // The next native camera update restores these exact base values first.
    private static void Apply(CameraStateManager cam)
    {
        if (!Plugin.IsActive || !CameraPoseMath.Finite(Amount) || Amount <= 1f || cam == null || cam != _manager) return;
        var camera = cam.mainCamera;
        if (camera == null || !CameraPoseMath.Finite(camera.fieldOfView)) return;
        _main = camera;
        _mainFov = camera.fieldOfView;
        _main.fieldOfView = _mainFov / Amount;
        if (cam.currentState != cam.cockpitState) return;
        var cockpit = cam.cockpitCamRender;
        if (cockpit != null && cockpit != _main && CameraPoseMath.Finite(cockpit.fieldOfView))
        {
            _cockpit = cockpit;
            _cockpitFov = cockpit.fieldOfView;
            cockpit.fieldOfView = _cockpitFov / Amount;
        }
    }

    private static void Restore()
    {
        var cockpit = _cockpit;
        var main = _main;
        _cockpit = _main = null;
        try
        {
            if (cockpit != null && cockpit != main) cockpit.fieldOfView = _cockpitFov;
        }
        finally
        {
            if (main != null) main.fieldOfView = _mainFov;
        }
    }

    internal static void Dispose()
    {
        _progress = 0f;
        Amount = 1f;
        _manager = null;
        _view = null;
        _unit = null;
        Input.Reset();
        CameraUpdates.Active(Time.frameCount); // Discard stale scopes, retain live native callers.
        Restore();
    }
}
