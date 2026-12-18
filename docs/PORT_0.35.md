# Nuclear Option 0.35 / Unity 6 port

ArcadeCam 1.17.0 retains the 1.16 feature set. Static source: D:/NO-Blueprinter/decompiled_035 and decompiled_035_urp; references: installed 0.35 Managed assemblies. No install or game launch. Offline validation is complete. Hardware and rendering behavior remain user-owned in-game checks.

| Target | Status | Action |
| --- | --- | --- |
| CameraBaseState.ChangeState | Changed | HUD implements the new abstract method. CameraStateManager.cs:581–595 owns button release/hold and calls ChangeState before UpdateState. Remove the old HUD timed-press polling. |
| Cockpit/Chase native cycle | Changed | Scope interception around ChangeState instead of UpdateState. Cockpit.cs:315 routes to orbit; Chase.cs:383 routes to TV. Shared HUD cycle retains AfterCockpit and AfterChase, including HUD -> TV. |
| URP RenderSingleCamera(context, ref CameraData) | Removed | Unity 6 uses UniversalCameraData (UniversalRenderPipeline.cs:618). Use public begin/end camera callbacks, around camera culling/rendering; cache renderer suppression and restore between cameras, on context end, scene unload and disposal. |
| DrawObjectsPass.PassData.m_IsOpaque / ExecutePass; GBufferPass.ExecutePass | Removed | No private pass Harmony targets remain. Opaque-pass diagnostic observation is no longer available. |
| UnitPart.onPartDetached/onParentDetached | Changed | Subscribe to OnDetach (UnitPart.cs:134,232,416); parent detach propagates through stock UnitPart. |
| Rigidbody.velocity | Changed | Use Unity 6 linearVelocity throughout camera motion, weapon and kill tracking. |
| endFrameRendering / FindObjectsOfType | Changed | Use endContextRendering and FindObjectsByType with InstanceID ordering. |
| Plugin target framework | OK | net472 compiles against installed Unity 6 references; no extra modules needed for current source. |
| ChasePresetInput.Tests framework | Changed | net10.0 required for Unity 6 default interface methods; restored and passing. |

## Named targets (source presence audit)

The following rows record declarations found in the 0.35 source, with source line numbers. Presence alone does not prove a transpiler match or Harmony installation.

