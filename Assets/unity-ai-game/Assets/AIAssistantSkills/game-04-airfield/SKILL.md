---
name: game-04-airfield
description: Stage 4 of the VR quadplane trainer game - render and performance settings, true-scale airfield, pilot station with recentering, placeholder aircraft model, spinning props, moving control surfaces, motor and wind sound, visibility aids and the 150 m readability test. Activate when the user works on stage 4 or names a step 4.x.
---

# Stage 4: Airfield and ground pilot view

Follow the `game-trainer` skill rules. All code for this stage is in `references/scripts.md`.

Why: line-of-sight flying is judged from size, distance, ground detail, sound and the aircraft's shape. Everything here reads only the aircraft root transform (moved by `AircraftFollower`) and `AircraftSignals` (filled by the simulated autopilot), so it keeps working when a real autopilot replaces the simulator.

Result: a 2 km by 2 km airfield with pad, runway and landmarks, a fixed pilot station, a two-colour aircraft with props, surfaces, sound, lights and a shadow, at 72 fps.

## Step 4.0 (Assistant): look at the project

Check and report that `Game.unity` contains `Mavlink` (with **Mav Link Bridge** and **Sim Autopilot**), `Radio`, `SitlHome/Aircraft` with **Aircraft Follower**, and that `Assets/Scripts/AircraftSignals.cs` exists. If not, say so and stop: stage 3 (`game-03-simulator`) builds them.

## Step 4.1: Frame-rate logger and render settings

### 4.1.1 Frame-rate logger (AI)

Do: create `Assets/Scripts/FpsLogger.cs` from `references/scripts.md`; add it to `Mavlink`. Build And Run (headset in Link) and watch `Player.log` (stage 1 step 1.10, "Where the game writes its messages").

Expect: every 5 s `FPS avg 72.x, worst frame about 14 ms`. Write this baseline down.

If it fails: no lines: the scene in the build is not `Game`. Below 72 already: do 4.1.2 to 4.1.4 first.

### 4.1.2 Render settings (YOU)

Do:
1. `Project Settings > XR Plug-in Management > OpenXR`, Windows tab: Render Mode **Single Pass Instanced**; Depth Submission Mode **Depth 16 bit** (if distant ground markings flicker later, use **Depth 24 bit**).
2. URP asset of the Windows quality level (stage 1 step 1.6): MSAA 4x, HDR off, Render Scale 1, Depth Texture off, Opaque Texture off, main light shadows off, additional lights Disabled.
3. `Main Camera` under the XR Origin: Post Processing off.
4. Every texture you add: mipmaps on, Max Size 1024 (2048 at most).

Expect: both eyes render, smoother edges, fps equal or better than the baseline.

If it fails: one eye black: a non-URP shader; use URP Lit, Simple Lit or Unlit materials only.

### 4.1.3 (Not used)

Fixed foveated rendering is a feature for games that run on the headset itself. This game runs on the PC, so there is nothing to do here.

### 4.1.4 Budget (YOU)

Write down the targets: 72 fps with no 5 s window under 70; 100 draw calls or fewer; 150,000 triangles or fewer (aircraft 30,000); one light, no real-time shadows.

## Step 4.2: The airfield (AI)

### 4.2.1 Ground

Do: rename the stage-3 `Plane` to `Ground`, position (0, 0, 0), scale (200, 1, 200) (2 km square). Give it a material with a visible grass or dirt texture, tiling (500, 500) (one tile about 4 m). Main Camera Far clipping plane at least 2000.

Expect: ground to the horizon with visible detail near the feet.

If it fails: shimmering far away: mipmaps off on the texture, or set its Aniso Level to 4. Fallback: plain colour with a 10 m grid texture.

### 4.2.2 Field, pad and runway

Do: empty `Field` at (0, 0, 0), rotation (0, 353, 0) (the take-off heading). Children (colliders removed, marked Static):

| Object | Primitive | Local position | Local scale | Notes |
| --- | --- | --- | --- | --- |
| `Pad` | Cube | (0, 0.005, 0) | (5, 0.01, 5) | Light grey, an "H" or arrow pointing to +z |
| `Runway` | Cube | (0, 0.004, 100) | (10, 0.01, 300) | Dark grey |
| `CentreLine` | Cube | (0, 0.008, 100) | (0.3, 0.01, 300) | White |

Expect: the aircraft sits in the middle of the pad, pointing along the centre line.

