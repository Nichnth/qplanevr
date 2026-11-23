---
name: game-06-lessons
description: Stage 6 of the VR quadplane trainer game - flight-state detection, automatic reset, scenario framework, the five lessons with their how-to texts, the how-to panel and banner, gates and hover boxes, main menu with link status, app geofence. Activate when the user works on stage 6 or names a step 6.x.
---

# Stage 6: Lessons and the how-to panel

Follow the `game-trainer` skill rules. All code for this stage is in `references/scripts.md`.

Why: this turns the flyable game into five guided lessons that each start disarmed on the pad, walk the player through steps, check limits and end with a pass or fail. The how-to panel replaces an instructor.

Result: under `Assets/Scripts/Training`: `FlightView`, `SitlReset`, `ScenarioDefinition`, `ScenarioRunner`, `HowToPanel`, `HowToToggle`, `ScenarioVisuals`, `MainMenu`; `Assets/Scripts/Logging/ScenarioEvents.cs`; the generator `Assets/Editor/CreateDefaultScenarios.cs` and five lesson assets in `Assets/Scenarios`.

## Step 6.0 (Assistant): look at the project

Check and report: `Game.unity` has `Mavlink` (bridge and simulated autopilot), `Radio`, `SitlHome/Aircraft`, `PilotStation`, the XR Origin with `Main Camera`, and an EventSystem with an **XR UI Input Module**. If the airfield or pilot station is missing, say so and stop: stage 4 (`game-04-airfield`) builds them. The FPV panel (stage 5) is not required.

## Step 6.1: Event contract and flight view (AI, then CHECK)

Do:
1. Create `Assets/Scripts/Logging/ScenarioEvents.cs` and `Assets/Scripts/Training/FlightView.cs` from `references/scripts.md`.
2. Empty object `Training` at the origin; add **Flight View**: `Bridge` = `Mavlink`, `Pad Lat` -35.363261, `Pad Lon` 149.165230, `Takeoff Heading Deg` 353, `Fw Airspeed` 18, `Transition Seconds` 5, `Ground Height` 0.5. (18 is the larger of `Airspeed Min` and `Assist Speed` in the airframe asset; 5 is its `Transition Seconds`. If you changed those, use your values.)
3. CHECK: Play and fly: QLOITER to 10 m, 20 m forward, land, disarm; then 30 m, FBWA with high throttle for 30 s, QLOITER, land. Watch the debug panel line `ext`.

`ScenarioEvents` is how the lessons tell the logger (stage 7) when runs and steps start and end. `FlightView` computes once per frame what every lesson script needs: position relative to the pad (`along` the take-off heading, `right` of it, `up`), on the ground or not, touchdown speed, and whether the transition is complete.

Expect: `ext 3/1` disarmed on the ground, `3/2` hovering, after FBWA `1/2` for some seconds then `4/2`, back to `3/2` in QLOITER.

If it fails: `ext none`: the simulated autopilot is not publishing (stage 3). Fallback: none needed.

## Step 6.2: Automatic reset (AI, then CHECK)

Do:
1. Create `Assets/Scripts/Training/SitlReset.cs` from `references/scripts.md`. Add it to `Training`: `Bridge` = `Mavlink`, `View` = `Training`.
2. CHECK, right-click the component header > **Reset now** with the aircraft (a) disarmed on the pad, (b) landed and disarmed 30 m away, (c) armed and hovering at 10 m.

How it works: if the aircraft is disarmed on the pad, nothing happens. Otherwise it sends a forced disarm, then a reboot; the simulated autopilot pauses 2 s and restarts on the pad. Every lesson starts this way.

Expect: (a) `Reset ok: On the pad. No reset needed.` (b) `Rebooting`, the aircraft back on the pad within a few seconds, `Reset ok: Reset done`. (c) It disarms and falls (a crash message is normal), then as (b).

If it fails: `Restart refused (result 4)`: still armed; `Bridge` is not the object with **Sim Autopilot**. Waits forever: `Pad Lat`/`Pad Lon` on Flight View differ from Sim Autopilot's `Home Lat`/`Home Lon`.

## Step 6.3: Scenario framework (AI)

Do: create `Assets/Scripts/Training/ScenarioDefinition.cs` and `Assets/Scripts/Training/ScenarioRunner.cs` from `references/scripts.md`. Add **Scenario Runner** to `Training`: `View` = `Training`, `Reset` = `Training`. Leave `Scenarios` empty for now.