| Target | Status | Action / evidence |
| --- | --- | --- |
| CameraStateManager.currentState | OK (present) | CameraStateManager.cs:225; used by CameraRigRecovery.cs. |
| CameraChaseState.currentPos | OK (present) | CameraChaseState.cs:81; used by ChaseDiagnostics.cs. |
| MessageUI.messageText | OK (present) | MessageUI.cs:27; used by ChatOverlayOrigin.cs. |
| MessageUI.killFeedText | OK (present) | MessageUI.cs:30; used by ChatOverlayOrigin.cs. |
| MessageUI.messageBackground | OK (present) | MessageUI.cs:33; used by ChatOverlayOrigin.cs. |
| CombatHUD.targetDesignator | OK (present) | CombatHUD.cs:74; used by HierarchyDump.cs. |
| FlightHud.canvas | OK (present) | FlightHud.cs:9; used by HierarchyDump.cs. |
| CameraCockpitState.UpdateState | OK (present) | CameraCockpitState.cs:125; used by HudViewLookDiagnostics.cs. |
| PilotPlayerState.UpdateState | OK (present) | PilotPlayerState.cs:61; used by HudViewPauelVirtualJoystick.cs. |
| Aircraft.exteriorRenderers | OK (present) | Aircraft.cs:413; used by HudViewState.cs. |
| Missile.target | OK (present) | Missile.cs:409; used by KillCam.cs. |
| CameraStateManager.sunObject | OK (present) | CameraStateManager.cs:184; used by WeaponCamera.cs. |
| CameraStateManager.moonObject | OK (present) | CameraStateManager.cs:187; used by WeaponCamera.cs. |
| CameraChaseState.CheckInput | OK (present) | CameraChaseState.cs:196; used by CameraChaseStatePatches.cs. |
| CameraChaseState.EnterState | OK (present) | CameraChaseState.cs:117; used by CameraChaseStatePatches.cs. |
| CameraChaseState.LeaveState | OK (present) | CameraChaseState.cs:168; used by CameraChaseStatePatches.cs. |
| CameraChaseState.UpdateState | OK (present) | CameraChaseState.cs:189; used by CameraChaseStatePatches.cs. |
| CameraStateManager.SwitchState | OK (present) | CameraStateManager.cs:238; used by CameraLifecyclePatches.cs. |
| CameraStateManager.SetFollowingUnit | OK (present) | CameraStateManager.cs:288; used by CameraLifecyclePatches.cs. |
| Aircraft.StartEjectionSequence | OK (present) | Aircraft.cs:2760; used by CameraLifecyclePatches.cs. |
| CameraOrbitState.UpdateState | OK (present) | CameraOrbitState.cs:125; used by CameraLifecyclePatches.cs. |
| CameraOrbitState.LeaveState | OK (present) | CameraOrbitState.cs:103; used by CameraLifecyclePatches.cs. |
| CameraCockpitState.LeaveState | OK (present) | CameraCockpitState.cs:105; used by CameraLifecyclePatches.cs. |
| FloatingOrigin.OriginShift | OK (present) | FloatingOrigin.cs:10; used by ChatOverlayOriginPatches.cs. |
| FloatingOrigin.threshold | OK (present) | FloatingOrigin.cs:22; used by ChatOverlayOriginPatches.cs. |
| CombatHUD.DisplayHit | OK (present) | CombatHUD.cs:326; used by CombatHUDPatches.cs. |
| GLOC.SimulateGLOC | OK (present) | GLOC.cs:47; used by GLOCPatches.cs. |
| GLOC.GLOC_OnSwitchCamera | OK (present) | GLOC.cs:37; used by GLOCPatches.cs. |
| CameraStateManager.cameraMode | OK (present) | CameraStateManager.cs:32; used by GLOCPatches.cs. |
| CameraCockpitState.ChangeState | OK (present) | CameraCockpitState.cs:315; used by HudViewPatches.cs. |
| CameraChaseState.ChangeState | OK (present) | CameraChaseState.cs:383; used by HudViewPatches.cs. |
| DynamicMap.Maximize | OK (present) | DynamicMap.cs:364; used by HudViewPatches.cs. |
| DynamicMap.Minimize | OK (present) | DynamicMap.cs:436; used by HudViewPatches.cs. |
| GameplayUI.PauseGame | OK (present) | GameplayUI.cs:260; used by HudViewPatches.cs. |
| GameplayUI.ResumeGame | OK (present) | GameplayUI.cs:274; used by HudViewPatches.cs. |
| PlayerSettings.ApplyPrefs | OK (present) | PlayerSettings.cs:521; used by HudViewPatches.cs. |
| PilotPlayerState.PlayerAxisControls | OK (present) | PilotPlayerState.cs:83; used by PilotPlayerStatePatches.cs. |
| CameraStateManager.LateUpdate | OK (present) | CameraStateManager.cs:573; used by PlayerZoomPatches.cs. |
| CameraStateManager.CheckOriginShift | OK (present) | CameraStateManager.cs:596; used by PlayerZoomPatches.cs. |
| CameraStateManager.SetDesiredFoV | OK (present) | CameraStateManager.cs:424; used by PlayerZoomPatches.cs. |
| Turret.FixedUpdate | OK (present) | Turret.cs:856; used by TurretPatches.cs. |
| ExplosionAudio.Start | OK (present) | ExplosionAudio.cs:21; used by WeaponCameraAudioPatches.cs. |
| ExplosionAudioManager.Update | OK (present) | ExplosionAudioManager.cs:77; used by WeaponCameraAudioPatches.cs. |
| SonicBoomManager.ManageSonicBooms | OK (present) | SonicBoomManager.cs:108; used by WeaponCameraAudioPatches.cs. |
| CameraStateManager.cameraVelocity | OK (present) | CameraStateManager.cs:221; used by WeaponCameraAudioPatches.cs. |
| HUDBombingState.SetHUDWeaponState | OK (present) | HUDBombingState.cs:314; used by WeaponFoVPatches.cs. |
| HUDBoresightState.UpdateWeaponDisplay | OK (present) | HUDBoresightState.cs:52; used by WeaponFoVPatches.cs. |
| CameraOrbitState.Inputs | OK (present) | CameraOrbitState.cs:130; used by ZoomLookPatches.cs. |

## Semantic and dynamic-target review

