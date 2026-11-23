---
name: game-10-mavlink
description: Stage 10 of the VR quadplane trainer - swap the stand-in autopilot for real ArduPilot SITL. Replace the stand-in MavLinkBridge with the real UDP bridge, delete GameSim, add RcLink (RC_CHANNELS_OVERRIDE at 50 Hz) fed by the Touch controllers through VirtualRadioLink, SITL flight-mode and arming parameters (trainer.parm), sign test, render delay, failsafe behaviour, lessons on SITL. Activate when the user works on stage 10 or names a step 10.x.
---

# Stage 10: Connect the game to the real simulator

Follow the `game-trainer` skill rules. This stage swaps the stand-in autopilot for real SITL (stage 9). After it, the game flies real ArduPilot. You still fly with the Touch controllers; stage 11 adds the RadioMaster radio.

How it fits together:
- **SITL + MAVProxy** (in WSL, stage 9) send telemetry to UDP `127.0.0.1:14551`.
- **`MavLinkBridge`** (the real one, from this stage) listens on 14551, decodes the messages, and fills the same `MavState` the stand-in filled. All game scripts read from it unchanged.
- **`RcLink`** sends the pilot's eight RC channels to SITL as `RC_CHANNELS_OVERRIDE`, 50 times a second, through the bridge's socket. It stops sending by itself when the game pauses, when SITL goes silent, or when input stops.
- **`VirtualRadioLink`** feeds `RcLink` from the Touch controllers (`VirtualRadio`). Stage 11 replaces it with `RcInput` (the radio).
- `SimAutopilot` and the stand-in bridge are deleted.

All code is in `references/scripts.md`. Compile-checked outside Unity (with stand-ins for Unity classes) on 2026-11-23; not yet run in Unity.

Result: the game shows SITL's aircraft, the controllers fly it, lessons run against SITL.

## Step 10.0 (Assistant): look at the project

Check and report: `Assets/Scripts/Mavlink/MavCodec.cs` and the stand-in `MavLinkBridge.cs` (its first comment says "GAME TRACK STAND-IN"); `Assets/Scripts/GameSim` with `SimAutopilot.cs` and `SimAirframe.cs`; `Game.unity` has `Mavlink` (Mav Link Bridge, Sim Autopilot), `Radio` (Virtual Radio), `SitlHome/Aircraft` (Aircraft Follower), `DebugCanvas` (Mav Debug Panel), `Training`. Stages 4 to 8 are not required, but if `Training` exists the lessons are tested in step 10.10. Also ask the user whether stage 9's checkpoint passed. If the stand-in comment is missing, the swap may already be done: say so and stop.

## Step 10.1: Restore point (YOU)

Do: PowerShell in the project:

```powershell
git add -A
git commit -m "Game with stand-in autopilot, before SITL"
git tag game-standin
```

Why: this stage deletes the stand-in autopilot. `git checkout game-standin` brings the stand-in version back at any time (for example to demo the game without SITL).

## Step 10.2: Send SITL to the game (YOU)

Do: start SITL with an extra output for the game (Ubuntu):

```bash
cd ~/sitl-run
sim_vehicle.py -v ArduPlane -f quadplane -L CMAC --console --map --no-wsl2-network --out 127.0.0.1:14551
```

At the MAVProxy prompt type `output`.

Expect: the list shows `127.0.0.1:14551` (and `127.0.0.1:14550` for Mission Planner).

If it fails (no mirrored networking, stage 9 step 9.2 item 2): WSL then has its own address and Windows is its gateway.
1. In Ubuntu: `ip route show | grep -i default | awk '{ print $3}'` prints the Windows address as seen from WSL, for example `172.24.48.1`.
2. Start SITL without `--no-wsl2-network`, with `--out <that address>:14551`.
3. PowerShell (Admin), once: `New-NetFirewallRule -DisplayName "Quadplane trainer UDP 14551" -Direction Inbound -Protocol UDP -LocalPort 14551 -Action Allow`.
4. The address can change after a Windows restart: check it each time, or get mirrored networking working.

## Step 10.3: Teach the codec one more message (AI)

Why: the bridge asks SITL for `SERVO_OUTPUT_RAW` (message 36: motor and control-surface outputs) so props and surfaces move. The codec must know its checksum value or it drops the message.

Do: in `Assets/Scripts/Mavlink/MavCodec.cs`, in `TryGetInfo`, add this one line directly before `default:`. Change nothing else in the file.

```csharp
            case 36:                  crcExtra = 222; fullLen = 37; return true;   // SERVO_OUTPUT_RAW, stage 10
```

Expect: compiles. In Play mode the debug panel still shows the codec self-test as PASS.

