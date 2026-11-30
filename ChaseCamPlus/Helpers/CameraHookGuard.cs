using System;
using System.Collections.Generic;

namespace ArcadeCam.Helpers;

internal static class CameraHookGuard
{
    private static readonly HashSet<string> Reported = new();

    // Most hooks run every frame. Log the first failure with its stack, then
    // let the native camera keep running while this hook skips the failed work.
    internal static void Report(string hook, Exception exception)
    {
        if (Reported.Add(hook))
            Plugin.Logger?.LogWarning($"ArcadeCam camera hook failed ({hook}): {exception}");
    }

    internal static void Run(string hook, Action action)
    {
        try { action(); }
        catch (Exception ex) { Report(hook, ex); }
    }
}
