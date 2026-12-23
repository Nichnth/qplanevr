---
name: game-03-simulator
description: Stage 3 of the VR quadplane trainer game - the simulated autopilot (SimAirframe, SimAutopilot), a placeholder aircraft driven by AircraftFollower, the telemetry debug panel, and the first flights in the headset over Link. Activate when the user works on stage 3 or names a step 3.x.
---

# Stage 3: The simulated autopilot and the first flight

Follow the `game-trainer` skill rules. All code for this stage is in `references/scripts.md`.

What the simulated autopilot is: a kinematic, mode-based imitation of an ArduPlane QuadPlane. It reads the eight RC channels from `VirtualRadio` as ArduPlane would and writes MAVLink-shaped telemetry into `MavLinkBridge` at 50 Hz. No Rigidbody and no aerodynamics: each flight mode is a few rules (table in step 3.2). It is a stand-in until a real autopilot is connected, so its numbers are approximations.

Result: a placeholder aircraft you can arm, hover, transition to fixed-wing flight and bring home, on the headset, with the controllers.

## Step 3.0 (Assistant): look at the project

Check and report that these exist and compile: `Assets/Scripts/Mavlink/MavCodec.cs`, `Assets/Scripts/Mavlink/MavLinkBridge.cs`, `Assets/Scripts/AircraftSignals.cs`, `Assets/Scripts/Input/VirtualRadio.cs`, and in `Game.unity` the `Radio` object with **Virtual Radio**. If any is missing, say so and stop: stage 2 (`game-02-codec-and-radio`) creates them.

## Step 3.1: `SimAirframe.cs` and the airframe asset (AI)

Do:
1. Create `Assets/Scripts/GameSim/SimAirframe.cs` from `references/scripts.md`.
2. `Assets > Create > Game Sim > Airframe`, save as `Assets/GameSim/SimAirframe_SITLDefaults.asset`. Leave the defaults.

The fields are named after the ArduPilot parameters they stand for (comments in the code); defaults follow ArduPlane's SITL QuadPlane where one exists, the rest are marked "approx.".

Expect: no compile errors; the asset shows its values.

## Step 3.2: `SimAutopilot.cs` (AI)

Do: create `Assets/Scripts/GameSim/SimAutopilot.cs` from `references/scripts.md`.

What it does:

| Behaviour | Rule |
| --- | --- |
| Mode switch | Channel 8 bands select `Flight Modes` slot 1 to 6; acts only when the band changes, so a failsafe mode stays until the player moves a switch |
| Arming | Throttle fully down and yaw held right for 2 s. Refused for 3 s after start, off the ground, in QLAND or QRTL, or with throttle above 5 percent. Throttle down and yaw held left for 2 s disarms, only on the ground |
| QSTABILIZE | Stick = lean angle (30 degrees max), throttle = lift (hover at 50 percent); drifts with the air |
| QHOVER | Lean angle as QSTABILIZE; throttle = climb rate with a hold band around the middle |
| QLOITER | Stick = speed up to 5 m/s; centred = brake and hold position |
| FBWA from a hover | Transition: lift motors hold height until the airspeed reaches 18 m/s ("Transition airspeed wait", "Transition airspeed reached ..."), then fade out over 5 s ("Transition done") |
| FBWA | Right stick = bank (45 degrees) and climb angle, throttle = pusher; turns lose height without back stick; lift motors help below 18 m/s |
| Back to a Q mode | Lift motors on, pusher off, slows at 2 m/s2, holds height |
| QLAND | 1.5 m/s down, 0.5 m/s below 6 m, disarms 2 s after touchdown ("Land complete") |
| QRTL | More than 90 m away in fixed-wing flight: flies home as a plane ("VTOL approach"), then hover flight home and lands as QLAND |
| Radio failsafe | No channels for 1 s while armed: "Radio failsafe", QLAND (QRTL in fixed-wing flight) |
| Ground contact | More than 3 m/s down, 5 m/s along the ground or 35 degrees bank: crash, disarm, aircraft on its side |
| Commands | Disarm (forced value 21196) and reboot (refused while armed; else 2 s pause, then back on the pad with a restarted clock). The lesson reset in stage 6 uses both |

