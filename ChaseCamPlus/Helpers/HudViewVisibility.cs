using System.Collections.Generic;
using System.Runtime.CompilerServices;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace ArcadeCam.Helpers;

internal static class HudViewVisibility
{
    private readonly struct SavedRenderer
    {
        internal readonly Renderer Renderer;
        internal readonly ShadowCastingMode ShadowMode;
        internal readonly bool ChangedShadow;

        internal SavedRenderer(Renderer renderer, bool changedShadow)
        {
            Renderer = renderer;
            ShadowMode = renderer.shadowCastingMode;
            ChangedShadow = changedShadow;
        }
    }

    private static readonly ConditionalWeakTable<Aircraft, HudViewRendererCache> Caches = new();
    private static readonly List<SavedRenderer> Saved = new();
    private static readonly List<bool> HideScopes = new();
    private static readonly HashSet<string> BeganCameras = new();
    private static Camera _worldCamera;
    private static bool _diagnosticPending, _mainBegan, _mainRenderObserved, _opaqueSeen, _restoredBeforeOpaque;
    private static int _candidateCount, _maxHidden, _hiddenAtOpaque;
    internal static bool TrackingOpaqueDraw => _diagnosticPending && !_opaqueSeen;

    internal static void Initialize()
    {
        RenderPipelineManager.beginCameraRendering += BeginCamera;
        RenderPipelineManager.endFrameRendering += EndFrame;
        SceneManager.sceneUnloaded += SceneUnloaded;
    }

    internal static void BeginViewDiagnostics()
    {
        BeganCameras.Clear();
        _mainBegan = _mainRenderObserved = _opaqueSeen = _restoredBeforeOpaque = false;
        _candidateCount = _maxHidden = _hiddenAtOpaque = 0;
        _diagnosticPending = true;
    }

    private static void BeginCamera(ScriptableRenderContext context, Camera camera)
    {
        try { ObserveCamera(camera); }
        catch (System.Exception ex) { CameraHookGuard.Report("observe HUD view camera", ex); }
    }

    private static void ObserveCamera(Camera camera)
    {
        if (!_diagnosticPending || camera == null) return;
        var cam = SceneSingleton<CameraStateManager>.i;
        if (!HudViewState.Showing(cam)) return;

        Camera main = cam.mainCamera;
        bool isMain = camera == main;
        _mainBegan |= isMain;
        bool overlay = camera.TryGetComponent(out UniversalAdditionalCameraData data)
            && data.renderType == CameraRenderType.Overlay;
        bool stacked = overlay && main != null && main.TryGetComponent(out UniversalAdditionalCameraData mainData)
            && mainData.renderType == CameraRenderType.Base && mainData.cameraStack?.Contains(camera) == true;
        string role = isMain ? "main" : stacked ? "main stack" : "separate";
        BeganCameras.Add($"{camera.name} ({role}, overlay={overlay}, duringMain={_worldCamera == main && main != null})");
    }

    internal static bool BeginWorldRender(ref CameraData data, out Camera previousWorldCamera)
    {
        previousWorldCamera = _worldCamera;
        var cam = SceneSingleton<CameraStateManager>.i;
        bool hud = HudViewState.Showing(cam);
        bool isMain = hud && data.camera == cam.mainCamera;
        bool hide = hud && cam.mainCamera != null && !Plugin.HudViewShowAircraft.Value
            && (isMain || (data.renderType == CameraRenderType.Overlay && data.baseCamera == cam.mainCamera));
        if (_diagnosticPending && isMain) _mainRenderObserved = true;
        if (!hud && HideScopes.Count == 0) return false;

        // This inner URP method owns culling and drawing for one camera. A stack
        // overlay gets its own hide scope, while a nested foreign camera gets none.
        bool wasHidden = HideScopes.Count > 0 && HideScopes[HideScopes.Count - 1];
        if (_diagnosticPending && wasHidden && !hide && !_opaqueSeen
            && cam != null && previousWorldCamera == cam.mainCamera && Saved.Count > 0)
            _restoredBeforeOpaque = true;
        HideScopes.Add(hide);
        _worldCamera = data.camera;
        try { ChangeVisibility(wasHidden, hide, cam); }
        catch
        {
            EndWorldRender(previousWorldCamera);
            throw;
        }
        return true;
    }

    internal static void EndWorldRender(Camera previousWorldCamera)
    {
        int last = HideScopes.Count - 1;
        if (last < 0) return;
        bool wasHidden = HideScopes[last];
        HideScopes.RemoveAt(last);
        bool hide = last > 0 && HideScopes[last - 1];
        var cam = SceneSingleton<CameraStateManager>.i;
        _worldCamera = previousWorldCamera;
        ChangeVisibility(wasHidden, hide, cam);
    }