If it fails: self-test FAIL means another line changed. `git diff Assets/Scripts/Mavlink/MavCodec.cs` must show exactly one added line.

## Step 10.4: Swap the autopilot (AI)

Do, in this order, as one task:
1. On `Mavlink`, remove the **Sim Autopilot** component. Keep **Mav Link Bridge**.
2. Delete the folder `Assets/Scripts/GameSim` and the folder `Assets/GameSim` (the airframe asset).
3. Replace the whole content of `Assets/Scripts/Mavlink/MavLinkBridge.cs` with the real bridge from `references/scripts.md`.
4. Create `Assets/Scripts/Mav.cs`, `Assets/Scripts/RcLink.cs`, `Assets/Scripts/RcInput.cs` and `Assets/Scripts/Input/VirtualRadioLink.cs` from `references/scripts.md`.
5. Search all scripts for `SimAutopilot`, `SimPublish`, `SimText`, `SimAck`, `SimCommand` and `SimAirframe`. Report any hit outside the deleted folders.

Expect: Unity compiles with no errors. `Mavlink` shows the bridge fields `Listen Port` 14551, `Rc Link` (empty), `Attitude Hz` 50, `Position Hz` 50, `Vfr Hud Hz` 5, `Ext State Hz` 2, `Servo Hz` 20.

If it fails:
1. An error names one of the `Sim...` names in a file that was not deleted: report the file and line, and stop. Do not edit lesson or logging code to fix it without asking.
2. `The type or namespace 'RcInput' could not be found` in `RcLink.cs`: `RcInput.cs` was not created yet. Item 4 creates all four files.
3. `TMPro` missing: `Window > TextMeshPro > Import TMP Essential Resources`.
4. Fallback: `git checkout game-standin -- .` restores everything; repeat the step.

## Step 10.5: Wire the RC link (AI)

Do:
1. Create an empty GameObject `RC` at the root. Add **Rc Link** and **Rc Input**.
2. **Rc Link**: untick `Own Socket` (the bridge owns the UDP socket), `My Sys Id` 255, `My Comp Id` 190, `Latency Probe` off, `Input` = `RC`.
3. **Rc Input**: `Link` = `RC`. Then **disable** the Rc Input component (untick it). Stage 11 turns it on with the radio.
4. On `Mavlink` (Mav Link Bridge): `Rc Link` = `RC`.
5. On `Radio`: add **Virtual Radio Link**, `Radio` = `Radio`, `Link` = `RC`.
6. On `DebugCanvas`: add a TextMeshPro text `RcStatusText` under the existing debug text, same font and size, 4 lines high. `RC` > Rc Link > `Status Text` = `RcStatusText`.
7. Save the scene.

Expect: no Console errors. Without SITL running, Play shows `NO LINK` and `RC OFF 0` on the new line.

## Step 10.6: First contact (CHECK in the Editor, YOU for SITL)

Do: start SITL as in step 10.2. Wait for the MAVProxy prompt. Check `set streamrate` prints -1 (stage 9 step 9.6). Press Play in Unity (headset in Link or not; the debug panel is enough).

Expect within 10 seconds, on the debug panel:
1. `remote:` shows `127.0.0.1` and a port. `link age` under about 300 ms. `vehicle 1/1`.
2. `HB` about 1.0. `ATT` and `POS` between 45 and 50. `HUD` about 5. `badCRC` 0. `unknown` rising steadily (normal: SITL sends many messages the game does not read).
3. `ack cmd 512 result 0` (or 511), `BAT` with a voltage, `HOME yes` (home is set once SITL has GPS, about 30 s), `ext 3/1`.
4. RC line: `DISARMED`, a mode name (`MANUAL` or `MODE 0` at this point is normal), `RC ON` and a counter rising by about 50 per second.
5. The aircraft stands on the pad in VR.

If it fails, work down the list:
1. `NO PACKETS YET`, every counter 0: nothing arrives. `output` at the MAVProxy prompt must list 14551 at the right address (step 10.2). Only one program can use port 14551: close the Phase 3 or 4 test scenes of the old manuals, other Unity Editors, or Mission Planner if it was set to 14551.
2. `ok` 0 but `v1` rising: SITL talks MAVLink 1. `param set SERIAL0_PROTOCOL 2`, restart SITL.
3. `ATT`/`POS` stuck near 4 or jumping between 4 and 50: MAVProxy is changing rates. Type `set streamrate -1` (stage 9 step 9.6). If Mission Planner is open, set its telemetry rates to -1 or close it.
4. `ack cmd` stays 0: replies do not reach SITL. With NAT networking check the firewall rule (step 10.2).
5. `RC OFF` with a link: `Virtual Radio Link` is missing or disabled on `Radio`, or `Radio` has no **Virtual Radio**.
6. `BAT 0 mV`: SITL has no battery monitor in this setup; harmless. The HUD shows "no data".
7. `HOME no` after a minute: arm once (step 10.8); ArduPilot sets home at the latest then.

