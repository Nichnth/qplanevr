---
name: game-02-codec-and-radio
description: Stage 2 of the VR quadplane trainer game - MAVLink codec, the stand-in MavLinkBridge data layer, AircraftSignals, and VirtualRadio (Touch controllers acting as the RadioMaster radio). Activate when the user works on stage 2 or names a step 2.x.
---

# Stage 2: Data layer and the Touch controllers as the radio

Follow the `game-trainer` skill rules. All code for this stage is in `references/scripts.md`, one heading per file path.

Why this stage: every later script reads aircraft state through `MavLinkBridge` (attitude, position, mode, arm state, messages) and pilot input as eight RC channels. Building both now, before any flying, means the simulator (stage 3) and later the real autopilot and radio plug into the same places.

Result: five scripts, a `Radio` object, a radio panel showing the live switch and stick state in the headset.

## Step 2.0 (Assistant): look at the project

Check and report: the scene `Assets/Scenes/Game.unity` exists and has an XR Origin with Tracking Origin Mode Floor; Package Manager shows Input System, XR Interaction Toolkit, TextMeshPro and Universal RP. If the scene or the XR Origin is missing, say so and stop: stage 1 (`game-01-project-setup`) creates them.

## Step 2.1: Folders and `MavCodec.cs` (AI)

Do: create the folders `Assets/Scripts/Mavlink`, `Assets/Scripts/Input`, `Assets/Scripts/GameSim`, `Assets/GameSim`. Create `Assets/Scripts/Mavlink/MavCodec.cs` from `references/scripts.md`.

The codec encodes and decodes MAVLink 2 frames (checksums, message IDs). The game uses its constants and its self-test; the real network link later uses the rest. It is frozen: never edit it.

Expect: no compile errors.

If it fails: re-create the file from the reference exactly. Fallback: none needed; plain C#.

## Step 2.2: The stand-in `MavLinkBridge.cs` (AI)

Do: create `Assets/Scripts/Mavlink/MavLinkBridge.cs` from `references/scripts.md`.

What it is: the "telemetry mailbox". It holds the latest aircraft state (`MavState`), queues attitude and position samples for the aircraft follower, keeps the last autopilot messages, and passes commands (disarm, reboot) to whoever subscribes to `SimCommand`. In this game the simulated autopilot (stage 3) fills it. Its fields and methods are exactly the ones the real network bridge has, so later scripts never change.

Expect: no compile errors.

If it fails: `MavCodec` not found: step 2.1. Duplicate `MavState` or `MavLinkBridge`: another copy exists in the project; keep only this one. Fallback: none needed.

## Step 2.3: `AircraftSignals.cs` (AI)

Do: create `Assets/Scripts/AircraftSignals.cs` from `references/scripts.md`.

It holds the servo and motor outputs (PWM 1000 to 2000 per output) and the airspeed that the props, control surfaces and sound read in stage 4. Output numbering: 1 aileron, 2 elevator, 3 pusher motor, 4 rudder, 5 to 8 lift motors 1 to 4.

Expect: no compile errors.

## Step 2.4: Stop the thumbsticks from moving the player (CHECK)

Do: in `Game.unity`, under `XR Origin (XR Rig)`, find the child `Locomotion` (it holds Move, Turn, Teleportation, Climb, Gravity and Jump) and **disable** it. Keep the controllers, their rays and the XR Interaction Manager.

Expect: on the headset the thumbsticks no longer move or turn you; the controller rays still show.

If it fails: no `Locomotion` object: search the Hierarchy for components ending in `Provider` (Continuous Move, Snap Turn, Teleportation) and disable them.

## Step 2.5: `VirtualRadio.cs` (AI)

Do: create `Assets/Scripts/Input/VirtualRadio.cs` from `references/scripts.md`. In `Game.unity` create an empty `Radio` object at the origin and add **Virtual Radio**. Leave all fields at their defaults.