If it fails: the aircraft points across the runway: `Field` rotation is not 353 or `SitlHome` was rotated (it must stay at rotation 0). Flicker where pad meets ground: raise them 1 to 2 cm.

### 4.2.3 Landmarks and markers

Do, as children of `Field`, Static, sharing materials:
- A hangar box (20 x 6 x 15 m) about 60 m to one side of the pad.
- A windsock pole (cylinder 6 m tall) 20 m from the pad.
- A tree line or fence along one edge only (15 to 20 simple solid shapes, one material).
- One distant feature 800 m or more away in one direction (a scaled-sphere hill or a tower).
- Flat 5 m squares `Marker50`, `Marker150`, `Marker300` at y 0.02 on the centre line at local z 50, 150, 300 (measuring aids for step 4.7).
- Sky: a cheap skybox or a solid background colour plus a ring of low hills; compare fps with and without.

Keep it asymmetric so one glance shows left from right and near from far.

Expect: Game view Stats overlay well under 100 batches.

If it fails: one batch per tree: share one material, mark Static, or enable GPU Instancing. Fallback: hangar, windsock and one hill only.

### 4.2.4 Light and shadow

Do:
1. One Directional Light, Shadow Type **No Shadows**, sun behind and above the pilot station.
2. `Window > Rendering > Lighting > Environment`: Source Gradient or Color, bright sky tone.
3. Shadow stand-in: a **Quad** `BlobShadow` at the scene root, Mesh Collider removed, URP Unlit material with Surface Type Transparent and a soft dark round texture. Create `Assets/Scripts/BlobShadow.cs` from `references/scripts.md`, add it, `Aircraft` = `Aircraft`, `Size` 2.

Expect: a dark patch under the aircraft that fades above 40 m; no fps change.

If it fails: invisible: the quad faces down (use rotation -90 in the script, line `Quaternion.Euler(90f, ...)`, only if needed). Flicker on the pad: raise 0.03 to 0.05.

## Step 4.3: Pilot station (CHECK)

Do:
1. XR Origin: Tracking Origin Mode **Floor** (check), scale 1, all parents scale 1.
2. Empty `PilotStation` as a child of `Field` at local (-6, 0, -8), rotated so its blue +z arrow points at the pad.
3. Create `Assets/Scripts/PilotStationRecenter.cs` from `references/scripts.md`, add it to `PilotStation`, `Origin` = the XR Origin. Its recenter button is the **right stick click** (A is switch SA).
4. Move `RadioCanvas` and `DebugCanvas` to about 1.5 m in front of `PilotStation`, left and right of the pad direction, at 1.1 m height, facing the station.

Expect: one second after launch you stand at the station facing the pad whatever way you faced; after turning away, a right stick click faces you at the pad again; crouching, your hand meets the virtual ground.

If it fails:
1. Ground at chest height: redo the headset's floor/boundary setup.
2. Recenter does nothing: check the binding resolves (see stage 2 step 2.7 item 1 method); meanwhile call `Recenter()` from the component's context menu.
3. View slides after recentring: a locomotion component is still active (stage 2 step 2.4).
4. Fallback: place the XR Origin by hand at the station.

Standing (recommended) or seated: try one hover and one circuit both ways. Seated with the same eye height for everyone: tick `Force Eye Height`, `Eye Height` 1.65. Record the choice.

## Step 4.4: The aircraft model

### 4.4.1 Placeholder from primitives (AI)

Do: under `Aircraft`, delete the stage-3 primitives and create an empty `Visual` at (0, 0.1, 0). Children of `Visual`, colliders removed:

| Object | Primitive | Position | Scale |
| --- | --- | --- | --- |
| `Fuselage` | Cube | (0, 0, 0) | (0.15, 0.15, 1.2) |
| `Wing` | Cube | (0, 0.08, 0.05) | (2.0, 0.03, 0.25) |
| `BoomL` | Cube | (-0.4, 0.05, 0) | (0.03, 0.03, 1.0) |
| `BoomR` | Cube | (0.4, 0.05, 0) | (0.03, 0.03, 1.0) |
| `HStab` | Cube | (0, 0.05, -0.6) | (0.6, 0.02, 0.15) |
| `VStab` | Cube | (0, 0.17, -0.6) | (0.02, 0.25, 0.15) |

Hinges and hubs are **empty** objects (scale 1) on the hinge line or motor shaft, with one child cube as the visible part:

