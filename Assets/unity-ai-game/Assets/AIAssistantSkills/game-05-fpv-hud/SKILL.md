---
name: game-05-fpv-hud
description: Stage 5 of the VR quadplane trainer game - FPV nose camera to a low-resolution render texture, world-anchored panel, HUD text (mode, arm, altitude, speeds, heading, battery, distance home), artificial horizon, show/hide/move controls, profiling at 72 fps. Activate when the user works on stage 5 or names a step 5.x.
---

# Stage 5: FPV panel and HUD

Follow the `game-trainer` skill rules. All code for this stage is in `references/scripts.md`.

Why: real quadplane operators also read a camera image and numbers; the panel trains that, while staying out of the line-of-sight view when hidden.

Result: a 0.64 m by 0.40 m panel 1.2 m away, a nose-camera image at 480 x 360 updated every second frame, HUD text, an artificial horizon, all controllable from the controllers, at 72 fps.

## Step 5.0 (Assistant): look at the project

Check and report: `Game.unity` has `Mavlink` (bridge and simulated autopilot), `SitlHome/Aircraft/Visual`, `PilotStation` with **Pilot Station Recenter**, and the XR Origin's `Main Camera`; there is a layer named `UI`. If the airfield objects are missing, say so and stop: stage 4 (`game-04-airfield`) builds them.

## Step 5.1: The nose camera (AI)

Do:
1. Right-click `Visual` > **Camera**, name it `FpvCamera`, local position (0, 0.05, 0.6) (the nose; the real camera position on the real aircraft later), rotation (0, 0, 0) (an upward tilt is a negative X rotation). Remove its Audio Listener. Tag `Untagged`.
2. Create `Assets/Scripts/FpvCamera.cs` from `references/scripts.md` and add it to `FpvCamera`. Leave `Mode` RenderRequest, 480 x 360, `Every N Frames` 2, vertical FOV 60.

How it works: the camera renders into a small texture, mono, only when the panel is visible and only every second frame (36 Hz at 72 fps), with no shadows, post-processing or anti-aliasing.

Expect: no compile errors; the Scene view camera preview looks forward from the nose.

If it fails: `SingleCameraRequest` or `GetUniversalAdditionalCameraData` not found: URP missing or very old; set `Mode` ToggleEnabled, which needs neither.

## Step 5.2: The panel (AI)

Do:
1. `GameObject > XR > UI Canvas`, name `FpvPanel`, at the scene root, Layer **UI** (apply to children), Render Mode World Space, Width 640, Height 400, Scale (0.001, 0.001, 0.001). Remove its Tracked Device Graphic Raycaster.
2. Children (positions in canvas units = mm, anchored at the centre), Raycast Target off on all:

| Child | Type | Size | Position | Settings |
| --- | --- | --- | --- | --- |
| `Back` | Image | 640 x 400 | 0, 0 | black, alpha 200 |
| `FpvImage` | Raw Image | 480 x 360 | -70, 0 | |
| `TopBand` | Image | 480 x 44 | -70, 158 | black, alpha 140 |
| `ModeText` | Text - TextMeshPro | 200 x 40 | -210, 158 | size 30, bold, left |
| `ArmText` | Text - TextMeshPro | 160 x 40 | -50, 158 | size 30, bold, centre |
| `BatteryText` | Text - TextMeshPro | 150 x 40 | 95, 158 | size 24, right |
| `BottomBand` | Image | 480 x 72 | -70, -144 | black, alpha 140 |
| `BottomText` | Text - TextMeshPro | 470 x 68 | -70, -144 | size 24, centre, 2 lines |
| `Banner` | Text - TextMeshPro | 480 x 60 | -70, 0 | size 40, bold, red, centre, empty |
| `Horizon` | Empty with **Rect Mask 2D** | 140 x 140 | 245, 60 | step 5.4 |

3. On `FpvCamera`: `Panel` = `FpvPanel`, `Target` = `FpvImage`.

Legibility rule used: at 1.2 m one degree is about 21 mm; values are at least 24 mm, mode and arm 30 mm; text always on dark bands, never on the image.

Expect: in Play mode `FpvImage` shows the view from the nose and moves with the aircraft.

If it fails:
1. Black image: set `Mode` ToggleEnabled on `FpvCamera`.
2. Sky only: the camera is inside the model; move it slightly forward.
3. Doubled or squashed image: the camera renders as an XR camera; check its Target Eye is None.
4. Upside down on the headset only: RawImage UV Rect H -1, Y 1.
5. Fallback: hide `FpvImage`, keep HUD and horizon.

## Step 5.3: HUD text (AI)

Do: create `Assets/Scripts/FpvHud.cs` from `references/scripts.md`, add it to `FpvPanel`; `Bridge` = `Mavlink`, the five texts (`ModeText`, `ArmText`, `BatteryText`, `BottomText`, `Banner`).

Shown: mode name, ARMED (orange) or DISARMED (green), battery voltage and percent (red under 30 percent), `ALT` height above home, `VS` climb rate, `HDG` heading, `AS` airspeed, `GS` groundspeed, `HOME` distance (with an asterisk until home is known, the first 3 s), `NO LINK` banner when telemetry stops for 2 s.