## Step 10.7: SITL settings the game depends on (YOU)

Why: SITL must use the same flight-mode switch slots, arming switch and failsafe behaviour the game assumes (`game-trainer`, controller layout). These settings live in a small parameter file in the project, so they are versioned with the game.

Do:
1. In File Explorer, create the folder `C:\dev\quadplane-vr-trainer\sitl\params` and in it a text file `trainer.parm` with exactly:

```
# trainer.parm - SITL settings the trainer game depends on (stage 10)
FLTMODE_CH 8
FLTMODE1 19
FLTMODE2 18
FLTMODE3 5
FLTMODE4 20
FLTMODE5 21
FLTMODE6 17
RC7_OPTION 153
SIM_RC_FAIL 1
```

   - `FLTMODE_CH 8`, `FLTMODE1..6`: channel 8 picks one of six modes: 1 QLOITER, 2 QHOVER, 3 FBWA, 4 QLAND, 5 QRTL, 6 QSTABILIZE. That is the controller mode table.
   - `RC7_OPTION 153`: channel 7 is the arm/disarm switch (high arms, low disarms).
   - `SIM_RC_FAIL 1`: SITL's built-in fake receiver sends nothing. When the game stops sending (pause, quit, crash), SITL declares an RC failsafe and lands (QLAND) instead of falling back to fake stick values that would disarm the aircraft in the air.
2. Stop SITL (Ctrl+C) and start it with the file. `/mnt/c/...` is how WSL sees `C:\`:

```bash
cd ~/sitl-run
sim_vehicle.py -v ArduPlane -f quadplane -L CMAC --console --map --no-wsl2-network --out 127.0.0.1:14551 \
  --add-param-file=/mnt/c/dev/quadplane-vr-trainer/sitl/params/trainer.parm -w