Expect: no compile errors.

If it fails: `MavCodec.CmdComponentArmDisarm` not found: `MavCodec.cs` differs from the stage 2 reference; re-create it. `AircraftSignals` not found: stage 2 step 2.3.

## Step 3.3: Placeholder aircraft and the follower (AI)

Do, in `Game.unity`:
1. Delete the three test cubes from stage 1. Set the `Plane` scale to (50, 1, 50) (500 m by 500 m), position (0, 0, 0).
2. Create an empty `SitlHome` at (0, 0, 0), rotation (0, 0, 0), scale 1. Its +z is North, +x East.
3. Under it an empty `Aircraft` at (0, 0, 0). Under `Aircraft` these primitives, colliders removed:
   - `Body`: Cube, scale (0.3, 0.2, 1.6).
   - `Wing`: Cube, scale (2.4, 0.05, 0.35).
   - `Nose`: Sphere, position (0, 0, 0.9), scale 0.3 (marks the front, +z).
   - `RightTip`: Cube, position (1.2, 0, 0), scale 0.25, red material (marks the right wing, +x).
   - `Fin`: Cube, position (0, 0.25, -0.7), scale (0.05, 0.4, 0.3) (marks up and the tail).
4. Create `Assets/Scripts/Mavlink/AircraftFollower.cs` from `references/scripts.md` and add it to `Aircraft`. Its `Render Delay` default is 0.03 s.
5. Create an empty `Mavlink` at the origin. Add **Mav Link Bridge** and **Sim Autopilot**. On Sim Autopilot: `Bridge` = `Mavlink`, `Radio` = `Radio`, `Airframe` = `SimAirframe_SITLDefaults`. On Aircraft Follower: `Bridge` = `Mavlink`.
6. Move the `XR Origin (XR Rig)` to (0, 0, -12), rotation (0, 0, 0): you stand 12 m south of the aircraft, looking north.

How the follower works: it takes the position and attitude samples from the bridge, converts latitude and longitude to metres from the first position (the pad), and draws the aircraft `Render Delay` seconds in the past, interpolated, so motion stays smooth.

Expect: in the Scene view the aircraft points north (away from the XR Origin) with the red tip on the right.

If it fails: red tip on the left seen from behind: `RightTip` must be at x = +1.2. Aircraft tilted: `SitlHome` or `Aircraft` has a rotation; reset both.

## Step 3.4: The debug panel (AI)

Do:
1. Create `Assets/Scripts/Mavlink/MavDebugPanel.cs` from `references/scripts.md`.
2. World-space canvas `DebugCanvas` as in step 2.6 (Width 700, Height 420, Scale 0.001, Raycaster removed, dark `Back` image), at (-1.2, 1.1, -11), turned to face the XR Origin. Child TextMeshPro `DebugText`, size 18, white.
3. Add **Mav Debug Panel** to `DebugCanvas`: `Bridge` = `Mavlink`, `Follower` = `Aircraft`, `Text` = `DebugText`.
4. Move `RadioCanvas` to (1.2, 1.1, -11), facing the XR Origin.

Expect, Play mode in the Editor: `codec self-test: PASS`, `remote: game simulator (stand-in, no network)`, `HB` about 1, `ATT`, `POS`, `HUD` about 50, `badCRC 0`, `vehicle 1/1  mode 19  disarmed`, `BAT 12600 mV 100 %  HOME yes` (after 3 s), `ext 3/1`, `text: Game simulator started ...`. The aircraft sits on the plane, nose about 7 degrees left of north (heading 353).

If it fails:
1. `link: NO PACKETS YET`: `Sim Autopilot` not on `Mavlink`, disabled, or its `Bridge` empty.
2. Self-test FAIL: `MavCodec.cs` differs from the reference.
3. Aircraft far away or underground: `SitlHome` or `Aircraft` not at the origin.
4. Mode is not 19: SB and SD start up/up, which is slot 1 = QLOITER; check `Flight Modes` in the asset.

## Step 3.5: Sign test with fixed poses (CHECK)

Do: Play. Select `Aircraft`, set `Test Pose` to each value in turn, look in the Game view (camera behind the aircraft, looking north).

