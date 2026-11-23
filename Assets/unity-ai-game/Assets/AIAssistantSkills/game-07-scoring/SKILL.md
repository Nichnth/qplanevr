---
name: game-07-scoring
description: Stage 7 of the VR quadplane trainer game - anonymous player codes, per-run CSV flight logs and runs.csv, metrics, scoring rubric, debrief screen with 3D path replay, collecting the log files on the PC, independent Python check. Activate when the user works on stage 7 or names a step 7.x.
---

# Stage 7: Scoring, logging and debrief

Follow the `game-trainer` skill rules. All code for this stage is in `references/scripts.md`; the log format, metric definitions and rubric are in `references/data-design.md`.

Why: the player needs to see what went wrong right after a lesson, and the logs are the data source for any later evaluation, so their format is fixed now.

Result: one CSV per lesson run (25 Hz samples) plus one row per run in `runs.csv`; a score from 0 to 100 with the three biggest errors; a debrief panel with the flight path and a slider replay; `tools/check_run.py` that recomputes every metric independently.

## Step 7.0 (Assistant): look at the project

Check and report: `Assets/Scripts/Logging/ScenarioEvents.cs`, `Assets/Scripts/Training/ScenarioRunner.cs` and the `MenuCanvas` with **Main Menu** exist, and the runner has five lessons. If not, say so and stop: stage 6 (`game-06-lessons`) builds them.

## Step 7.1: Data design into the repository (YOU)

Do: copy `references/data-design.md` to `docs/data-dictionary.md` in the project repository; commit it (`git add docs/data-dictionary.md`, `git commit -m "Data dictionary v1"`).

Decisions it fixes: one CSV per run plus `runs.csv`; 25 Hz sampling; anonymous codes P001 to P999 only, no names, no group labels in the game; the Python recomputation is authoritative, the in-app score is player feedback. Column names and header keys must never be renamed once real players are logged.

Expect: the file is in the repository.

## Step 7.2: Player code and session (AI)

Do:
1. Create `Assets/Scripts/Logging/Session.cs` and `Assets/Scripts/Logging/SessionPanel.cs` from `references/scripts.md`.
2. On `MenuCanvas` add a TextMeshPro text and four buttons labelled `P+`, `P-`, `S+`, `S-`. Add **Session Panel** to `MenuCanvas`, `Label` = the text, and wire the buttons' **On Click ()** to `ParticipantUp`, `ParticipantDown`, `SessionUp`, `SessionDown`.

Expect: the menu shows `Participant P001   Session 1`; the buttons change it; values survive an app restart.

If it fails: buttons ignore the ray: XR UI setup (stage 6 step 6.7 item "If it fails").

The code-to-person list, if any, stays on paper, never in the app.

## Step 7.3: Flight logger (AI)

Do:
1. Create `Assets/Scripts/Logging/FlightLogger.cs`, `MetricsCalculator.cs` and `ScoreRubric.cs` from `references/scripts.md` (the logger needs the other two to compile).
2. Empty object `Logging` with **Flight Logger**: `Bridge` = `Mavlink`, `Rc` = `Radio`, `Sample Hz` 25, `Param File Version` `gamesim-SITLDefaults`.
3. YOU: `Project Settings > Player > Version` to the app version (for example 0.1.0); it goes into every log.

How it works: the main thread samples at 25 Hz into preallocated memory and formats rows without creating garbage; a background thread writes them to storage once a second. A crash loses about one second. Files go to `<persistent data>/logs/`; the Console prints the folder on Play.

Expect: Play prints `[FlightLogger] log folder: ...`; after one lesson a CSV appears there whose header lines start with `# `, numbers use `.`, and the last line starts with `# end rows=`.

If it fails: no file: no lesson finished a reset (no run started), or `Logging` is disabled. Header but no rows: `Bridge` empty. `realtimeSinceStartupAsDouble` missing: API compatibility level unusual; ask the user.

## Step 7.4: Metrics and score

What is measured (details in `references/data-design.md`): takeoff time, overshoot and drift; hover height and position RMS, largest drift, heading RMS; height lost and time in the transition; cruise height RMS; landing distance from the pad and descent rate at touchdown; stick activity; number and duration of limit violations. Each lesson has its own weights; any metric worse than its "poor" value scores 0, better than "good" scores full. The rubric version is `R0-draft`: guesses, to be calibrated before any formal evaluation.

No separate action: step 7.3 created both files.

## Step 7.5: Debrief (AI, then CHECK)

