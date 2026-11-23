---
name: game-08-release
description: Stage 8 of the VR quadplane trainer game - final scene setup, comfort checklist, frame-rate pass with OVR Metrics Tool, bug bash, version number, release APK and Git tag. Activate when the user works on stage 8 or names a step 8.x.
---

# Stage 8: Playable release

Follow the `game-trainer` skill rules. Mostly **YOU** steps; the Assistant checks the scene and lists what to verify. No new code.

Result: a release APK `quadplane-trainer-game-v0.1.0.apk` that anyone can play on a Quest 2 with the controllers, a Git tag, and a written test sheet.

## Step 8.0 (Assistant): look at the project

Check and report: the build profile's scene list has `Game` as the only ticked scene; `Game.unity` has `Mavlink`, `Radio`, `Training` (Flight View, Sitl Reset, Scenario Runner with five lessons, Scenario Visuals), `Logging`, `Debrief`, `MenuCanvas`, `HowToCanvas`, `BannerCanvas`, `PilotStation`, `FpvPanel` (optional), `RadioCanvas`, `DebugCanvas`. List anything missing with the stage that builds it (stages 2 to 7).

## Step 8.1: Start state (AI)

Do: disable `DebugCanvas` (keep it in the scene for testing). Keep `RadioCanvas` with `Show Help` on and place it beside the menu, so a new player sees the controls. Save the scene.

Expect: launching shows the menu with five lessons and `SIMULATOR: connected`, the radio panel with the controls, the aircraft on the pad.

## Step 8.2: Frame-rate pass (YOU)

Do: install **OVR Metrics Tool** on the headset (before starting the game; installing it while an app runs closes that app). Turn on Enable Persistent Overlay, the Basic preset, and Record all captured metrics to csv files. With a normal (non-development) build, play each lesson once, complete, with the FPV panel open and the how-to panel opening and closing; then S5 again for 15 minutes.

Targets: average 72 fps per lesson, never below 70 in a 5 s window, never below 60 for more than a second; App GPU time about 11 ms or less.

If it fails: decide CPU or GPU (App GPU time near 13.9 ms means GPU). GPU: lower the FPV texture or update rate, no shadows, no post-processing, MSAA one level down, Render Scale last. CPU: per-frame allocations (Unity Profiler with a Development Build, `Window > Analysis > Profiler`, target `AndroidProfiler(ADB@127.0.0.1:34999)`). Fallback: FPV panel hidden by default.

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
| P1 | Meta button (system menu) mid-flight, 10 s, resume | Run aborted ("does not count"); no time jump in the log |
| P2 | Headset off 30 s | Same as P1; position at the station unchanged |
| P3 | Headset asleep 5 minutes | App resumes or restarts cleanly |
| P4 | Quit from the system menu mid-lesson | Log complete up to that point |
| G1 | Step outside the boundary mid-flight | Boundary shows; game state intact on return |
| G3 | System recentre (hold the Meta button), seated and standing | Station and panels correct (right stick click fixes it) |
| B1 | Headset battery at 20 percent or lower | Warning does not break the lesson; result logged |
| D1 | 20 runs with different player codes | 20 separate logs, right codes, no overwrites |
| D2 | Pull logs (stage 7 step 7.6) | All files readable |
| F1 | Fresh install (uninstall, reinstall the release APK; pull logs first: uninstalling deletes them) | First launch reaches the menu with no developer action |

Expect: every row passes or has a written workaround; nothing that corrupts a log or breaks a lesson is left.

## Step 8.5: Version, build, tag (YOU)

Do:
1. `Project Settings > Player`: Version `0.1.0`; raise Bundle Version Code by one for every APK you hand out.
2. Development Build off; Build to `Builds/quadplane-trainer-game-v0.1.0.apk`; install it with `adb install -r` and play S1 once more on this exact file.
3. PowerShell in the project:

```powershell
git status
git tag -a game-v0.1 -m "Playable game: simulated autopilot, Touch controllers"
Get-FileHash Builds\quadplane-trainer-game-v0.1.0.apk -Algorithm SHA256
```

4. Keep the APK, its hash and the bug-bash sheet together in two places other than the Unity PC.

Expect: clean `git status` before tagging; the tag exists; the app shows in **Library > Unknown Sources** and starts standalone.

If it fails: `adb install -r` refuses a downgrade: raise the Bundle Version Code. Signature conflict with an older development build: uninstall it first (pull its logs before).

## Stage 8 checkpoint

| # | Test | Pass |
| --- | --- | --- |
| 1 | Launch the release APK, no cable | Menu, five lessons, `SIMULATOR: connected`, radio help |
| 2 | Someone who has not seen the game plays S1 with only the radio panel help | Reaches a result within 15 minutes |
| 3 | All five lessons | Each ends with a result and a debrief |
| 4 | OVR Metrics, S5 | No 5 s window under 70 fps |
| 5 | Logs | Pulled, `check_run.py` all ok |
| 6 | Git | Tag `game-v0.1` |

## Record

Version, Bundle Version Code, tag, APK hash; frame-rate table per lesson; comfort results and the session rule; bug-bash totals and known issues; the second-person test (time, where they got stuck).
