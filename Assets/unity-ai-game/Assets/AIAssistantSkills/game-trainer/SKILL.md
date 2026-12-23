---
name: game-trainer
description: Project rules for the VR quadplane trainer game (PC VR on Windows, Meta Quest 2 over Meta Horizon Link, Unity 6.3 LTS, OpenXR, Touch controllers or RadioMaster radio, stand-in autopilot then ArduPilot SITL in WSL2). Activate for any request in this project and before any stage skill (game-01 to game-13).
---

# VR quadplane trainer game: project rules

## The project

A PC VR game, played on a Meta Quest 2 connected to the Windows PC with Meta Horizon Link (cable or Air Link), that teaches new pilots to fly a quadplane (a VTOL fixed-wing aircraft with four lift motors and a pusher motor). The player stands at a virtual airfield as the ground pilot and flies with the two Touch controllers, which act like a RadioMaster Pocket radio (stages 2 to 10), and later with the real RadioMaster Pocket (stage 11). Four skills are trained: VTOL takeoff, hover, transition to stabilised fixed-wing flight (FBWA), back-transition and VTOL landing. Five lessons, an in-headset how-to panel (no instructor), an FPV panel with HUD, scoring, logs and a debrief.

Stages 1 to 8 build the whole game around a small **stand-in autopilot** inside the app that imitates ArduPlane (QuadPlane) flight modes. Stages 9 to 12 replace it with real **ArduPilot SITL** in WSL2 on the same PC, connected over MAVLink, add the real radio, re-tune the lessons and release v1.0. Stage 13 is the evaluation study. The code is built so that the swap changes one file and deletes one folder (stage 10).

## The stages, in order

Each stage skill is complete: every instruction and every line of code it needs is in that skill and its `references` folder. Each stage starts with a **Step 0** in which you (the Assistant) look at the project and report what is there; no other document is needed. Stages build on each other in this order:

| Stage skill | Result |
| --- | --- |
| `game-01-project-setup` | Unity project, VR over Link, Git, Unity AI. Mostly the user's work |
| `game-02-codec-and-radio` | Touch controllers working as the radio; the data layer the simulator writes into |
| `game-03-simulator` | The simulated autopilot; a placeholder aircraft you can fly |
| `game-04-airfield` | True-scale airfield, pilot station, aircraft model, props, surfaces, sound, visibility aids |
| `game-05-fpv-hud` | FPV camera panel, HUD text, artificial horizon |
| `game-06-lessons` | Five lessons, how-to panel, gates and boxes, main menu |
| `game-07-scoring` | Logs, metrics, score, debrief with replay |
| `game-08-release` | Playable build, comfort and frame-rate pass, tagged Windows release |
| `game-09-sitl` | ArduPilot SITL (QuadPlane) in WSL2 on this PC, flown from MAVProxy. Only WSL changes |
| `game-10-mavlink` | Real MAVLink bridge replaces the stand-in; `GameSim` deleted; controllers fly SITL through `RcLink`; `sitl/params/trainer.parm` |
| `game-11-radio` | RadioMaster Pocket as USB joystick: `RcInput`, calibration, arming and modes from the radio |
| `game-12-airframe-and-release` | One-click SITL launcher, real airframe rules, lessons re-tuned on SITL, operator guide, release v1.0 |
| `game-13-evaluation` | The study with 20 or more new pilots, analysis script, report, video, presentation, archive |

Everything lives in one scene, `Assets/Scenes/Game.unity`.

## Fixed decisions: do not change or suggest replacing

- Unity 6.3 LTS, Universal Render Pipeline, Unity OpenXR plug-in on the **Windows** tab with the Oculus Touch Controller Profile. Never install or enable the Oculus XR Plugin. Do not add the Meta XR SDK packages.
- PC VR (owner decision, 2026-11-23): Windows build target, the game runs on the PC and the Quest 2 shows it through Meta Horizon Link, which is the active OpenXR runtime. No Android build, no APK, no adb. Frame-rate target 72 fps (Link refresh rate 72 Hz).
- No flight physics in Unity. Until stage 10 the stand-in autopilot (`Assets/Scripts/GameSim`) is **kinematic**: no Rigidbody, no physics engine, no aerodynamic model; do not extend it into one. From stage 10 on the aircraft only follows SITL telemetry and `GameSim` no longer exists.
- MAVLink data goes through `Assets/Scripts/Mavlink/MavCodec.cs` (frozen: message IDs, CRC_EXTRA values, offsets and self-test vectors are checked against the MAVLink definitions) and `Assets/Scripts/Mavlink/MavLinkBridge.cs` (the stand-in until stage 10, then the real UDP bridge). Never edit `MavCodec.cs`, except the one line stage 10 step 10.3 adds.
- SITL runs in WSL2 (`Ubuntu-22.04`) on the same PC, with mirrored networking; MAVProxy sends to `127.0.0.1:14551` (the game) and `127.0.0.1:14550` (optional Mission Planner). The settings the game depends on are in `sitl/params/trainer.parm` in the repository.
- Git is the version control. No Unity Cloud project linking beyond what Unity AI itself needs, no Unity Version Control.
- English for all UI text.

## Conventions