Do:
1. Create `Assets/Scripts/Logging/DebriefView.cs` from `references/scripts.md`.
2. World-space canvas `DebriefCanvas` (XR UI as the menu, Tracked Device Graphic Raycaster kept) about 2 m in front of `PilotStation`: TextMeshPro `Body` (room for 20 lines), a **Slider** `Scrub`, a small TextMeshPro `ScrubLabel`, and a **Close** button.
3. Under `SitlHome` (the aircraft's parent, at the pad): `ReplayPath` at local (0, 0, 0), rotation 0, scale 1, with a **Line Renderer** (width 0.3, URP Unlit bright material, Use World Space off); `ReplayMarker`, a 0.5 m sphere with collider removed.
4. A separate, always-active empty `Debrief` (not under `DebriefCanvas`) with **Debrief View**: `Logger` = `Logging`, `Panel` = `DebriefCanvas`, `Body`, `Scrub Label`, `Scrub`, `Path` = `ReplayPath`, `Marker` = `ReplayMarker`. Wire Close's **On Click ()** to `DebriefView.Hide`.
5. CHECK: finish S1.

Expect: after the lesson the debrief shows `Score .. / 100`, PASS or FAIL with the reason, up to three main errors with points lost, earlier runs of this player a moment later, and the log file name; the line traces the flight from the pad; dragging the slider moves the marker with matching time, height and mode.

If it fails: never appears: `Debrief View` was put on `DebriefCanvas` (it hides its own object); move it to `Debrief`. Line offset from the flight: `ReplayPath` not under `SitlHome` at the origin. Frame drop when it opens: `Max Points` 1000.

## Step 7.6: Collect the log files (YOU)

The game runs on the PC, so its log files are already on the PC. They are in the `logs` folder inside `%USERPROFILE%\AppData\LocalLow\<Company Name>\Quadplane VR Trainer\` (Company Name from stage 1 step 1.3). The logger prints the exact folder in the Console when it starts. Play mode and the built game use the same folder.

Do: copy them to a dated folder (PowerShell):

```powershell
$LOGS = "$env:USERPROFILE\AppData\LocalLow\<Company Name>\Quadplane VR Trainer\logs"
$dest = "C:\dev\game-logs\$(Get-Date -Format yyyy-MM-dd_HHmm)"
New-Item -ItemType Directory -Force $dest | Out-Null
Copy-Item "$LOGS\*" $dest
Get-ChildItem $dest
```

Expect: the run CSVs and `runs.csv` are listed in the new folder, with the same sizes as in `$LOGS`.

If it fails: the folder does not exist: check the Company Name in Project Settings > Player, or copy the folder path the logger printed in the Console.

## Step 7.7: Validate the metrics (CHECK, then YOU)

Do:
1. Create `Assets/Scripts/Logging/DebugRunDriver.cs` from `references/scripts.md`; add it to `Logging`, `Bridge` = `Mavlink`. Play, right-click its header > **Metrics self-test**.
2. Create `tools/check_run.py` in the repository root from `references/scripts.md` (YOU, or AI if the Assistant can write outside `Assets`). Install Python 3 from python.org if `py --version` fails.
3. Run A (Editor, keyboard): QLOITER hover at about 10 m, wait 10 s. On `DebugRunDriver`: `Run > Scenario Id` S2, `Objective Kinds` one entry `hover`, `Has Target EN` off, `Relative Targets` on, `Alt Offset M` 2. **Start run**, wait 33 s, **End run**.
4. Run B: restart Play. `Scenario Id` S5, objectives `takeoff`, `hover`, `transition`, `cruise`, `landing`; `Relative Targets` off, `Target Alt M` 10, `Cruise Alt M` 40, `Pad EN` (0, 0), `Transition Airspeed Ms` 18. **Start run**; arm in QLOITER and climb to 10 m, **Next objective**, hover 20 s, **Next objective**, throttle about 80 percent and FBWA, wait until airspeed is well above 18 m/s plus 10 s, **Next objective**, cruise 30 s, **Next objective**, QRTL until disarmed, **End run**.
5. PowerShell in the project folder (the Editor's logs are under `%USERPROFILE%\AppData\LocalLow\<company>\<product>\logs`, printed by the logger):

```powershell
$LOGS = "$env:USERPROFILE\AppData\LocalLow\<company>\<product>\logs"
py tools\check_run.py "$LOGS\<run A file>.csv" "$LOGS\runs.csv"
py tools\check_run.py "$LOGS\<run B file>.csv" "$LOGS\runs.csv"
```

Expect: self-test `[Metrics] PASS alt_rms=0.70.. horiz_rms=1.000 heading_rms=7.068 drift=0.000`. Run A: `hover_alt_rms_m` 1.7 to 2.3, heading RMS under 3, horizontal under 0.5 m, `limit_count` 0. Run B: every metric except possibly `smooth_per_s` filled, `land_dist_m` a few metres at most. Both script runs: every line `ok`, exit code 0, fresh rows above 80 percent.

If it fails: self-test FAIL: the metric code was changed; re-create it. Run A out of range: the aircraft was still climbing at Start run. `MISMATCH`: rows dropped (frame hitches) or the origin differs (home not yet known at run start: wait 3 s after Play). The Python values are authoritative.

## Step 7.8: Failsafe check (CHECK)

Do: Build And Run, start a lesson, then end the game hard in the middle of it: in PowerShell `Stop-Process -Name "Quadplane VR Trainer" -Force`. Start the game again, play another lesson, copy the logs (step 7.6), run `check_run.py` on the cut file without the second argument.

Expect: `WARNING: no '# end' footer`, metrics still computed; the next run logs normally.

Commit: `git add -A`, `git commit -m "Stage 7: scoring and debrief"`, `git tag stage-7`.

## Stage 7 checkpoint

| # | Test | Pass |
| --- | --- | --- |
| 1 | Metrics self-test | PASS |
| 2 | Runs A and B with `check_run.py` | All ok, exit 0 |
| 3 | Headset, P900, session 1, S1 to S5 once each | Each shows a debrief with score, errors and path; slider works |
| 4 | Copy the logs (step 7.6) | Five CSVs plus `runs.csv` with five P900 rows, each CSV ends with `# end` |
| 5 | `check_run.py` on the five | All ok |
| 6 | Force-stop during a run | Footer missing, script warns and computes; next run fine |
| 7 | Frame time during a logged run | No new hitches |

## Record

Package name and log path; schema, rubric version, `Param File Version`, app version; run A and B values and largest difference; pull method that worked.