Expect: in Play mode `QLOITER`, `DISARMED`, `BAT 12.6V 100%`, two lines of numbers; switching SB changes the mode text within a second; arming turns the arm text orange.

If it fails: `MODE n`: a mode number missing from the list in the script (should not happen with the six game modes). Commas as decimal separators: a changed `ToString`. `NO LINK` while flying: `Bridge` points at the wrong object.

## Step 5.4: Artificial horizon (AI, then CHECK)

Do:
1. Under `Horizon`: `RollFrame` (empty, stretched to fill); under it `PitchLadder` (empty, 400 x 400); under that `Sky` (Image, light blue, 400 x 300, position (0, 150)), `Ground` (Image, brown, 400 x 300, (0, -150)), `Line` (Image, white, 400 x 3, (0, 0)). Directly under `Horizon`: `Symbol` (Image, yellow, 60 x 6) and `Dot` (Image, yellow, 8 x 8). Raycast Target off on all.
2. Create `Assets/Scripts/ArtificialHorizon.cs` from `references/scripts.md`, add it to `Horizon`; `Bridge` = `Mavlink`, `Roll Frame`, `Pitch Ladder`.
3. CHECK: component context menu **Self Test**. Then tick `Use Test Pose`: roll 20, pitch 0; then roll 0, pitch 15. Untick it; in flight roll right with the right stick.

Sign convention: the aircraft symbol is fixed; in a right bank the horizon line's right end goes up; nose up moves the horizon below the symbol.

Expect: Self Test logs three PASS; roll 20 shows the right end higher; pitch 15 shows mostly blue with the line below the symbol; the in-flight roll matches and the FPV image tilts the same way.

If it fails: FAIL: the code was changed; re-create it. Colours spill out of the square: Rect Mask 2D missing on `Horizon`. Mirrored: a negative scale on a parent. Fallback: hide `Horizon` (a wrong horizon is worse than none).

## Step 5.5: Show, hide and move (AI, then YOU)

Do:
1. Create `Assets/Scripts/FpvPanelControl.cs` from `references/scripts.md`. Add it to `PilotStation` (an always-active object, not to `FpvPanel`). `Panel` = `FpvPanel`, `Head` = the XR Origin's `Main Camera`. Leave `Radio Switch Control` empty.
2. YOU, on the headset: press the **right grip** twice, then the **left menu button** three times.

Bindings in the code: right grip toggles, left menu button moves to the next of three positions (35 degrees left, centre, 35 degrees right of where you look, 1.2 m away, 12 degrees below eye level). The panel stays fixed in the world until moved.

Expect: the panel appears 2 s after start to the left, facing you; right grip hides and shows it; left menu button moves it.

If it fails:
1. Nothing happens: the controller is asleep, or the binding paths differ on your package (stage 2 step 2.7 item 1 method; try `<XRController>{RightHand}/gripPressed` and `<XRController>{LeftHand}/menu` in the Inspector).
2. Panel behind you or edge-on: `Head` is the XR Origin instead of `Main Camera`.
3. Mirrored text: the canvas was rotated by something else.
4. Panel in the wrong place after a recenter: press the left menu button (it is world-fixed by design).

## Step 5.6: Profiling (YOU)

Do: Build And Run with Development Build off, headset in Link, Oculus Debug Tool Performance HUD on (stage 1 step 1.10). Hover at 20 m in front of the station, 30 s per row:

| Row | Setting |
| --- | --- |
| A | Panel hidden |
| B | Panel shown, `Every N Frames` 2, 480 x 360 |
| C | `Every N Frames` 1 |
| D | `Every N Frames` 3 |
| E | 320 x 240, every 2 (needs a rebuild) |

Then fly one circuit with B and note the lowest fps. For detail, a Development Build with the Unity Profiler: the `FPV.Render` marker should be about a millisecond or less and allocate 0 B.

Expect: A and B at 72 fps; C costs more, D less.

If it fails, in order: `Every N Frames` 3; 320 x 240; `FpvCamera` Far clip 800. Fallback: FPV panel off by default.

Commit: `git add -A`, `git commit -m "Stage 5: FPV panel and HUD"`, `git tag stage-5`.

## Stage 5 checkpoint

| # | Test | Pass |
| --- | --- | --- |
| 1 | Start | Panel to the left, below eye level, within 2 s |
| 2 | HUD | DISARMED green, mode, battery, ALT about 0, HOME about 0 m |
| 3 | Horizon self test | Three PASS |
| 4 | Right grip, left menu button | Toggle and move work |
| 5 | Back to the aircraft, fly a circuit using only the panel | Take-off, transition, 300 m sided lap, back-transition, landing within 10 m of the pad |
| 6 | During item 5 | No 5 s window under 70 fps |

## Record

Texture size, update rate, FOV, camera position, render mode used; panel distance and font sizes after the legibility check; rows A to E; lowest fps.