What it does: reads the Touch controllers (and the keyboard in the Editor), and produces eight RC channels as a radio would: 1 roll, 2 pitch, 3 throttle, 4 yaw, 5 to 7 unused (65535), 8 the flight-mode slot from switches SB and SD (1165, 1295, 1425 for SD up and SB up, middle, down; 1555, 1685, 1815 for SD down). Layout: see the `game-trainer` skill. Conventions: roll right, throttle up, yaw right and pitch stick back give high PWM. Arming is by stick: throttle fully down and yaw held right for 2 s (left to disarm). The throttle is latched by default because Touch sticks spring back; `Throttle Style` Sprung is the alternative.

Expect: no compile errors; the component shows the bindings and settings in the Inspector.

If it fails: `UnityEngine.InputSystem` not found: Input System package missing. `WasPressedThisFrame` not found: the Input System package is very old; ask the user before updating it.

## Step 2.6: The radio panel (AI)

Do:
1. Create `Assets/Scripts/Input/VirtualRadioPanel.cs` from `references/scripts.md`.
2. `GameObject > XR > UI Canvas`, name it `RadioCanvas`: Render Mode World Space, Width 700, Height 420, Scale (0.001, 0.001, 0.001), position (1.2, 1.1, 1.0), rotation so its front faces the XR Origin (about (0, 50, 0)). Remove its **Tracked Device Graphic Raycaster** (display only).
3. Children: an Image `Back` stretched to fill, black with alpha about 180, Raycast Target off; a **Text - TextMeshPro** `RadioText` stretched with 20 px margins, font size 22, white, Raycast Target off.
4. Add **Virtual Radio Panel** to `RadioCanvas`; assign `Radio` (the `Radio` object) and `Text` (`RadioText`). Leave `Show Help` on.

Expect: in Play mode the panel shows `RADIO (Touch controllers)`, `SB up  SD up (fly)`, `THR 0%`, the RC numbers and the control help.

If it fails: text as boxes: import TMP Essential Resources. Invisible in the headset: scale still 1, or you see its back (turn it 180 degrees).

## Step 2.7: Test the controllers (CHECK in the Editor, YOU on the headset)

Do:
1. Editor: Play, click into the Game view, try W/S, A/D, arrows, Q/E, R, T.
2. Headset: start Link in the headset, press Play in Unity, put the headset on. Try every control of the layout table.

Expect:
- Left stick up raises THR, which stays when released; left stick click sets 50 percent.
- Right stick right raises the first RC number towards 2000; pulling it back raises the second.
- Throttle fully down with yaw held right gives 1000 on the third RC number and 2000 on the fourth (the arming gesture).
- Y and X step SB, the left grip flips SD, and `ch8` follows the mode table.

If it fails:
1. Keyboard works, headset does not: the binding paths do not resolve on your package version. Add a temporary line `Debug.Log("bindings " + leftStick.controls.Count);` at the end of `OnEnable`, press Play with the headset in Link, and read the Console. If it prints 0, replace the bindings in the Inspector with the explicit Oculus Touch control names, for example `<XRController>{LeftHand}/thumbstick`, `<XRController>{RightHand}/primaryButton`, `<XRController>{LeftHand}/gripPressed`, `<XRController>{LeftHand}/thumbstickClicked`. Remove the log line afterwards.
2. You still move or turn: step 2.4 is incomplete.
3. Pitch the wrong way round for you: tick `Pitch Reversed`. Do not reverse the other axes.
4. Fallback: `Throttle Style` Sprung, and keep testing with the keyboard until the bindings work.

Commit: `git add -A`, `git commit -m "Stage 2: codec, data layer, virtual radio"`, `git tag stage-2`.

## Stage 2 checkpoint

| # | Test | Pass |
| --- | --- | --- |
| 1 | Console | No errors |
| 2 | Headset: every control | Radio panel reacts as in step 2.7 |
| 3 | Headset: thumbsticks | No locomotion |

## Record

Throttle style, any binding paths you changed, `Pitch Reversed`.
