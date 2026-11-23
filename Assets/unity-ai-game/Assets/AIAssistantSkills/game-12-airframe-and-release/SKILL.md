---
name: game-12-airframe-and-release
description: Stage 12 of the VR quadplane trainer - one-click SITL launcher, loading the real airframe's flight-rule parameters into SITL, checking FlightView values against SITL, re-tuning the five lessons and the metrics on SITL, operator guide, bug bash on SITL, release v1.0. Activate when the user works on stage 12 or names a step 12.x.
---

# Stage 12: Real airframe rules, re-tuned lessons, release 1.0

Follow the `game-trainer` skill rules. Stages 10 and 11 must be done: the game flies SITL with the radio.

Why this stage: every lesson value (boxes, limits, times) and the score were tuned against the stand-in autopilot. SITL flies differently (for example it sinks more during transition at low throttle), so they must be checked again. The study (stage 13) needs one frozen build, a frozen parameter set and a one-click start that someone else can follow.

Result: `sitl\start_sitl.cmd` starts the simulator with one double-click; SITL uses the real aircraft's flight rules where possible; lessons re-tuned; release `v1.0` with an operator guide.

## Step 12.0 (Assistant): look at the project

Check and report: the real bridge (no "GAME TRACK STAND-IN" comment in `MavLinkBridge.cs`), `RC` with **Rc Input** enabled, `sitl/params/trainer.parm`, `Training` with five lessons, `Logging` with **Flight Logger**. Missing parts: name the stage that builds them (10, 11, 6, 7).

## Step 12.1: One-click SITL start (YOU, or AI if the Assistant can write outside `Assets`)

Do:
1. Add one line to the project's `.gitattributes` (Linux scripts must keep Linux line endings):

```gitattributes
*.sh text eol=lf
```

2. Create `sitl/start_sitl.sh` in the repository:

```bash
#!/usr/bin/env bash
# Starts ArduPilot SITL for the VR quadplane trainer (game stage 12).
# Windows: double-click sitl\start_sitl.cmd.  WSL: bash -l /mnt/c/dev/quadplane-vr-trainer/sitl/start_sitl.sh
set -e
PARAMS=/mnt/c/dev/quadplane-vr-trainer/sitl/params
FILES=()
if [ -f "$PARAMS/real_subset.parm" ]; then FILES+=("--add-param-file=$PARAMS/real_subset.parm"); fi
FILES+=("--add-param-file=$PARAMS/trainer.parm")
mkdir -p ~/sitl-run
cd ~/sitl-run
echo "set streamrate -1" > ~/.mavinit.scr
exec sim_vehicle.py -v ArduPlane -f quadplane -L CMAC --console --map --no-wsl2-network \
  --out 127.0.0.1:14551 "${FILES[@]}" -w
```

3. Create `sitl/start_sitl.cmd`:

```bat
@echo off
rem Starts SITL in WSL for the VR quadplane trainer (game stage 12).
wsl -d Ubuntu-22.04 bash -l /mnt/c/dev/quadplane-vr-trainer/sitl/start_sitl.sh
pause
```

4. Double-click `sitl\start_sitl.cmd`.
5. Commit: `git add -A`, `git commit -m "SITL launcher"`.

How it works: `-w` with the parameter files means every start begins from the same known parameters: the frame defaults, then the real aircraft's subset (if present, step 12.2), then `trainer.parm` (which wins). Changes typed into MAVProxy during a session are gone at the next start, on purpose.

Expect: a terminal window opens, then the console and map windows. `Adding parameters from` appears once per file. Start the game: `SIMULATOR: connected`.

If it fails:
1. `$'\r': command not found`: the `.sh` file has Windows line endings. In Ubuntu: `sed -i 's/\r$//' /mnt/c/dev/quadplane-vr-trainer/sitl/start_sitl.sh`. Item 1 prevents it for future checkouts.
2. `sim_vehicle.py: command not found`: `bash -l` did not load the profile. Check the distribution name in the `.cmd` matches `wsl -l -v`.
3. The window closes at once: run the `wsl ...` line by hand in PowerShell to read the error.
4. No mirrored networking: replace `--no-wsl2-network --out 127.0.0.1:14551` with the NAT address from stage 10 step 10.2.

## Step 12.2: The real aircraft's flight rules (YOU, optional: needs the real aircraft)

Why: the trainee should meet the same modes, limits and speeds as on the real quadplane. Honest limit: SITL's QuadPlane is a generic model. Real parameters make the **rules** match (modes, limits, speeds, failsafes), not the **physics**.

Do:
1. Safety: props off, on the bench. Connect Mission Planner to the real autopilot (USB). CONFIG > Full Parameter List > **Save to file**: `<aircraft>_<date>_full.param`. Also write down its firmware version, the transmitter's mode-switch layout, the arming method its pilots use. Never publish this file without the owner's agreement.
2. Copy only how the aircraft is meant to be flown. In Ubuntu, in the folder with the file:

