namespace ArcadeCam.Helpers;

/// <summary>
/// Cycles the player views, with an optional stop at HUD view.
///
/// From any *other* camera — orbit, TV, free, relative — it returns to the cockpit rather than doing
/// nothing. A key you press mid-fight should never be inert, and "put me back at the controls" is
/// the most useful single meaning it can have.
/// </summary>
public static class CameraToggle
{
    public static void Poll()
    {
        if (Plugin.ToggleActionId < 0)
            return;

        var player = GameManager.playerInput;
        if (player == null || !player.GetButtonDown(Plugin.ToggleActionId))
            return;

        CameraStateManager cam = SceneSingleton<CameraStateManager>.i;
        // With both bindings on the same button, the native action owns the press
        // and release. Otherwise a single tap would advance the cycle twice.
        if (cam != null && HudViewCycle.NativeOwnsSharedPress(
            cam.currentState == cam.cockpitState || cam.currentState == cam.chaseState || HudViewState.IsCurrent(cam),
            Plugin.HudViewInViewCycle.Value, HudViewState.Available(cam), player.GetButtonDown("Switch View")))
            return;

        Toggle(cam);
    }

    private static void Toggle(CameraStateManager cam)
    {
        // The game's own "is the player actually flying" flag, checked by both the cockpit and chase
        // states before they read any input. Deferring to it means menus, the map, the radial menu
        // and the pause screen suppress this key without us enumerating them.
        if (!GameManager.flightControlsEnabled)
            return;

        if (cam == null)
            return;

        // Hold-L camera picker is up: the player is already choosing a view deliberately, and the
        // chase state suppresses its own numpad shortcuts under the same condition.
        CameraControlUI picker = SceneSingleton<CameraControlUI>.i;
        if (picker != null && picker.isOpen)
            return;

        if ((cam.currentState == cam.cockpitState || cam.currentState == cam.chaseState || HudViewState.IsCurrent(cam))
            && !PlayerZoom.FlightModalOpen() && HudViewState.TryTransition(cam, HudViewTransition.ViewToggle))
            return;

        if (cam.currentState == cam.cockpitState)
        {
            // CameraChaseState.EnterState diverts to the orbit camera when it is not following an
            // aircraft, so without this guard the key would silently land somewhere unasked for.
            if (cam.followingUnit is Aircraft)
                cam.SwitchState(cam.chaseState);

            return;
        }

        // CameraCockpitState.EnterState reads followingUnit as an Aircraft and immediately takes
        // pilots[0], so anything else throws; and it bails straight back out to the free camera if
        // that pilot is dead. Check both rather than switching into a state that cannot hold.
        if (cam.followingUnit is Aircraft aircraft
            && aircraft.pilots != null
            && aircraft.pilots.Length > 0
            && aircraft.pilots[0] != null
            && !aircraft.pilots[0].dead)
        {
            cam.SwitchState(cam.cockpitState);
        }
    }
}
