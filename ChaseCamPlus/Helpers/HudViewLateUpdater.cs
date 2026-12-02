using UnityEngine;

namespace ArcadeCam.Helpers;

// UI Plus updates at 10001. Reconcile GameObject activation after that pass,
// while leaving its draw-only Canvas.enabled override intact.
[DefaultExecutionOrder(10002)]
internal sealed class HudViewLateUpdater : MonoBehaviour
{
    private void LateUpdate()
    {
        CameraHookGuard.Run("reconcile HUD view after UI", HudViewState.ReconcileAfterUi);
        ChaseDiagnostics.EndLateUpdate();
    }
}