```

3. At the MAVProxy prompt check:

```
param show FLTMODE*
param show RC7_OPTION
param show SIM_RC_FAIL
param show MAV_GCS_SYSID
param show SYSID_MYGCS
param show RC_OVERRIDE_TIME
param show RC_OPTIONS
```

4. Commit: `git add sitl`, `git commit -m "SITL trainer parameters"`.

Expect: the console prints `Adding parameters from ...trainer.parm`. FLTMODE1 to 6 read 19, 18, 5, 20, 21, 17. RC7_OPTION 153. SIM_RC_FAIL 1. Exactly one of `MAV_GCS_SYSID` / `SYSID_MYGCS` exists and reads 255 (the name changed in ArduPilot 4.7). `RC_OVERRIDE_TIME` 3. `RC_OPTIONS` 32.

If it fails:
1. `The parameter file (...) does not exist`: the path is wrong. In Ubuntu, `ls /mnt/c/dev/quadplane-vr-trainer/sitl/params` must list it.
2. Values did not change: `-w` was missing.
3. The GCS ID is not 255: `param set MAV_GCS_SYSID 255` (or `SYSID_MYGCS`), and add that line to `trainer.parm`. SITL ignores overrides from any other ID.
4. `RC_OVERRIDE_TIME` 0, or `RC_OPTIONS` has value 2 included: overrides are switched off. Set `RC_OVERRIDE_TIME 3`; subtract 2 from `RC_OPTIONS` (do not set it to 0: the default 32 is a wanted arming check).
5. Windows saved `trainer.parm.txt`: rename it.

## Step 10.8: Sign test against SITL (CHECK, then YOU)

Why: one wrong sign teaches a wrong reflex. The stand-in passed this test in stage 3; the real data must too.

Do: SITL running (10.7 command), Play, headset in Link (or keyboard in the Game view). Use the controllers or the keyboard (`game-trainer` layout):
1. Mode QLOITER (SD up, SB up). Throttle stick fully down. Hold A for half a second: `ARMED`.
2. Throttle up: climb to about 10 m, then throttle to the middle (left stick click). Climb check: the panel's height rises with the MAVProxy console's altitude, and the aircraft rises in VR.
3. Yaw right until the panel's yaw reads about 90, then centre. Yaw check: the nose points east (+X, right of the pilot station view when facing north) and the aircraft icon on the MAVProxy map points right (east).
4. A short roll right. Roll check: the panel's roll is positive and the right wing dips. The aircraft drifts the same way on the map and in VR.
5. A short pull back on the right stick. Pitch check: the panel's pitch is positive (nose up), and in QLOITER the aircraft moves backwards.
6. Select QLAND (SD down, SB up). It lands and disarms.

Expect: all four checks agree with the map, and the track in VR has the same shape and direction as on the map.

If it fails:
1. The panel numbers are right but the model is mirrored: the model under `Visual` is rotated wrongly (stage 4). Never change `AircraftFollower`'s conversion.
2. Arming is refused: read the newest lines on the RC status (the autopilot names the reason). Throttle must be fully down. In the first minute after SITL start the GPS is not ready: wait. The arm switch must be seen low once after start: let go of A, hold it again.
3. Pull back makes the aircraft move forwards: tick `Pitch Reversed` on `Virtual Radio`, and tell the Assistant (stage 2 step 2.7 item 3).
4. Nothing moves when the sticks move: the RC line shows `RC OFF` (step 10.6 item 5), or MAVProxy holds an old override: type `rc 1 0`, `rc 2 0`, `rc 3 0`, `rc 4 0`, `rc 7 0`, `rc 8 0`.

## Step 10.9: Smoothness (CHECK)

Why: real telemetry arrives with small timing jitter; the follower shows the aircraft a little in the past to hide it.

Do: on `SitlHome/Aircraft` (Aircraft Follower) set `Render Delay` 0.06. Hover and make yaw turns for 30 s while watching `late frames` on the debug panel. If it rose by more than about 5 in 30 s, raise the delay by 0.02 and repeat. If it did not rise at all, lower it by 0.01 and repeat. Keep the smallest value that stays under 5. (The stand-in used 0.03.)

Expect: a value between 0.04 and 0.08 with continuous motion.

If it fails: `late frames` rises constantly even at 0.2: `ATT`/`POS` are low (step 10.6 item 3). Motion hitches only when the Editor loses focus: keep the Game view focused. Fallback: 0.1.

## Step 10.10: Fly and test the failsafe (YOU)

Do:
1. Full flight with the controllers: arm in QLOITER, climb to 20 m, hover, QHOVER, climb to 50 m, FBWA with three quarters throttle, one circuit, QHOVER (back-transition), then QRTL (SD down, SB middle). Wait for landing and disarm.
2. Pause test: hover in QLOITER at 20 m, press the Editor's **Pause** button for 10 s, watch MAVProxy, then unpause.
3. Fixed-wing pause test: the same in FBWA at 80 m or higher.

Expect:
1. Every mode behaves as in the stand-in; the transition completes (in SITL the aircraft may sink more than in the stand-in at low throttle; that is real).
2. Pause: the RC line shows `RC OFF` at once. About 1 s later MAVProxy reports an RC failsafe and QLAND; the aircraft lands where it is. It must **not** disarm in the air. After unpausing, overrides resume; select a mode again with the switches.
3. FBWA: the failsafe changes to CIRCLE, then after 5 s to RTL.

If it fails:
1. The aircraft disarms and falls during the pause: `SIM_RC_FAIL` is not 1 (step 10.7).
2. No failsafe during the pause and the aircraft keeps the last stick positions: `RC_OVERRIDE_TIME` is -1. Set 3.
3. Mode jumps to QSTABILIZE when sending stops: the same cause as item 1.

## Step 10.11: Lessons on SITL (YOU, if stage 6 is done)

Do: from the main menu run S1 (VTOL takeoff) once. Watch the reset at the start: the game sends a reboot to SITL (stage 6 step 6.2), SITL restarts, the link drops for a few seconds and returns.

Expect: `SIMULATOR: connected` again after the reset; the lesson runs and ends with a result; a log file is written (stage 7). Lesson values were tuned on the stand-in, so a lesson may feel harder or easier: stage 12 re-tunes them.

If it fails:
1. The reset never finishes: watch MAVProxy during the reset. If SITL did not reboot, read the reset's failure text on the banner and tell the Assistant.
2. `Link to the simulator lost. This run does not count.` right at the start: the reboot took longer than the lesson's grace time. Start the lesson again once `SIMULATOR: connected` shows.

## Stage 10 checkpoint

| # | Test | Pass |
| --- | --- | --- |
| 1 | Debug panel with SITL running | 45 to 50 Hz `ATT`/`POS`, `badCRC` 0, `HOME yes`, `RC ON` |
| 2 | Sign test (10.8) | All four checks agree with the map |
| 3 | Full flight with the controllers (10.10 item 1) | Lands at home and disarms, no MAVProxy command typed |
| 4 | Pause test | RC failsafe QLAND, no disarm in the air |
| 5 | Git | `git commit -m "Stage 10: real SITL"`, `git tag stage-10` |

## Write down

Render delay; rates seen; NAT or mirrored networking; what the pause tests did; any lesson that felt very different from the stand-in.