| Empty | Position | Child cube: position, scale |
| --- | --- | --- |
| `AileronL_Hinge` | (-0.7, 0.08, -0.075) | (0, 0, -0.03), (0.5, 0.02, 0.06) |
| `AileronR_Hinge` | (0.7, 0.08, -0.075) | (0, 0, -0.03), (0.5, 0.02, 0.06) |
| `Elevator_Hinge` | (0, 0.05, -0.675) | (0, 0, -0.03), (0.6, 0.015, 0.06) |
| `Rudder_Hinge` | (0, 0.17, -0.675) | (0, 0, -0.03), (0.015, 0.25, 0.06) |
| `Motor1_Hub` (front right) | (0.4, 0.09, 0.45) | (0, 0, 0), (0.38, 0.01, 0.03) |
| `Motor2_Hub` (rear left) | (-0.4, 0.09, -0.45) | same |
| `Motor3_Hub` (front left) | (-0.4, 0.09, 0.45) | same |
| `Motor4_Hub` (rear right) | (0.4, 0.09, -0.45) | same |
| `Pusher_Hub` | (0, 0, -0.62) | (0, 0, 0), (0.3, 0.03, 0.01) |

Three materials: a bright top colour, a clearly different dark underside, one marked wing tip.

Expect: a 2 m wingspan aircraft on the pad, nose along the runway, about as wide as your outstretched arms; it rests on the ground (adjust `Visual` y by eye).

If it fails: flies tail-first or banks the wrong way: rotate `Visual`, never change the follower.

### 4.4.2 Real aircraft model (YOU, optional now)

Get a model of the real aircraft from its maker or owner with written permission, model it in Blender at real size (under 30,000 triangles, each prop and surface a separate object with its origin on the hinge or shaft), or download one whose licence allows research use, publication and redistribution in a game build (keep the licence text next to it). The Blender model may be made with AI assistance, for example an AI assistant writing Blender scripts, or started from an AI 3D-generation tool whose terms allow research use, publication and redistribution in a game build (keep those terms next to the model). The same size, triangle and pivot requirements apply; check it against the measured dimensions before import, and write in the Record that it is AI-assisted, which tool and how. Never use a game-ripped model or one with no stated licence. Import it into `Assets/Models/` as FBX, or as glTF binary (`.glb`) with the glTFast package (`com.unity.cloud.gltfast`, Package Manager > Add package by name; glTFast mirrors X, so the glTF left side becomes Unity +x, check that the right wing ends up on +x). Match the wingspan to the placeholder (FBX: the import Scale Factor; `.glb`: export at real size in metres from Blender), put it inside `Visual`, and move the hinge and hub empties onto the real hinge lines and shafts with the meshes as their children.

## Step 4.5: Props and control surfaces (AI, then CHECK)

Do:
1. Create `Assets/Scripts/PropSpinner.cs` from `references/scripts.md`; one on each hub:

| Hub | Output | Axis | Direction |
| --- | --- | --- | --- |
| `Motor1_Hub` | 5 | (0, 1, 0) | -1 |
| `Motor2_Hub` | 6 | (0, 1, 0) | -1 |
| `Motor3_Hub` | 7 | (0, 1, 0) | +1 |
| `Motor4_Hub` | 8 | (0, 1, 0) | +1 |
| `Pusher_Hub` | 3 | (0, 0, 1) | +1 |

2. Create `Assets/Scripts/ControlSurface.cs` from `references/scripts.md`; `AileronL_Hinge` output 1 axis (1, 0, 0), `AileronR_Hinge` output 1 axis (1, 0, 0) with the opposite `Sign`, `Elevator_Hinge` output 2 axis (1, 0, 0), `Rudder_Hinge` output 4 axis (0, 1, 0). `Max Deflection Deg` 25 (or the real values).
3. Sign test (CHECK), armed in FBWA on the ground (SB down, SD up): roll stick right: right aileron trailing edge up, left down; pitch stick back: elevator trailing edge up; yaw stick right: rudder trailing edge right. Flip `Sign` where wrong.

Expect: disarmed, props still. Armed in QLOITER the four lift props turn and speed up with throttle. After a transition the pusher turns and the lift props stop. Surfaces return to neutral with centred sticks.

If it fails: wrong prop responds: wrong output number. Prop wobbles: the axis is not the shaft or the hub is rotated. Prop orbits the aircraft: the script is on the mesh, not the hub. Nothing moves: `Sim Autopilot` is disabled (`AircraftSignals.ServoFresh` false).

## Step 4.6: Sound (AI, then CHECK)