| Target | Status | Action / evidence |
| --- | --- | --- |
| MessageManager.UserCode_RpcKillMessage* | Changed | MessageManager.cs:336 now has four parameters (PersistentID, PersistentID, KillType, KillCause). Accept four, retain first three for kill camera. Old filter silently matched nothing. |
| Missile.UserCode_RpcDetonate_* | OK | Missile.cs:1763 has seven arguments; Unit at index 0 and Vector3 at index 2 still match both weapon/kill observers. Hash suffix is intentionally not hard-coded. |
| KillType | OK | KillType.cs retains Aircraft=0, Vehicle=1, Building=2, Missile=3, Ship=4, matching KillKind. |
| CameraChaseState private fields / ChasePos | OK | currentPos; orbitDist; posVector; targetVector; viewDistAdjust; cameraCustomRotation; cameraRotationPrev; hit remain. CheckInput still maps Keypad0–9 to Back, WingRootL, Belly, WingRootR, WingL, Tail, WingR, Bottom, Top, Front. Installed-IL and field injection checks pass. |
| CameraStateManager state lifecycle | Changed stock behavior | SwitchState rejects non-Free/Orbit/Selection states in Editor; mod HUD availability already requires SinglePlayer/Multiplayer. New canopy tint/opaque copy pass is stock cockpit-only; HUD uses main camera without entering cockpit state. Verify audio/filter and transitions in game. |
| Cockpit / Orbit / TV | OK with cycle relocation | Native states now implement ChangeState; Orbit -> TV outside editor; TV -> Cockpit when cockpitViewPoint exists, otherwise Orbit. Detach subscriptions use stock OnDetach. Cockpit adds view input grace frame and head tracking offset; ArcadeCam head tracker uses same GetOffset API. |
| Aircraft/Unit ownership and events | OK | Aircraft.cs:413 exteriorRenderers; :812 onLoadoutChanged; :816 onEject; :3618 ejection notification. Unit.cs:221 cockpitViewPoint, :471 onDisableUnit. Compiler validates direct field/method/event usage. Detach cache filters detached renderers on each use. |
| SafeEvent migration | OK for direct compiled uses | PlayerSettings.cs:209 OnApplyOptions and CameraStateManager onFollowingUnitSet now static readonly SafeEvent. No reflection assignments to these events in ArcadeCam; direct subscriptions compile. ApplyPrefs patch remains available. |
| SonicBoomManager.ManagedSonicBoom.Manage | OK | Nested target retained by optional Prepare; test runner validates cameraVelocity replacement against installed IL. |
| Rewired InputManager_Base.Awake / userData | OK statically; verify runtime | Reflection uses actionCategories/actions/actionCategoryMap, AddAction(int,int), id/name/type/descriptiveName/categoryId/_userAssignable. Installed-DLL reflection checks confirm the fields, AddAction overload, action properties and assignability field. Verify controller binding registration and persistence in game. |
| Original ChaseCamPlus compatibility | Pending runtime verification | Soft reflection into installed plugin Update; no game source declaration to audit. |
| WT MouseAim compatibility | OK statically; verify runtime | Soft bridge AimRig/Cfg, AimForward/LookDelta, Update/OnGUI/AimFrozen and config fields remain optional; installed-mod IL and property checks pass when the optional installed plugin is present. |
| Diagnostic reflection | Pending runtime verification | HierarchyDump targetDesignator.color and generic field dump depend on runtime types. Diagnostic-only; no saved decompile added to repository. |

## Validation status

- Release mod build with restore skipped: passed, 0 warnings / 0 errors (.logs/port-build.log).
- FreeLookInputState: passed 10,789 checks; PresetManager: passed 49 checks; PluginIsolation: passed (.logs/port-tests.log and .logs/port-isolation.log).
- ChasePresetInput: old net472 runner failed loading Unity 6 default interface methods. Migrated to net10.0 with test-only HarmonyX 2.16.1; passed 3,455 integration/IL checks. Every declarative Harmony target, named argument and injected field is validated. All production declarative transpilers match installed IL; GLOC intentionally adds its owner argument.
- Requested build script was attempted earlier; restore attempted network access and failed. Subsequent builds use --no-restore as directed. Package sources unchanged.
- Supplied player log confirms old RenderSingleCamera / GBufferPass failures at lines 36–38 and HudViewState invalid vtable at 1099. A clean runtime log still needs an in-game run.

## In-game checks (user-owned)

- Both AfterCockpit and AfterChase native cycles, including HUD -> TV; short press versus hold picker; dedicated HUD toggle; same-frame shared bindings.
- Controller toggle press/release, look-stick entry/centering, flight-stick independence; mouse/numpad compatibility and saved action bindings.
- HUD aircraft hiding on/off, attached weapons and loose debris, shadows, cockpit/overlay/reflection/nested cameras; no visibility leak after view changes, scene unload, ejection or plugin shutdown.
- HUD canvas and hidden role list with UI Plus; menus/map, FOV prefs, GLOC, turret and mouse aim.
- Chase presets/zoom/framing, orbit, cinematic/TV; weapon/impact/kill cameras, confirmed-kill callout, audio listener restoration and origin shifts.