```bash
grep -E '^(FLTMODE[1-6]|INITIAL_MODE|ARMING_RUDDER|ROLL_LIMIT_DEG|LIM_ROLL_CD|PTCH_LIM_|LIM_PITCH_|AIRSPEED_(MIN|MAX|CRUISE)|ARSPD_FBW_|TRIM_ARSPD_CM|THR_MAX|TRIM_THROTTLE|Q_OPTIONS|Q_ASSIST_|Q_RTL_|Q_A_ANGLE_MAX|Q_ANGLE_MAX|Q_TRANSITION_MS|Q_TRANS_DECEL|Q_LAND_FINAL_|Q_WP_SP|RTL_ALTITUDE|ALT_HOLD_RTL|RTL_RADIUS|THR_FAILSAFE|THR_FS_VALUE|FS_SHORT_|FS_LONG_)' \
  "<aircraft>_<date>_full.param" > real_subset.parm
wc -l real_subset.parm
```

3. Open `real_subset.parm` and go through it line by line. Remove anything you do not understand. Never copy: sensor calibrations (`INS_*`, `COMPASS_*`, `BARO*`, `GPS*`, `ARSPD_TYPE/RATIO/OFFSET`), board and port settings (`BRD_*`, `SERIAL*`, `MAV_*`, `SYSID_*`), `ARMING_CHECK`/`ARMING_SKIPCHK`, `BATT*`, motor layout (`SERVOn_*`, `Q_FRAME_*`, `Q_M_*`), radio calibration (`RCn_MIN/MAX/TRIM`, `RCMAP_*`, `RC_OPTIONS`, `RC_OVERRIDE_TIME`), controller gains (`Q_A_*` except `Q_A_ANGLE_MAX`, `Q_P_*`, `RLL*`, `PTCH*`, `TECS_*`, `NAVL1_*`, `EK3_*`), `SIM_*`. Gains are fitted to the real aircraft's mass and motors; in the generic SITL model they cause wobble or sagging.
4. If the real aircraft uses a different mode layout than the game's table, do not copy its `FLTMODE` lines: the game's switch table and lesson texts depend on `trainer.parm`'s slots (it overrides them anyway).
5. Save it as `sitl/params/real_subset.parm` in the repository. Start with `sitl\start_sitl.cmd` (it picks the file up).
6. Fly the stage 11 checkpoint flight. Note differences: transition speed, when the lift motors stop helping, landing descent, bank limits.

Expect: a file of a few dozen lines; stable flight with the real rules.