| Test pose | Pass if |
| --- | --- |
| RollRight20 | The red right tip is lower than the left tip |
| PitchUp20 | The nose sphere is higher than the tail |
| YawEast90 | The nose points right (east); the fin stays on top |
| Climb10m | The aircraft is 10 m above the plane |
| East10m | It moved right |
| North10m | It moved away |

Set `Test Pose` back to None.

Expect: six passes.

If it fails: check the markers (step 3.3) and that `SitlHome` and the XR Origin have rotation 0 before suspecting code. Never change signs in `SimAutopilot` or `AircraftFollower`: the conversion `Quaternion.Euler(-pitch, yaw, -roll)` is the project convention.

## Step 3.6: Fly in the Editor (CHECK)

Do (Play, Game view focused, keyboard; watch `text:` on the debug panel):
1. Wait 3 s. Mode 19 (QLOITER). Hold S until THR is 0 percent.
2. Hold D (yaw right) for 2 s with THR at 0 percent: `Arming motors`, `ARMED`.
3. Hold W until THR about 70 percent: it climbs. At about 30 m (`up` on the panel) press T: it holds height.
4. Hold W to about 75 percent, press E twice (SB down): FBWA.
5. After 20 s press R (SD down), then Q once (SB middle): QRTL.

Expect:
- Step 3: climbs at about 0.6 m/s at 70 percent; holds within centimetres at 50 percent.
- Step 4: `Transition airspeed wait`, 6 to 9 s later `Transition airspeed reached 18.x`, 5 s later `Transition done`; height roughly held; airspeed about 22 m/s.
- Step 5: turns home; if over 90 m away it flies back as a plane and prints `VTOL approach`, slows, descends over the pad, `Land complete`, `Disarming motors`.

If it fails:
1. `PreArm: AHRS: waiting for home`: wait 3 s after Play.
2. `Arm: Throttle too high`: hold S to 0 percent. `Arm: Mode not armable`: SD is down; press R.
3. No `Transition airspeed reached`: throttle too low to reach 18 m/s; add throttle.
4. Fallback while testing: lower `Assist Speed` in the asset to 13 to make the transition easier; set it back to 18.

## Step 3.7: Fly on the headset (YOU)

Do: Build And Run (headset in Link). Fly step 3.6 with the controllers, then one fixed-wing circuit and QRTL home. Watch the frame rate (Oculus Debug Tool Performance HUD, stage 1 step 1.10).

Expect: the same messages on the debug panel; smooth motion; the radio panel follows every input; 72 fps.

If it fails: controls dead: stage 2 step 2.7. Stutter: check rates near 50 on the debug panel; raise `Render Delay` on `Aircraft` to 0.05. Aircraft hard to see far out: expected with this placeholder; stage 4 adds visibility aids.

## Step 3.8: Failsafe and pause tests (CHECK)

Do (Editor):
1. Hover in QLOITER at 10 m. Untick the **Virtual Radio** component.
2. After the landing, tick it again. If the motors still run, hold the throttle down and yaw left for 2 s.
3. Hover again; untick **Sim Autopilot** for 3 s, tick it again.

Expect:
1. About 1 s later `Radio failsafe`, mode 20 (QLAND); lands and disarms.
2. `Radio failsafe cleared`; the mode stays QLAND until SB or SD moves.
3. The aircraft freezes and then continues (this is how an app pause behaves; stage 6 voids such lesson runs).

If it fails: no failsafe in item 1: `Rc Failsafe Seconds` is 0. Fallback: none needed.

Commit: `git add -A`, `git commit -m "Stage 3: simulated autopilot"`, `git tag stage-3`.

## Stage 3 checkpoint

| # | Test | Pass |
| --- | --- | --- |
| 1 | Debug panel in Play mode | Self-test PASS, rates about 50, HB about 1 |
| 2 | Sign test | Six passes |
| 3 | Headset flight: arm, hover, FBWA transition, QRTL | All messages as in step 3.6, lands at the pad, 72 fps |
| 4 | Radio failsafe | QLAND within about 1 s |

## Record

Any `SimAirframe` value you changed and why; final `Render Delay`; lowest fps seen.
