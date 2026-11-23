---
name: game-08-release
description: Stage 8 of the VR quadplane trainer game - final scene setup, comfort checklist, frame-rate pass with the Oculus Debug Tool, bug bash, version number, zipped Windows release and Git tag. Activate when the user works on stage 8 or names a step 8.x.
---

# Stage 8: Playable release

Follow the `game-trainer` skill rules. Mostly **YOU** steps; the Assistant checks the scene and lists what to verify. No new code.

Result: a release `quadplane-trainer-game-v0.1.0.zip` (the Windows game folder) that anyone can play on a Link-capable PC with a Quest 2 and its controllers, a Git tag, and a written test sheet.

## Step 8.0 (Assistant): look at the project

Check and report: the build profile's scene list has `Game` as the only ticked scene; `Game.unity` has `Mavlink`, `Radio`, `Training` (Flight View, Sitl Reset, Scenario Runner with five lessons, Scenario Visuals), `Logging`, `Debrief`, `MenuCanvas`, `HowToCanvas`, `BannerCanvas`, `PilotStation`, `FpvPanel` (optional), `RadioCanvas`, `DebugCanvas`. List anything missing with the stage that builds it (stages 2 to 7).

## Step 8.1: Start state (AI)

Do: disable `DebugCanvas` (keep it in the scene for testing). Keep `RadioCanvas` with `Show Help` on and place it beside the menu, so a new player sees the controls. Save the scene.

Expect: launching shows the menu with five lessons and `SIMULATOR: connected`, the radio panel with the controls, the aircraft on the pad.

## Step 8.2: Frame-rate pass (YOU)

Do: open the Oculus Debug Tool (`C:\Program Files\Oculus\Support\oculus-diagnostics\OculusDebugTool.exe`) and set **Performance HUD** to **Performance Summary**; for GPU time switch it to **Application Render Timing**. Keep the `FpsLogger` lines in `Player.log` as the written record. With Development Build off, Build And Run, headset in Link, play each lesson once, complete, with the FPV panel open and the how-to panel opening and closing; then S5 again for 15 minutes.

Targets: average 72 fps per lesson, never below 70 in a 5 s window, never below 60 for more than a second, no dropped frames counting up steadily; App GPU time about 11 ms or less.

If it fails: decide CPU or GPU (App GPU time near 13.9 ms means GPU). GPU: lower the FPV texture or update rate, no shadows, no post-processing, MSAA one level down, Render Scale last. CPU: per-frame allocations (Unity Profiler: Development Build with **Autoconnect Profiler** ticked, `Window > Analysis > Profiler`, the running game is listed as the target). Air Link stutter is not the game: test on the cable. Fallback: FPV panel hidden by default.

## Step 8.3: Comfort checklist (YOU)

Tick each while playing all five lessons:

| # | Check |
| --- | --- |
| 1 | Frame rate holds (step 8.2) |
| 2 | The view moves only when your head moves: nothing moves or shakes the XR Origin during flight, crash, reset or lesson change |
| 3 | Resets and lesson changes do not slide the world |
| 4 | Works seated and standing; recentring works in both |
| 5 | The same control always does the same thing |
| 6 | The FPV panel is a panel, never the whole view, world-anchored, closable |
| 7 | How-to panel, HUD and menu do not follow the head rigidly |
| 8 | The aircraft stays mostly below about 45 degrees elevation |
| 9 | The smallest text is readable from the pilot station without leaning |
| 10 | Sound is at a moderate level, nothing loud on reset |

Lines 2, 3 and 6 are release blockers. Set a session rule (for example a break every 20 minutes) and stop at once if a player feels unwell.

## Step 8.4: Bug bash (YOU)

Do: in a spreadsheet (columns ID, Test, Expected, Result, Notes, Fixed in commit), run:

| ID | Test | Expected |
| --- | --- | --- |
| S1-S5 | Each lesson to a pass | Score, debrief, CSV log |
| S6-S10 | Each lesson failed on purpose | Fail with a reason; next reset works |
| S11 | All five back to back without restarting | Same start state each time |
| C1 | Controllers asleep (put them down 30 s) mid-hover | Radio panel freezes; game does not crash; wake them and continue |
| P1 | Meta button (Link menu) mid-flight, 10 s, resume | Run aborted ("does not count"); no time jump in the log |
| P2 | Headset off 30 s | Same as P1; position at the station unchanged |
| P3 | Headset asleep 5 minutes | Link reconnects and the game shows again, or the game restarts cleanly |
| P4 | Close the game (Alt+F4 on the PC) mid-lesson | Log complete up to that point |
| L1 | Unplug the Link cable mid-flight for 10 s, plug it back, restart Link | Game does not crash; the run is aborted or continues; next lesson works |
| G1 | Step outside the boundary mid-flight | Boundary shows; game state intact on return |
| G3 | System recentre (hold the Meta button), seated and standing | Station and panels correct (right stick click fixes it) |
| B1 | Headset battery at 20 percent or lower | Warning does not break the lesson; result logged |
| D1 | 20 runs with different player codes | 20 separate logs, right codes, no overwrites |
| D2 | Copy logs (stage 7 step 7.6) | All files readable |
| F1 | Unzip the release zip into a new folder (ideally on another Link-capable PC without Unity), start Link, start the `.exe` | Reaches the menu with no developer action |

Expect: every row passes or has a written workaround; nothing that corrupts a log or breaks a lesson is left.

## Step 8.5: Version, build, tag (YOU)

Do:
1. `Project Settings > Player`: Version `0.1.0`. Raise it for every release you hand out.
2. Development Build off. In **File > Build Profiles** (Windows) press **Build** and choose a new folder `Builds\quadplane-trainer-game-v0.1.0`. Start the `.exe` in that folder with Link running and play S1 once more on this exact build.
3. PowerShell in the project:

```powershell
git status
git tag -a game-v0.1 -m "Playable game: simulated autopilot, Touch controllers"
Compress-Archive Builds\quadplane-trainer-game-v0.1.0\* Builds\quadplane-trainer-game-v0.1.0.zip
Get-FileHash Builds\quadplane-trainer-game-v0.1.0.zip -Algorithm SHA256
```

4. Keep the zip, its hash and the bug-bash sheet together in two places other than this PC.

Expect: clean `git status` before tagging; the tag exists; the zip unpacks and the game starts from it (bug-bash row F1).

If it fails: Windows blocks the `.exe` from the zip ("Windows protected your PC"): **More info > Run anyway**, or right-click the zip > Properties > **Unblock** before unpacking. The game shows on the PC monitor but not in the headset: Link is not running or not the active OpenXR runtime (stage 1 step 1.9).

## Stage 8 checkpoint

| # | Test | Pass |
| --- | --- | --- |
| 1 | Start the release `.exe` with Link running | Menu, five lessons, `SIMULATOR: connected`, radio help |
| 2 | Someone who has not seen the game plays S1 with only the radio panel help | Reaches a result within 15 minutes |
| 3 | All five lessons | Each ends with a result and a debrief |
| 4 | Oculus Debug Tool HUD and `FpsLogger`, S5 | No 5 s window under 70 fps |
| 5 | Logs | Copied, `check_run.py` all ok |
| 6 | Git | Tag `game-v0.1` |

## Record

Version, tag, zip hash, graphics card and Link type (cable or Air Link); frame-rate table per lesson; comfort results and the session rule; bug-bash totals and known issues; the second-person test (time, where they got stuck).
