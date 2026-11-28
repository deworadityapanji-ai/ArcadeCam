#nullable enable

namespace ArcadeCam.Helpers;

internal enum HudViewCycleStep { ExistingRoute, Hud, Chase, Cockpit, Remembered }
internal enum HudViewTransition { Key, NativeCycle, ViewToggle, Lifecycle }

internal static class HudViewCycle
{
    internal static bool RouteNativeCockpitRequest(bool insideCockpitUpdate, bool inCockpit,
        bool requestedOrbit, bool includeHud, bool available) =>
        insideCockpitUpdate && inCockpit && requestedOrbit && includeHud && available;

    internal static HudViewCycleStep Next(bool inCockpit, bool inHud, bool includeHud,
        bool available, bool nativeSwitch)
    {
        if (!available) return HudViewCycleStep.ExistingRoute;
        if (inCockpit && includeHud) return HudViewCycleStep.Hud;
        // Native short presses can leave HUD view even if it was entered by its own binding.
        if (inHud && (includeHud || nativeSwitch)) return HudViewCycleStep.Chase;
        return HudViewCycleStep.ExistingRoute;
    }

    internal static HudViewCycleStep Transition(bool inCockpit, bool inChase, bool inHud,
        bool includeHud, bool available, HudViewTransition source)
    {
        if (source == HudViewTransition.Key || source == HudViewTransition.Lifecycle)
        {
            if (inHud) return HudViewCycleStep.Remembered;
            return source == HudViewTransition.Key && available && (inCockpit || inChase)
                ? HudViewCycleStep.Hud : HudViewCycleStep.ExistingRoute;
        }
        if (inHud && source == HudViewTransition.ViewToggle && !includeHud && available)
            return HudViewCycleStep.Cockpit;
        return Next(inCockpit, inHud, includeHud, available, source == HudViewTransition.NativeCycle);
    }

    internal static string? DedicatedPressBlockReason(bool flightControls, string? modalReason, bool modalWasOpen,
        bool mousePressOverUi)
    {
        if (modalReason != null) return modalReason;
        if (!flightControls) return "flight controls are disabled";
        if (modalWasOpen) return "a modal closed this frame";
        if (mousePressOverUi) return "mouse is over UI";
        return null;
    }

    internal static bool? FlightHudActivation(bool mapOpen, bool gameMenuOpen, bool wasActive)
    {
        bool wanted = !mapOpen && !gameMenuOpen;
        return wanted != wasActive ? (bool?)wanted : null;
    }
}