If it fails:
1. SITL stops with a parameter error at start: the console names the line (an unknown name from another firmware version). Delete or translate it (ArduPilot's parameter rename page).
2. Wobble in hover or cruise: a gain slipped through. Remove lines containing `Q_A_` (except `Q_A_ANGLE_MAX`), `_RATE_`, `_P`, `_I`, `_D`, `2SRV`, `TECS`, `FLT`.
3. Transition never completes: the real airspeeds are outside what the generic model can fly. Remove the absolute airspeed lines, keep `Q_ASSIST_SPEED` relative to `AIRSPEED_MIN`, and note it as a fidelity limit.
4. Cannot arm: a copied option needs hardware SITL lacks. Read the status line and remove that parameter.
5. Find a bad line by halving: test with the first half of the file, then the second.
6. No access to the aircraft: skip this step. The study report then describes the trainer as a generic QuadPlane.

## Step 12.3: Record the parameter set (YOU)

Do: SITL running from the launcher. At the MAVProxy prompt:

```
param save /mnt/c/dev/quadplane-vr-trainer/sitl/params/quadplane_trainer_<date>.param
```

Then commit (`git add sitl`, `git commit -m "SITL parameters <date>"`) with the ArduPilot commit (stage 9 step 9.8) in the message.

Expect: a text file of several hundred lines in the repository. It is a record to compare against (`param diff`, or Mission Planner's Compare Params), not a file to load: the launcher's two small files reproduce the setup.

## Step 12.4: Check the flight-state values against SITL (YOU, then AI)

Why: `FlightView` decides when a transition counts as complete from two SITL values. They must match the loaded parameters.

Do (YOU, MAVProxy prompt): `param show AIRSPEED_MIN`, `param show ARSPD_FBW_MIN`, `param show Q_ASSIST_SPEED`, `param show Q_TRANSITION_MS`. Compute `fwAirspeed` = the larger of `AIRSPEED_MIN` (or `ARSPD_FBW_MIN` on older firmware) and `Q_ASSIST_SPEED`, and `transitionSeconds` = `Q_TRANSITION_MS` / 1000.

Do (AI): on `Training` > Flight View set `Fw Airspeed` and `Transition Seconds` to those two numbers.

Expect: SITL defaults give 18 and 5 (the values already set). With a real subset loaded they may differ.

## Step 12.5: Param version in the logs (YOU, then AI)

Do: PowerShell in the project: `git log -1 --format=%h -- sitl/params`. On `Logging` > Flight Logger set `Param File Version` to `sitl-<that hash>` (it was `gamesim-SITLDefaults`).

Why: every log now says which parameters produced it. Logs with `gamesim-...` came from the stand-in and are not valid study data.

Expect: the next run's CSV header has `param_file=sitl-...`.

## Step 12.6: Re-tune the lessons on SITL (YOU)

Do: like stage 6 step 6.9, now against SITL with the radio. Each lesson twice: once to pass, once failing on purpose (S1 too far, S2 too high, S3 too low in FBWA, S4 land off the pad, S5 abort from the menu). Then let one or two people who have never flown try S1 and S2 with no coaching. Change values only in the assets (`Assets/Scenarios`) and write down each change with date and reason.

Rules of thumb: help that triggers in most runs: rewrite the text first, widen the box second. A limit that fails most first attempts at S1 or S2: widen about 25 percent. A step completed without doing the skill: tighten it. Transition height loss in SITL is larger than in the stand-in: check S3's minimum height in FBWA first.

Expect: every run ends Passed, Failed or Aborted with a reason; a novice passes S1 within two or three attempts.

## Step 12.7: Validate the metrics on SITL (CHECK, then YOU)

Do: repeat stage 7 step 7.7 (run A and run B with `DebugRunDriver`, then `tools\check_run.py` on both CSVs), flying SITL with the radio instead of the keyboard.

Expect: the same pass criteria as stage 7 step 7.7: every line `ok`, exit code 0, fresh rows above 80 percent.

If it fails: `MISMATCH` or few fresh rows: check the debug panel rates (45 to 50 Hz) and the render delay (stage 10 step 10.9). The Python values are authoritative.

## Step 12.8: Operator guide (YOU)

Why: in the study someone else may run the sessions. The checkpoint test is that a second person sets up and flies with only this page.

Do: write `docs/operator-guide.md` (one page) with these sections, filled in for your setup:
1. **Before the session:** PC on power, headset charged, radio charged and on model `VRSIM` (RF off), radio cable in the data port.
2. **Start:** Meta Horizon Link app on the PC; headset into Link (Quick Settings > Link); double-click `sitl\start_sitl.cmd` and wait for the map; start `Quadplane VR Trainer.exe` from the release folder; menu shows `SIMULATOR: connected` and the `RC` line.
3. **Player:** enter the player code (`P001` to `P999`) in the session panel. Never a name.
4. **During:** the stop rule (anyone feeling unwell stops at once), breaks every 20 minutes, how to recentre (right stick click).
5. **After:** quit the game, close the SITL window, copy the logs (stage 7 step 7.6), check `runs.csv` has a row for every run.
6. **When something fails:** `SIMULATOR: no data yet` (start SITL), `RADIO: not found` (replug, choose Joystick on the radio), black headset (restart Link).

Expect: a second person, with only this page, starts everything and flies S1 within 15 minutes.

## Step 12.9: Bug bash on SITL and release 1.0 (YOU)

Do:
1. Run stage 8's bug bash again (step 8.4 rows S1 to S11, P1 to P4, L1, D1, D2, F1) with SITL and the radio. Add:

| ID | Test | Expected |
| --- | --- | --- |
| R1 | Start the game before SITL | `SIMULATOR: no data yet. Is SITL running?`, then connects when SITL starts |
| R2 | Close the SITL window mid-lesson | Run aborted "Link to the simulator lost", no crash |
| R3 | Unplug the radio mid-hover | `RC OFF`, SITL lands (QLAND), log keeps going |
| R4 | Restart SITL, start a lesson | Reset works, lesson runs |

2. Frame rate as in stage 8 step 8.2 (SITL now runs on the same PC: check the target still holds).
3. Version `1.0.0` in Player settings. Build to `Builds\quadplane-trainer-v1.0.0` (Development Build off). Then PowerShell:

```powershell
git status
git tag -a v1.0 -m "Trainer v1.0: SITL, radio, re-tuned lessons"
Compress-Archive Builds\quadplane-trainer-v1.0.0\* Builds\quadplane-trainer-v1.0.0.zip
Get-FileHash Builds\quadplane-trainer-v1.0.0.zip -Algorithm SHA256
```

4. Keep the zip, its hash, `sitl/params`, the operator guide and the bug-bash sheet together in two places other than this PC.

Expect: every bug-bash row passes or has a written workaround; clean `git status`; tag `v1.0` exists.

## Stage 12 checkpoint

| # | Test | Pass |
| --- | --- | --- |
| 1 | Double-click `sitl\start_sitl.cmd` from a cold start | SITL runs with the files loaded |
| 2 | Second person with only the operator guide | Flies S1 within 15 minutes |
| 3 | All five lessons on SITL with the radio | Each ends with a result and a debrief; CSV logs with `param_file=sitl-...` |
| 4 | `check_run.py` on SITL runs | All `ok` |
| 5 | Git | Tag `v1.0`; release zip and hash stored twice |

From here on the build, `sitl/params` and the scoring rubric are frozen for the study (stage 13).

## Write down

ArduPilot commit; whether a real subset is loaded and which aircraft; Flight View values; every lesson value change with date and reason; bug-bash totals; v1.0 hash.
