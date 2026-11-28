using System;
using UnityEngine;

namespace ArcadeCam.Helpers;

internal static class ChaseHeadTracking
{
    internal static Vector2 Read(CameraStateManager cam, bool hudView = false)
    {
        if (!(hudView ? Plugin.HudViewHeadTracking.Value : Plugin.HeadTrackChase.Value) || !PlayerSettings.useTrackIR
            || !(cam.followingUnit is Aircraft aircraft) || !GameManager.IsLocalAircraft(aircraft)
            || aircraft.disabled || aircraft.HasEjected())
            return Vector2.zero;

        try
        {
            // The game's manager returns the base pose when no tracker is selected.
            // A neutral base makes loss of tracking return to zero head offset.
            Quaternion orientation = HeadTrackerManager.GetOffset(Vector3.zero, Quaternion.identity).Item2;
            return FreeLookAngles.HeadOffset(orientation * Vector3.forward,
                Plugin.HeadTrackChaseScale.Value, Plugin.HeadTrackChaseInvertPitch.Value, wrapYaw: !hudView);
        }
        catch (NullReferenceException)
        {
            // The native TrackIR reader logs a failed poll and clears its client,
            // then can dereference it once before future polls return the base pose.
            return Vector2.zero;
        }
    }
}
