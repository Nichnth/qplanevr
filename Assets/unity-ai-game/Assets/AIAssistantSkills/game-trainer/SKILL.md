---
name: game-trainer
description: Project rules for the VR quadplane trainer game (Meta Quest 2, Unity 6.3 LTS, OpenXR, Touch controllers, simulated autopilot). Activate for any request in this project and before any stage skill (game-01 to game-08).
---

# VR quadplane trainer game: project rules

## The project

A standalone Meta Quest 2 game that teaches new pilots to fly a quadplane (a VTOL fixed-wing aircraft with four lift motors and a pusher motor). The player stands at a virtual airfield as the ground pilot and flies with the two Touch controllers, which act like a RadioMaster Pocket radio. Four skills are trained: VTOL takeoff, hover, transition to stabilised fixed-wing flight (FBWA), back-transition and VTOL landing. Five lessons, an in-headset how-to panel (no instructor), an FPV panel with HUD, scoring, logs and a debrief.

The flight model is a small **simulated autopilot** inside the app that imitates ArduPlane (QuadPlane) flight modes. Later the owner replaces it with real ArduPilot SITL on a laptop over MAVLink and adds the real radio; the code is built so that this swap changes one file and one folder (section "Later" below).

## The stages, in order

Each stage skill is complete: every instruction and every line of code it needs is in that skill and its `references` folder. Each stage starts with a **Step 0** in which you (the Assistant) look at the project and report what is there; no other document is needed. Stages build on each other in this order:

| Stage skill | Result |
| --- | --- |
| `game-01-project-setup` | Unity project, Quest build, Git, Unity AI. Mostly the user's work |
| `game-02-codec-and-radio` | Touch controllers working as the radio; the data layer the simulator writes into |
| `game-03-simulator` | The simulated autopilot; a placeholder aircraft you can fly |
| `game-04-airfield` | True-scale airfield, pilot station, aircraft model, props, surfaces, sound, visibility aids |
| `game-05-fpv-hud` | FPV camera panel, HUD text, artificial horizon |
| `game-06-lessons` | Five lessons, how-to panel, gates and boxes, main menu |
| `game-07-scoring` | Logs, metrics, score, debrief with replay |
| `game-08-release` | Playable build, comfort and frame-rate pass, tagged APK |

Everything lives in one scene, `Assets/Scenes/Game.unity`.

## Fixed decisions: do not change or suggest replacing

- Unity 6.3 LTS, Universal Render Pipeline, Unity OpenXR plug-in with the Meta Quest Support feature. Never install or enable the Oculus XR Plugin. Do not add the Meta XR SDK packages.
- Standalone Android APK: IL2CPP, ARM64, Vulkan. No PC VR, no Link.
- The simulated autopilot (`Assets/Scripts/GameSim`) is **kinematic**: no Rigidbody, no physics engine, no aerodynamic model. Do not extend it into one. It is temporary by design.
- MAVLink-shaped data goes through `Assets/Scripts/Mavlink/MavCodec.cs` (frozen: message IDs, CRC_EXTRA values, offsets and self-test vectors are checked against the MAVLink definitions) and the stand-in `Assets/Scripts/Mavlink/MavLinkBridge.cs`. Never edit `MavCodec.cs`.
- Git is the version control. No Unity Cloud project linking beyond what Unity AI itself needs, no Unity Version Control.
- English for all UI text.

## Conventions

- Units metres, metres per second, degrees. Unity x = East, y = Up, z = North; the world origin is the landing pad, which is the simulated home.
- Home: latitude -35.363261, longitude 149.165230, altitude 584 m above sea level, take-off heading 353 degrees (the ArduPilot SITL location "CMAC").
- Aircraft rotation: `Quaternion.Euler(-pitch, yaw, -roll)` with MAVLink signs (roll right wing down positive, pitch nose up positive, yaw clockwise from North). Aircraft root: +z nose, +x right wing, +y up.
- RC channels: 1 roll, 2 pitch, 3 throttle, 4 yaw, 7 arm switch, 8 flight-mode slot. Flight-mode numbers: FBWA 5, QSTABILIZE 17, QHOVER 18, QLOITER 19, QLAND 20, QRTL 21.
- Folders: `Assets/Scripts/<Area>/` (`Mavlink`, `Input`, `GameSim`, `Training`, `Logging`), editor scripts in `Assets/Editor`, scenes in `Assets/Scenes`.
- Code comments mention "Phase N" or "SITL": they refer to the later real-autopilot plan. Nothing needs looking up.

## Controller layout (Mode 2, like the radio)

| Control | Radio name | Function |
| --- | --- | --- |
| Left stick up/down | throttle | Latched throttle: it stays where you leave it |
| Left stick click | | Throttle to the middle (holds height in QLOITER and QHOVER) |
| Left stick left/right | rudder | Yaw |
| Right stick | aileron, elevator | Roll; pitch (forward = nose down) |
| A, hold 0.5 s | SA | ARM / DISARM |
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

Editor keyboard (Game view focused): W/S throttle, A/D yaw, arrow keys right stick, Space (hold) = A, Q/E = SB up/down, R = SD, T = throttle to middle, H = how-to panel.

## How to work

1. Work only on the stage and step the user names (for example "game-03, step 3.2"). One step per Agent task. Before each task remind the user to commit to Git.
2. Do the steps marked **AI**, and the Editor part of **CHECK**. For **YOU** steps, summarise what the user must do and wait.
3. When a step gives code, create the file from the stage's `references/scripts.md` at exactly the path in its heading, with exactly that content. Do not refactor, rename, merge, reformat or "improve" it. If you think it is wrong, say so and stop.
4. Do not change Project Settings, Player settings, XR Plug-in Management, OpenXR features or Build Profiles. Tell the user the values the step gives; you may read the settings to check them.
5. Create GameObjects, components, Inspector values and references exactly as the step lists them (names, positions, rotations, scales, field values).
6. After each step, quote its **Expect** and **If it fails** and ask for the result. You cannot see the headset, the controllers in the user's hands, or Play mode.
7. Minimal working code: no extra managers, singletons, frameworks or abstraction layers.
8. Never write names or personal data into code, logs or test data. Players are anonymous codes P001 to P999 (P900 and up are test codes).
9. Do not generate the aircraft's 3D model or its sound with AI tools.

## Later: real autopilot, radio and MAVLink (not part of these stages)

When the game is done, the owner follows the original SITL manuals of the project (phases 3, 4 and 5). In this project that means: replace `Assets/Scripts/Mavlink/MavLinkBridge.cs` with the real network bridge, delete `Assets/Scripts/GameSim`, request servo outputs from SITL into `AircraftSignals`, change the `VirtualRadio` fields of `MainMenu` and `FlightLogger` to the radio reader `RcInput` (or keep the controllers), and re-tune every lesson value on SITL before any study. Lesson values and scores from the simulated autopilot are not valid study data; logs from it carry `param_file=gamesim-...`.
