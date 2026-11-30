using UnityEngine;

namespace ArcadeCam.Helpers;

// CameraStateManager runs at order 2. Finish after it, CombatHUD and other camera/HUD LateUpdates.
// The HUD itself is UI Plus's now (its updater runs right after this one, at 10001).
[DefaultExecutionOrder(10000)]
internal sealed class ChaseHudUpdater : MonoBehaviour
{
    private void LateUpdate()
    {
        if (!Plugin.IsActive) return;
        CameraStateManager cam = SceneSingleton<CameraStateManager>.i;
        try { WeaponCamera.Prepare(cam); }
        catch (System.Exception ex) { CameraHookGuard.Report("prepare weapon camera", ex); }
        try { WeaponCameraAudio.Tick(cam); }
        catch (System.Exception ex) { CameraHookGuard.Report("update weapon camera audio", ex); }
    }

    private void OnDestroy() => KillCam.Dispose();
}