All offline checks pass. Target-presence rows below are supplemented by installed-DLL parameter/field and transpiler assertions. These checks do not prove Harmony installation under Unity Mono, hardware behavior or rendered output.

## Declaration signature cross-check

These declarations were checked in the 0.35 decompile and supplemented by the passing installed-DLL integration suite.

| Target | Status | Declaration |
| --- | --- | --- |
| CameraStateManager.currentState | OK | CameraStateManager.cs:225: `public CameraBaseState currentState { get; private set; }` |
| CameraChaseState.currentPos | OK | CameraChaseState.cs:81: `private ChasePos currentPos;` |
| MessageUI.messageText | OK | MessageUI.cs:27: `private TextMeshProUGUI messageText;` |
| MessageUI.killFeedText | OK | MessageUI.cs:30: `private TextMeshProUGUI killFeedText;` |
| MessageUI.messageBackground | OK | MessageUI.cs:33: `private GameObject messageBackground;` |
| CombatHUD.targetDesignator | OK | CombatHUD.cs:74: `public Image targetDesignator;` |
| FlightHud.canvas | OK | FlightHud.cs:9: `private Canvas canvas;` |
| CameraCockpitState.UpdateState | OK | CameraCockpitState.cs:125: `public override void UpdateState(CameraStateManager cam)` |
| PilotPlayerState.UpdateState | OK | PilotPlayerState.cs:61: `public override void UpdateState(Pilot pilot)` |
| Aircraft.exteriorRenderers | OK | Aircraft.cs:413: `private Renderer[] exteriorRenderers;` |
| Missile.target | OK | Missile.cs:409: `private Unit target;` |
| CameraStateManager.sunObject | OK | CameraStateManager.cs:184: `private Renderer sunObject;` |
| CameraStateManager.moonObject | OK | CameraStateManager.cs:187: `private Renderer moonObject;` |
| CameraChaseState.CheckInput | OK | CameraChaseState.cs:273: `public void CheckInput(CameraStateManager cam)` |
| CameraChaseState.EnterState | OK | CameraChaseState.cs:117: `public override void EnterState(CameraStateManager cam)` |
| CameraChaseState.LeaveState | OK | CameraChaseState.cs:168: `public override void LeaveState(CameraStateManager cam)` |
| CameraChaseState.UpdateState | OK | CameraChaseState.cs:189: `public override void UpdateState(CameraStateManager cam)` |
| CameraStateManager.SwitchState | OK | CameraStateManager.cs:238: `public void SwitchState(CameraBaseState state)` |
| CameraStateManager.SetFollowingUnit | OK | CameraStateManager.cs:288: `public void SetFollowingUnit(Unit unit)` |
| Aircraft.StartEjectionSequence | OK | Aircraft.cs:2760: `public void StartEjectionSequence()` |
| CameraOrbitState.UpdateState | OK | CameraOrbitState.cs:125: `public override void UpdateState(CameraStateManager cam)` |
| CameraOrbitState.LeaveState | OK | CameraOrbitState.cs:103: `public override void LeaveState(CameraStateManager cam)` |
| CameraCockpitState.LeaveState | OK | CameraCockpitState.cs:105: `public override void LeaveState(CameraStateManager cam)` |
| FloatingOrigin.OriginShift | OK | FloatingOrigin.cs:10: `private static readonly ProfilerMarker originShiftMarker = new ProfilerMarker("FloatingOrigin.OriginShift");` |
| FloatingOrigin.threshold | OK | FloatingOrigin.cs:22: `private float threshold = 1024f;` |
| CombatHUD.DisplayHit | OK | CombatHUD.cs:326: `public void DisplayHit(GlobalPosition hitPosition, Unit hitUnit)` |
| GLOC.SimulateGLOC | OK | GLOC.cs:47: `public float SimulateGLOC(float gForce)` |
| GLOC.GLOC_OnSwitchCamera | OK | GLOC.cs:88: `private void GLOC_OnSwitchCamera()` |
| CameraStateManager.cameraMode | OK | CameraStateManager.cs:32: `public static CameraMode cameraMode;` |
| CameraCockpitState.ChangeState | OK | CameraCockpitState.cs:315: `public override void ChangeState(CameraStateManager cam)` |
| CameraChaseState.ChangeState | OK | CameraChaseState.cs:383: `public override void ChangeState(CameraStateManager cam)` |
| DynamicMap.Maximize | OK | DynamicMap.cs:364: `public void Maximize()` |
| DynamicMap.Minimize | OK | DynamicMap.cs:436: `public void Minimize()` |
| GameplayUI.PauseGame | OK | GameplayUI.cs:260: `public void PauseGame()` |
| GameplayUI.ResumeGame | OK | GameplayUI.cs:274: `public void ResumeGame()` |
| PlayerSettings.ApplyPrefs | OK | PlayerSettings.cs:521: `public static void ApplyPrefs()` |
| PilotPlayerState.PlayerAxisControls | OK | PilotPlayerState.cs:89: `private void PlayerAxisControls()` |
| CameraStateManager.LateUpdate | OK | CameraStateManager.cs:573: `private void LateUpdate()` |
| CameraStateManager.CheckOriginShift | OK | CameraStateManager.cs:624: `public void CheckOriginShift()` |
| CameraStateManager.SetDesiredFoV | OK | CameraStateManager.cs:470: `public void SetDesiredFoV(float FOVTarget, float FOVCurrent)` |
| Turret.FixedUpdate | OK | Turret.cs:856: `private void FixedUpdate()` |
| ExplosionAudio.Start | OK | ExplosionAudio.cs:21: `private void Start()` |
| ExplosionAudioManager.Update | OK | ExplosionAudioManager.cs:77: `private void Update()` |
| SonicBoomManager.ManageSonicBooms | OK | SonicBoomManager.cs:108: `public static void ManageSonicBooms(GlobalPosition cameraPos)` |
| CameraStateManager.cameraVelocity | OK | CameraStateManager.cs:221: `public Vector3 cameraVelocity;` |
| HUDBombingState.SetHUDWeaponState | OK | HUDBombingState.cs:314: `public override void SetHUDWeaponState(Image targetDesignator, Aircraft aircraft, WeaponStation weaponStation)` |
| HUDBoresightState.UpdateWeaponDisplay | OK | HUDBoresightState.cs:52: `public override void UpdateWeaponDisplay(Aircraft aircraft, List<Unit> targetList)` |
| CameraOrbitState.Inputs | OK | CameraOrbitState.cs:250: `private void Inputs(CameraStateManager cam)` |