How a lesson runs: Idle, then Resetting (step 6.2), then Running: steps (arm, select a mode, hold inside a box, fly through a gate, hold a heading, complete the transition, land, disarm) complete in order; limits (height, distance, bank, minimum height in FBWA, touchdown speed, time, allowed modes) warn at 80 percent and fail at 100 percent. Ends Passed, Failed (with a reason) or Aborted (menu, link lost over 3 s, headset off over 2 s). A step not done after its help time opens the how-to panel with a tip.

Expect: compiles; Play starts with no errors.

If it fails: `NullReferenceException` in `OnEnable` or `Begin`: `View` or `Reset` not assigned.

## Step 6.4: The five lessons (AI)

Do:
1. Create `Assets/Editor/CreateDefaultScenarios.cs` from `references/scripts.md`.
2. Menu **Tools > Training > Create default scenarios**.
3. Drag `Assets/Scenarios/S1` to `S5` into the runner's `Scenarios` list in order.

The lessons (all numbers are starting values, editable in the assets; boxes are centre (along, right, up) plus or minus half-size, in metres from the pad):

| Lesson | Steps | Limits |
| --- | --- | --- |
| S1 VTOL take-off | Arm in QLOITER; climb into box (0, 0, 10) +/- (5, 5, 2) for 5 s; select QLAND; land within 8 m at up to 2 m/s; disarm | 25 m high, 30 m away, 30 degrees bank, 240 s |
| S2 Hover | All in QHOVER: arm; hover box (0, 0, 6) +/- (3, 3, 1.5) 10 s; slide 10 m right and back; turn 90 degrees left and back; low hover at 3 m; land within 2.5 m at up to 1.5 m/s; disarm | 15 m, 30 m, 30 degrees, 420 s |
| S3 Transition | Arm; climb to 30 m; face the runway; FBWA; Gate A 200 m out at 40 m; transition complete; Gate B (100, 120, 40); QRTL; automatic landing within 15 m; disarm | 80 m, 300 m, 35 / 50 degrees, at least 15 m in FBWA, 600 s |
| S4 Back-transition | S3's first steps (not scored); approach gate (140, 0, 35); select QLOITER inside the zone; over the pad; land within 3 m at up to 1.5 m/s; disarm | as S3 |
| S5 Complete flight | Take-off, hover in QHOVER, climb, FBWA, Gate A, transition, approach gate, back-transition, over the pad, landing, disarm | as S3, 720 s |

The how-to texts name the switches SA, SB, SD and SE; on the controllers these are A, Y/X, left grip and B (layout in the `game-trainer` skill), and the radio panel shows their positions.

Expect: five assets; S1 has 5 steps, S5 has 12.

If it fails: "exists and was not changed": delete the old assets to regenerate. `FlightView` not found from the Editor folder: an assembly definition is in the way; remove it or add a reference.

## Step 6.5: How-to panel and banner (AI, then CHECK)

Do:
1. Create `Assets/Scripts/Training/HowToPanel.cs` and `Assets/Scripts/Training/HowToToggle.cs` from `references/scripts.md`.
2. `GameObject > XR > UI Canvas` `HowToCanvas`: World Space, Width 600, Height 400, Scale 0.001. Under it **UI > Panel** `Panel` (stretched, dark grey, alpha about 200); under that TextMeshPro `Title` (size 34, bold, top 60 px) and `Body` (size 26, the rest, wrapping on, overflow Truncate).
3. A second world-space canvas `BannerCanvas` (700 x 110, Scale 0.001) with TextMeshPro `BannerText` (size 24, centred) on a dark background, alpha about 150.
4. On `HowToCanvas` add **How To Panel**: `Runner` and `View` = `Training`, `Head` = Main Camera, `Anchor` = `PilotStation`, `Aircraft` = `Aircraft`, `Panel`, `Banner` = `BannerCanvas`, the three texts. Add **How To Toggle**: `Panel` = `HowToCanvas`; leave `Radio Control` empty (B on the right controller and H in the Editor toggle it).
5. CHECK (after step 6.7): run S1 on the headset.

Behaviour: the panel opens with the briefing and each new step, with a tip when stuck, with each warning and with the result; opened automatically it closes after 10 s of flight; opened with B it stays; it moves to the other side if the aircraft is behind it. The banner below the line of sight shows step, arm state, mode, height, airspeed and the last autopilot message.

Expect: before a lesson the banner reads "Choose a lesson in the menu." and the panel is hidden; during S1 it opens left of the pad direction and closes about 10 s after lift-off.

If it fails: blurry text: raise the font size and lower `Distance` to 1.2. Blocks the take-off: `Side Deg` 40. Flips back and forth: raise `Clear Deg` or `Down Deg`.