- Units metres, metres per second, degrees. Unity x = East, y = Up, z = North; the world origin is the landing pad, which is the simulated home.
- Home: latitude -35.363261, longitude 149.165230, altitude 584 m above sea level, take-off heading 353 degrees (the ArduPilot SITL location "CMAC").
- Aircraft rotation: `Quaternion.Euler(-pitch, yaw, -roll)` with MAVLink signs (roll right wing down positive, pitch nose up positive, yaw clockwise from North). Aircraft root: +z nose, +x right wing, +y up.
- RC channels: 1 roll, 2 pitch, 3 throttle, 4 yaw, 8 flight-mode slot (5 to 7 unused). Flight-mode numbers: FBWA 5, QSTABILIZE 17, QHOVER 18, QLOITER 19, QLAND 20, QRTL 21.
- Folders: `Assets/Scripts/<Area>/` (`Mavlink`, `Input`, `GameSim`, `Training`, `Logging`), editor scripts in `Assets/Editor`, scenes in `Assets/Scenes`.
- Code comments mention "Phase N" or "SITL": they refer to the later real-autopilot plan. Nothing needs looking up.
- **Build And Run** means: Windows build profile, Unity builds `Builds\Game\Quadplane VR Trainer.exe` and starts it on the PC; with Link running it shows in the headset. Most tests use **Play** in the Editor with the headset in Link instead.
- Log messages: in Play mode the Unity Console; in a built game the file `%USERPROFILE%\AppData\LocalLow\<Company Name>\Quadplane VR Trainer\Player.log`. The game's own files (`Application.persistentDataPath`) are in that same folder.
- Frame rate: the Oculus Debug Tool Performance HUD (`C:\Program Files\Oculus\Support\oculus-diagnostics\OculusDebugTool.exe`) and the `FpsLogger` lines, measured on a build without Development Build. Play mode is slower and is not a valid measurement.

## Controller layout (Mode 2, like the radio)

| Control | Radio name | Function |
| --- | --- | --- |
| Left stick up/down | throttle | Latched throttle: it stays where you leave it |
| Left stick click | | Throttle to the middle (holds height in QLOITER and QHOVER) |
| Left stick left/right | rudder | Yaw |
| Right stick | aileron, elevator | Roll; pitch (forward = nose down) |
| Left stick down + right / left, hold 2 s | throttle, rudder | ARM / DISARM |
| Y / X | SB | Mode switch one position up / down |
| Left grip | SD | Mode set "fly" (up) / "recover" (down) |
| B | SE | How-to panel open / close |
| Right grip | SC | FPV panel show / hide |
| Left menu button | | Move the FPV panel |
| Right stick click | | Recentre at the pilot station |
| Triggers | | Point and click on menus |

| SD | SB up | SB middle | SB down |
| --- | --- | --- | --- |
| up ("fly") | QLOITER | QHOVER | FBWA |
| down ("recover") | QLAND | QRTL | QSTABILIZE |

Editor keyboard (Game view focused): W/S throttle, A/D yaw, arrow keys right stick, Q/E = SB up/down, R = SD, T = throttle to middle, H = how-to panel.

## How to work

1. Work only on the stage and step the user names (for example "game-03, step 3.2"). One step per Agent task. Before each task remind the user to commit to Git.
2. Do the steps marked **AI**, and the Editor part of **CHECK**. For **YOU** steps, summarise what the user must do and wait.
3. When a step gives code, create the file from the stage's `references/scripts.md` at exactly the path in its heading, with exactly that content. Do not refactor, rename, merge, reformat or "improve" it. If you think it is wrong, say so and stop.
4. Do not change Project Settings, Player settings, XR Plug-in Management, OpenXR features or Build Profiles. Tell the user the values the step gives; you may read the settings to check them.
5. Create GameObjects, components, Inspector values and references exactly as the step lists them (names, positions, rotations, scales, field values).
6. After each step, quote its **Expect** and **If it fails** and ask for the result. You cannot see the headset, the controllers in the user's hands, or Play mode.
7. Minimal working code: no extra managers, singletons, frameworks or abstraction layers.
8. Never write names or personal data into code, logs or test data. Players are anonymous codes P001 to P999 (P900 and up are test codes).
9. The aircraft's 3D model may be made with AI assistance (owner decision, 2026-11-24): for example an AI assistant writing Blender scripts, or an AI 3D-generation tool whose terms allow research use, publication and redistribution in a game build. It must still meet the step 4.4.2 requirements (real size and measured dimensions of `<REAL_AIRFRAME>`, under 30,000 triangles, each prop and surface a separate object with its origin on the hinge or shaft), the user must review it in Blender and Unity, and the stage 4 Record must say that it is AI-assisted, which tool was used and how. Do not generate the aircraft's sound with AI tools.

## SITL, radio and the study (stages 9 to 13)

Stage 10 swaps the stand-in for real SITL: it replaces `MavLinkBridge.cs` with the real bridge, deletes `Assets/Scripts/GameSim`, and adds `Mav.cs`, `RcLink.cs`, `RcInput.cs` and `VirtualRadioLink.cs`. Stage 11 changes the `VirtualRadio` fields of `MainMenu` and `FlightLogger` to `RcInput`. Lesson values and scores from the stand-in are not valid study data; logs from it carry `param_file=gamesim-...`, logs from SITL `param_file=sitl-...` (stage 12). The tag `game-standin` (stage 10 step 10.1) keeps the stand-in version for demos without SITL.

You (the Assistant) cannot run WSL, MAVProxy, Mission Planner or radio settings: give the user the exact command or menu from the stage skill and ask for the output.
