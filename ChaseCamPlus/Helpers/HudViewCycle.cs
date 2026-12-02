#nullable enable

namespace ArcadeCam.Helpers;

internal enum HudViewCycleStep { ExistingRoute, Hud, Chase, Cockpit, Remembered, Cinematic }
internal enum HudViewTransition { Key, NativeCycle, ViewToggle, Lifecycle }
public enum HudViewCyclePosition { AfterCockpit, AfterChase }

internal static class HudViewCycle
{
    internal static bool RouteNativeRequest(bool insideStateUpdate, bool sameState,
        bool requestedNextState, HudViewCycleStep step) =>
        insideStateUpdate && sameState && requestedNextState && step != HudViewCycleStep.ExistingRoute;

    internal static bool NativeOwnsSharedPress(bool flightView, bool includeHud, bool available, bool nativeDown) =>
        flightView && includeHud && available && nativeDown;

    internal static HudViewCycleStep Transition(bool inCockpit, bool inChase, bool inHud,
        bool includeHud, bool available, HudViewTransition source, HudViewCyclePosition position, bool canUseTv = true)
    {
        if (source == HudViewTransition.Key || source == HudViewTransition.Lifecycle)
        {
            if (inHud) return HudViewCycleStep.Remembered;
            return source == HudViewTransition.Key && available && (inCockpit || inChase)
                ? HudViewCycleStep.Hud : HudViewCycleStep.ExistingRoute;
        }
        if (inHud && !available) return HudViewCycleStep.Remembered;
        if (!available) return HudViewCycleStep.ExistingRoute;

        bool afterChase = position == HudViewCyclePosition.AfterChase;
        if (inHud && includeHud && afterChase && source == HudViewTransition.NativeCycle)
            return canUseTv ? HudViewCycleStep.Cinematic : HudViewCycleStep.Cockpit;
        if (inHud)
            return (includeHud ? afterChase : source == HudViewTransition.ViewToggle)
                ? HudViewCycleStep.Cockpit : HudViewCycleStep.Chase;
        if (!includeHud) return HudViewCycleStep.ExistingRoute;
        if (inCockpit) return afterChase ? HudViewCycleStep.Chase : HudViewCycleStep.Hud;
        return inChase && afterChase ? HudViewCycleStep.Hud : HudViewCycleStep.ExistingRoute;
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