Do: exactly one Audio Listener, on the Main Camera. Create `Assets/Scripts/AircraftAudio.cs` from `references/scripts.md`, add it to `Aircraft`. It synthesises motor and wind sound when no clips are assigned. If you have a recording of the real aircraft (hover and fly-past), cut 1 to 2 s seamless loops, mono, Load Type Decompress On Load, and assign them. Keep `Doppler Level` 0 at first.

Expect: silence disarmed; a hum from the aircraft's direction rising with throttle, quieter with distance; the pusher tone joins at transition; a soft rush with airspeed; head turns move the sound between ears.

If it fails: no sound: headset volume, no listener, or `ServoFresh` false. Equally loud everywhere: two listeners. Too quiet beyond 50 m: `Min Distance` of the sources 10 to 15 (edit in Play mode via the generated sources, then in the script's `Make`, only after asking). Clicks: the clip loop is not seamless.

## Step 4.7: Visibility aids and the 150 m test

Why: the Quest 2 resolves about 20 pixels per degree, a third of normal eyesight. A 2 m wingspan is 46 pixels wide at 50 m, 15 at 150 m and under 8 at 300 m; its thickness is about one pixel at 150 m.

### 4.7.1 Aids (AI)

Do:
1. Under `Visual`, three small spheres (colliders removed) with Unlit materials: `LightL` red on the left wing tip, `LightR` green on the right tip, `Strobe` white on top of the fin.
2. A Quad `Marker` as a child of `Aircraft` (not of `Visual`), Unlit transparent ring texture, collider removed.
3. Create `Assets/Scripts/VisibilityAid.cs` from `references/scripts.md`, add it to `Aircraft`: `Viewer` = Main Camera, `Visual`, `Lights` = the three spheres, `Strobe` = the strobe's renderer, `Marker`. `Mode` **Lights** (default).

Modes: Lights (realistic: lights stay at least about 2 pixels); LightsAndScale (aircraft grows with distance, up to 2x; distorts distance judgement, off by default, report it if used); Marker (a ring around the aircraft; only as a short "lost aircraft" help).

Expect: 5 cm dots on the pad; at 150 m still a red and a green dot either side of a blinking white one.

### 4.7.2 The 150 m test (CHECK)

Do: fly over `Marker150` at about 30 m. A second person (or you, eyes closed) puts the aircraft on one of four headings relative to you (towards, away, left, right), then banked left or right in FBWA. Call what you see within 3 s. 12 trials. Repeat at `Marker50` and `Marker300`.

Expect: 12 of 12 at 50 m, at least 10 of 12 at 150 m; 300 m is recorded only.

If it fails, in order: stronger colour contrast top versus underside; `Min Light Deg` 0.15; `LightsAndScale` with `Max Scale` 1.5. Fallback: keep lessons within 100 m.

## Step 4.8: Performance (YOU)

Do: Build And Run, five-minute flight (take-off, hover, transition, two circuits, back-transition, landing), turning to follow the aircraft. Watch the Oculus Debug Tool Performance HUD, and afterwards read the `FPS avg` lines in `Player.log`.

Expect: every 5 s line 70 or more.

If it fails: set Render Scale 0.7 for one build: if fps recovers it is the GPU (check post-processing, HDR, shadows, transparent objects), otherwise the CPU (share materials, Static scenery, no per-frame logging). Fallback: hangar, windsock, placeholder aircraft, Render Scale 0.85.

Commit: `git add -A`, `git commit -m "Stage 4: airfield and ground view"`, `git tag stage-4`.

## Stage 4 checkpoint

| # | Test | Pass |
| --- | --- | --- |
| 1 | Launch | At the pilot station facing the pad within 2 s; ground meets the floor |
| 2 | Aircraft on the pad | Looks like a 2 m class aircraft, nose along the runway |
| 3 | Arm in QLOITER, raise throttle | Four props spin, sound from the aircraft |
| 4 | FBWA on the ground, sticks | Surfaces move the right way |
| 5 | Hover at 10 m | Shadow under it, height easy to judge |
| 6 | Transition, fly past `Marker150` | Pusher prop and sound; aircraft always visible |
| 7 | 150 m test | 10 of 12 or better |
| 8 | Five-minute flight | No 5 s window under 70 fps |

## Record

Field layout and its source; station position; standing or seated; model (placeholder or real, source, licence, AI-assisted or not: which tool and how); prop directions and surface signs; sound (synthetic or recorded); visibility mode and test scores; render settings; fps logs.