## Step 6.6: Gates, boxes, pad ring, poles (AI, then CHECK)

Do:
1. Material `TrainingUnlit` (Assets > Create > Material), shader **Universal Render Pipeline/Unlit**, Opaque.
2. Create `Assets/Scripts/Training/ScenarioVisuals.cs` from `references/scripts.md`; add it to `Training`: `Runner`, `View` = `Training`, `Material` = `TrainingUnlit`.
3. CHECK: start S1, fly into the yellow box; start S3, look down the runway for Gate A.

Colours: yellow = the step in progress, green = done, grey = later.

Expect: the 10 m box sits over the pad; the step completes when the aircraft is visibly inside; Gate A stands on the extended centre line 200 m out.

If it fails: box offset or turned: `Takeoff Heading Deg` or pad coordinates differ from the `Field` rotation (353). Gates invisible far away: `Bar Width` 2.

## Step 6.7: Main menu (AI, then CHECK)

Do:
1. Create `Assets/Scripts/Training/MainMenu.cs` from `references/scripts.md`.
2. World-space canvas `MenuCanvas` (700 x 900, Scale 0.001, keep its Tracked Device Graphic Raycaster), 1.5 m in front of `PilotStation`, 30 degrees right of the pad direction, about 1.2 m high, facing the station. Under it `MenuPanel` (UI > Panel) with child `List` (**Vertical Layout Group**, spacing 10, child force expand width on) holding one **UI > Button - TextMeshPro** `ScenarioButton` (height 90, font 30). Directly under `MenuCanvas`: buttons `Restart` and `Abort` (red), and a TextMeshPro `Status` (size 22).
3. Add **Main Menu** to `MenuCanvas`: `Runner`, `View`, `Reset` = `Training`; `Bridge` = `Mavlink`; `Rc Input` = `Radio`; `Menu Panel`, `List Parent` = `List`, `Button Prefab` = `ScenarioButton`, the two buttons, `Status Text`.
4. CHECK: Play in the Editor; on the headset point the controller ray at a lesson and pull the trigger.

Expect: five lessons; status `SIMULATOR: connected`, `DISARMED`, the mode and the distance from the pad, then the radio line; a trigger click starts the lesson.

If it fails: the ray does not hit: Tracked Device Graphic Raycaster on the canvas or XR UI Input Module on the EventSystem missing. Buttons grey: `View` has no bridge.

## Step 6.8: Containment check (CHECK)

Do: start S1, fly 25 m and then 30 m from the pad.

Expect: at 25 m the panel opens with the distance warning and the recovery instruction (SD down, SB middle = QRTL); at 30 m the run fails with the reason.

If it fails: no warning: `Max Distance` differs in the asset, or a warning came less than 8 s earlier.

## Step 6.9: Fly and tune (YOU)

Do: Build And Run. Each lesson twice: once to pass, once failing on purpose (S1 too far, S2 too high, S3 too low in FBWA, S4 land off the pad, S5 abort from the menu). Then let one or two people who have never flown try S1 and S2 with no coaching. Change values only in the assets (`Assets/Scenarios`), and write down each change with date and reason.

Rules of thumb: help that triggers in most runs means rewrite the text first, widen the box second; a limit that fails most first attempts at S1 or S2: widen about 25 percent; a step completed without doing the skill: tighten it.

These values are tuned against the simulated autopilot. Mark them provisional: they must be re-checked if a real autopilot replaces it.

Expect: every run ends Passed, Failed or Aborted with a reason; a novice passes S1 within two or three attempts.

Commit: `git add -A`, `git commit -m "Stage 6: lessons"`, `git tag stage-6`.

## Stage 6 checkpoint

| # | Test | Pass |
| --- | --- | --- |
| 1 | Launch | Five lessons, `SIMULATOR: connected` |
| 2 | S1 to a pass | Reset, briefing, panel closes 10 s after lift-off, "Passed" |
| 3 | Start S1 while hovering away from the pad | Forced disarm, reboot, on the pad, run starts |
| 4 | S2 above 15 m | Warning at 12 m, fail at 15 m with a reason |
| 5 | S3 to a pass | Gates visible, transition detected, QRTL lands, "Passed" |
| 6 | S4 landing 6 m from the pad | Fail "Landed ... from the pad centre" |
| 7 | S5 | A result with a reason |
| 8 | B during a run | Panel opens and closes |
| 9 | Aircraft behind the panel | Panel moves to the other side |
| 10 | Headset off 5 s during a run | "Aborted ... does not count" |

## Record

Flight View values; reset times; lesson value changes with dates; panel distance, angles and auto-close time; checkpoint results.