    internal static void ObserveOpaqueDraw(Camera camera)
    {
        if (!_diagnosticPending || _opaqueSeen) return;
        var cam = SceneSingleton<CameraStateManager>.i;
        if (!HudViewState.Showing(cam) || camera != cam.mainCamera) return;
        _opaqueSeen = true;
        _hiddenAtOpaque = Saved.Count;
    }

    private static void ChangeVisibility(bool wasHidden, bool hide, CameraStateManager cam)
    {
        if (wasHidden == hide) return;
        if (!hide) RestoreRenderers();
        else if (HudViewState.Showing(cam) && !Plugin.HudViewShowAircraft.Value)
            HideAttachedRenderers((Aircraft)cam.followingUnit, cam.cameraPivot);
    }

    private static void HideAttachedRenderers(Aircraft aircraft, Transform cameraPivot)
    {
        var cache = Caches.GetValue(aircraft, owner => new HudViewRendererCache(owner));
        var renderers = cache.GetRenderers();
        if (_diagnosticPending) _candidateCount = renderers.Count;
        foreach (Renderer renderer in renderers)
        {
            if (renderer == null || !renderer.enabled || renderer.forceRenderingOff
                || !renderer.gameObject.activeInHierarchy
                || !cache.IsAttached(renderer.transform, cameraPivot))
                continue;

            bool keepShadow = (renderer is MeshRenderer || renderer is SkinnedMeshRenderer)
                && renderer.shadowCastingMode != ShadowCastingMode.Off;
            if (keepShadow && renderer.shadowCastingMode == ShadowCastingMode.ShadowsOnly)
                continue;

            Saved.Add(new SavedRenderer(renderer, keepShadow));
            if (keepShadow) renderer.shadowCastingMode = ShadowCastingMode.ShadowsOnly;
            else renderer.forceRenderingOff = true;
        }
        if (_diagnosticPending) _maxHidden = System.Math.Max(_maxHidden, Saved.Count);
    }

    private static void RestoreRenderers()
    {
        foreach (SavedRenderer saved in Saved)
        {
            Renderer renderer = saved.Renderer;
            if (renderer == null) continue;
            // Only undo the property we wrote, and only while it still has our value.
            if (saved.ChangedShadow)
            {
                if (renderer.shadowCastingMode == ShadowCastingMode.ShadowsOnly)
                    renderer.shadowCastingMode = saved.ShadowMode;
            }
            else if (renderer.forceRenderingOff)
                renderer.forceRenderingOff = false;
        }
        Saved.Clear();
    }

    internal static void RestoreInterruptedRender()
    {
        RestoreRenderers();
        HideScopes.Clear();
        _worldCamera = null;
    }

    private static void EndFrame(ScriptableRenderContext context, Camera[] cameras)
        => CameraHookGuard.Run("log HUD view render", ReportViewRender);

    private static void ReportViewRender()
    {
        if (!_diagnosticPending || HideScopes.Count != 0 || BeganCameras.Count == 0) return;
        var cam = SceneSingleton<CameraStateManager>.i;
        if (!HudViewState.Showing(cam)) return;
        _diagnosticPending = false;
        string opaque = _opaqueSeen ? $"hiddenAtMainOpaque={_hiddenAtOpaque}, restoredBeforeMainOpaque={_restoredBeforeOpaque}"
            : "main opaque draw not observed";
        Plugin.Logger.LogInfo($"HUD aircraft visibility: main={cam.mainCamera?.name}, mainBegin={_mainBegan}, "
            + $"mainWorldRender={_mainRenderObserved}, showAircraft={Plugin.HudViewShowAircraft.Value}, "
            + $"candidates={_candidateCount}, hidden={_maxHidden}, {opaque}; cameras began: {string.Join(", ", BeganCameras)}");
        BeganCameras.Clear();
    }

    private static void SceneUnloaded(Scene scene)
    {
        CameraHookGuard.Run("restore HUD render on scene unload", RestoreInterruptedRender);
        CameraHookGuard.Run("leave HUD view on scene unload", () => HudViewState.SceneUnloaded(scene));
    }

    internal static void Dispose()
    {
        RenderPipelineManager.beginCameraRendering -= BeginCamera;
        RenderPipelineManager.endFrameRendering -= EndFrame;
        SceneManager.sceneUnloaded -= SceneUnloaded;
        RestoreInterruptedRender();
    }
}
