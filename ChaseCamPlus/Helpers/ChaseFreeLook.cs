using UnityEngine;

namespace ArcadeCam.Helpers;

internal static class ChaseFreeLook
{
    private static readonly FreeLookInputState State = new FreeLookInputState();

    internal static void Reset() => State.Reset(Time.frameCount);

    internal static void EnterChase()
    {
        State.Enter(Time.frameCount,
            Plugin.FreeLookOnChaseEntry.Value && !WtMouseAimCompatibility.OwnsChase(), Plugin.ToggleFreeLook.Value);
    }

    internal static void Poll() => IsActive();

    internal static bool IsActive()
    {
        CameraStateManager cam = SceneSingleton<CameraStateManager>.i;
        bool allowed = ChaseInput.IsAllowed(cam);
        bool allowEntryActivation = !State.WaitingForEntryActivation || !allowed || !WtMouseAimCompatibility.OwnsChase(cam);
        return ReadBinding(State, allowed, allowEntryActivation);
    }

    internal static bool ReadBinding(FreeLookInputState state, bool allowed, bool allowEntryActivation = true)
    {
        var player = GameManager.playerInput;
        // UI input is suspended, while the chosen toggle state survives until
        // flight resumes. Read the physical button even in menus to discard a
        // press held across closing. Entering/leaving chase still resets State.
        return state.Read(
            player != null && Plugin.FreeLookActionId >= 0 && player.GetButton(Plugin.FreeLookActionId),
            player != null && Plugin.FreeLookActionId >= 0 && player.GetButtonDown(Plugin.FreeLookActionId),
            Plugin.ToggleFreeLook.Value,
            allowed,
            Time.frameCount, allowEntryActivation);
    }
}
