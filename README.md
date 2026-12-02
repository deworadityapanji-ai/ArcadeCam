# ArcadeCam

**A camera mod for Nuclear Option, built around controller play and inspired by arcade flight games.** The HUD now lives in its own mod, [UI Plus](https://github.com/deworadityapanji-ai/UIPlus); the two work together or on their own.

ArcadeCam started as a personal project because I couldn't find a mod that quite matched the camera feel I wanted. It gradually grew into something I wanted to share with other players coming from arcade flight games and getting used to Nuclear Option's more advanced simcade flying.

The aim is a more familiar, customizable view of the action while keeping the game's flight model and systems intact.

## Features

- **Button zoom:** hold to smoothly magnify cockpit, chase or orbit view. Toggle mode, magnification, transition time and look slowdown are configurable.
- **Nose HUD view:** fly from a camera near the nose with the stock flight HUD, free look and optional head tracking.

- **Free look and target tracking:** toggle or hold to look around, follow your selected target, and smoothly recenter the camera.
- **Two horizon styles:** switch between a camera that follows the aircraft's roll and one that keeps the horizon level.
- **Orbit option:** upright, aircraft-centered framing following horizontal travel, with free look, recentering, target tracking and weapon camera. Choose the Orbit preset for a steady view without cinematic drift or added speed/pitch motion.
- **Adjustable framing and motion:** change camera distance, height and zoom, with optional movement responding to speed, acceleration, airbraking and pitch maneuvers.
- **HUD moved to UI Plus:** the HUD in chase view, instrument placement, HUD styles, the layout editor and the targeting screen are now in [UI Plus](https://github.com/deworadityapanji-ai/UIPlus). With both installed, UI Plus also shows ArcadeCam's HIT / MISS / DESTROYED callouts and hides the targeting screen during the weapon camera.
- **Missile and bomb camera:** follow your latest launched weapon while retaining aircraft control, with explosion shake, a brief view of the damaged target or surviving wreckage when available, and a smooth return. The HUD can stay hidden throughout the sequence.
- **Weapon-view audio:** listen from the weapon-camera viewpoint, with native spatial sounds, explosion propagation and supersonic audio checks, then return to aircraft audio.
- **Optional WT Mouse Aim bridge:** experimental support for WT Mouse Aim 0.68.0, combining its mouse-flight instructor with ArcadeCam's camera. Enable WTMouseAimSupport under Compatibility; see the configuration guide for setup and testing limits.
- **Configurable controls and settings:** bind actions through the game's Flight Controls menu and adjust settings through BepInEx Configuration Manager.

## Presets

| Preset | What it does |
| --- | --- |
| **NuclearOptionPlus** | Aircraft-relative horizon and instruments, with free look and no automatic centering or added speed/pitch motion. |
| **AceCombat** | Closer framing with a slightly raised camera (+2.5 m), camera-fixed instruments, speed-related camera motion and strong centering after you release the look input. |
| **AceCombat8** | The AceCombat setup with added pitch anticipation for more dynamic maneuver framing. |
| **WarThunder** | Level horizon, camera-fixed instruments and free look without automatic centering or added speed/pitch motion. |
| **Orbit** | Vanilla-style orbit framing with a level horizon, centered aircraft and camera-fixed instruments. Retains ArcadeCam controls and features, without cinematic drift or added speed/pitch motion. |
| **Custom** | Save and return to your own edited setup. |

These are inspired starting points, not exact recreations of those games. You can adjust them freely, and your edits persist across restarts.

## Requirements and testing

Requires **BepInEx 5**. Use **BepInEx Configuration Manager** for the settings interface.

ArcadeCam was developed and playtested with a **gamepad**. **HOTAS and full mouse-and-keyboard setups have not been tested.** Feedback from those setups is welcome.

## Installation

1. Install BepInEx 5 for Nuclear Option. BepInEx Configuration Manager provides the settings interface.
2. Download the latest **ArcadeCam-v0.1.12.zip** from [Releases](https://github.com/deworadityapanji-ai/ArcadeCam/releases/latest).
3. With the game closed, extract the ZIP into the Nuclear Option game folder. The DLL should end up at `BepInEx/plugins/ArcadeCam/ArcadeCam.dll`.
4. Start the game, bind the ArcadeCam actions under **Settings > Controls > Flight Controls**, then choose a preset in **Configuration Manager > ArcadeCam > ArcadeCam > Preset**.

For a manual install, place the release's `ArcadeCam.dll` in that same plugin folder. Update by replacing the existing DLL with the game closed. Your saved settings are retained. Keep only one copy of ArcadeCam.dll in the plugins directory tree.

ChaseCamPlus does not need to be installed separately. If both are installed, ArcadeCam takes control of chase view while enabled. Turning **EnableArcadeCam** off and restarting lets the original mod run again.

## Controls

No new bindings are assigned automatically. Flight axes stay independent of camera look controls.

| Action | Function |
| --- | --- |
| ArcadeCam Free Look | Toggle free look, or use the optional hold mode. |
| ArcadeCam View Toggle | Cycle cockpit, HUD view and chase. With HUD view out of the cycle, switch between cockpit and chase. |
| ArcadeCam Cockpit (Hold) | Use cockpit view temporarily while held. |
| ArcadeCam Horizon Toggle | Switch between aircraft-relative and level-horizon chase. |
| ArcadeCam Centering Toggle | Turn automatic centering on or off. |
| ArcadeCam Weapon Camera | Hold to follow the latest live missile/bomb; optional toggle mode. Hold before launching to watch its release. |
| ArcadeCam Zoom | Hold to zoom, or select Toggle in Configuration Manager. Bind any keyboard, mouse or controller button. |
| ArcadeCam HUD View | Press in cockpit or chase to enter nose HUD view. Press again to return to your previous view. |
| Native Pan View / Tilt View / Zoom View | Use your existing view axes and zoom bindings. |
| Native Center View / Look at Target | Recenter in chase or follow the selected target. |

Keep holding Weapon Camera through impact to watch the explosion and, when available, the damaged target or wreckage. Release to return; in toggle mode, press again. **WeaponCameraHideHud** hides the native HUD during the full sequence. **WeaponCameraImpactShake** adjusts the explosion kick, including an off setting.

See [configuration details](docs/CONFIGURATION.md), [building from source](docs/BUILDING.md), and [testing notes](docs/TESTING.md).

### Chase framing settings

Configuration Manager's **Chase Position** section includes four settings that default to zero. `CameraOrbitPitch` (-45 to 60 degrees) raises or lowers the camera on an arc, and `CameraOrbitYaw` (-180 to 180 degrees) moves it around the aircraft, with positive yaw moving to the right. `CameraSideOffset` (-15 to 15 meters) adds a shoulder slide. The order is distance, height, orbit pitch/yaw, then side slide. `CameraTilt` (-30 to 30 degrees) adds final downward aim after free look and target look. The level-horizon Orbit style owns its rotation and skips this extra tilt.

In **Controls**, `NumpadChaseViews` defaults to true. Turn it off to ignore the game's fixed numpad 0–9 chase shortcuts. The editor H shortcut remains available.

### Nose HUD view settings

In **ArcadeCam > HUD View** in Configuration Manager, `EnableHudView` defaults to on. Bind **ArcadeCam HUD View** in Flight Controls to use it. **HUD View Forward Offset** defaults to 0.25 m ahead of the estimated nose and ranges from 0 to 5 m. The view uses the game's cockpit FOV and supports **ArcadeCam Zoom**.

`HudViewInViewCycle` is on by default. **HUD view position in cycle** applies to both a short press of the game's **Switch View** and **ArcadeCam View Toggle**. The default, **After cockpit**, goes cockpit → HUD view → chase. From chase, **Switch View** continues through the native cycle and **ArcadeCam View Toggle** returns to cockpit. **After chase** goes cockpit → chase → HUD view → cockpit with either action. Turn `HudViewInViewCycle` off to enter HUD view only with its dedicated binding.

- `HudViewFreeLook` uses **ArcadeCam Free Look** and the same Pan View and Tilt View bindings as chase. The camera turns in place at the nose. Press the game's **Center View** action to reset manual look.
- `HudViewFreeLookOnEntry` starts free look automatically in HUD view when **ToggleFreeLook** is on. It defaults to on. Hold mode still requires holding the Free Look binding.
- `HudViewShowAircraft` keeps the aircraft visible in HUD view. It defaults to off.
- `HudViewHeadTracking` uses the game's enabled head tracker with the shared `HeadTrackChaseScale` and pitch inversion. Head angles add to manual look.
- `HudViewCentering` returns manual look to center after input stops, using the chase centering delay and strength. It defaults to off for new configs. Existing saved values are kept. The stock aiming cues still project forward and can move off-screen as you look aside.

### Chase head tracking

Enable TrackIR in the game's Controls settings. Head turns orbit the aircraft in ArcadeCam chase view alongside mouse and stick free look. These options are under **ArcadeCam > Chase Free Look** in BepInEx Configuration Manager.

| Setting | Effect |
| --- | --- |
| `HeadTrackChase` | Use the game's tracker in chase view. On by default. |
| `HeadTrackChaseScale` | Orbit angle multiplier. Defaults to 1.5× and ranges from 0.5× to 4×. |
| `HeadTrackChaseInvertPitch` | Reverse vertical head movement. Off by default. |

## Credits

ArcadeCam is a fork of **[ChaseCamPlus by CarloApri](https://github.com/CarloApri/NO-ChaseCamPlus)**, shared with the original developer's **explicit permission**. Thank you to CarloApri for the original mod and the foundation that made this project possible. The original MIT license and third-party credits are retained.

## AI disclosure

The code for ArcadeCam's additions and changes was written using AI, specifically **GPT 6.1 Sol**. I provided the design direction, feature requests and in-game testing.