## Test infrastructure and rendering notes

The .NET 10 runner uses test-only HarmonyX 2.*; this restore resolved 2.16.1. The game-provided HarmonyX initializer cannot run these IL checks on CoreCLR. The shipped plugin still references its original game/BepInEx DLLs; Release output contains ArcadeCam.dll and its PDB only. No dependency is installed or bundled with the plugin. No package sources changed.

Removed stale opaque-pass diagnostics: visibility logs report camera callback entry and suppressed renderer counts, without claiming an opaque pass was observed. Context-end restoration now excludes a nested context while its caller's camera remains active. Plugin unload, scene unload and the next poll retain recovery paths.

| Additional target | Status | Action / evidence |
| --- | --- | --- |
| FloatingOrigin.OriginShift -> ShiftRoots -> Datum.AfterOriginShift | Changed stock implementation; OK | Native root movement moved into private ShiftRoots. Integration check follows both calls, preserving the chat-overlay finalizer's after-shift ordering. ResetToZero also uses ShiftRoots; existing patch scope remains OriginShift. |
| Unity Transform.position / Mathf.Clamp / Input.GetKeyDown | OK | Installed-IL assertions validate audio wrappers, chase zoom clamp and all 11 native keypad reads; wrapper methods retain keyboard compatibility and Rewired button priority. |
| PlayerSettings.defaultFoV; CameraStateManager.cameraMode/cockpitState/cameraVelocity | OK | Every declarative transpiler tested against installed IL, including bombing/boresight, virtual joystick, turret, GLOC and sonic boom. |
| ArcadeCam-owned helper reflection | OK | Helpers are in the same built assembly; target resolution and production transpiler invocation pass in the test runner. No game reflection targets were renamed silently. |
| Original plugin Update; diagnostic targetDesignator.color | Unverified runtime-dependent targets | Original plugin presence and the actual diagnostic component instance depend on the installed session. Optional guarded paths remain; no game behavior depends on diagnostic color. |

Final validation: Release plugin plus all three test projects build with 0 warnings and 0 errors. All four requested suites pass. The build script's restore step was replaced for this run by the authorized --no-restore build invocation; the script and package sources are unchanged. Testing did not launch or install the game, use Git, or access the network. The user's separate game test is not claimed as an agent validation run. Upstream license and credits remain unchanged; hidden role-list behavior is unchanged for UI Plus.
