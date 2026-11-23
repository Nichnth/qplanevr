---
name: game-01-project-setup
description: Stage 1 of the VR quadplane trainer game - install Unity 6.3 LTS, create the URP project, Meta Quest build profile, OpenXR, XR Interaction Toolkit, Git, headset developer mode, first Build And Run, Unity AI. Activate when the user works on stage 1 or names a step 1.x.
---

# Stage 1: Unity project, first Quest build, Unity AI

Follow the `game-trainer` skill rules. Almost every step here is **YOU**: settings windows, installers, accounts and the headset. The Assistant explains each step and checks results the user reports. This stage starts from nothing: an empty Windows PC, a Quest 2 with its Touch controllers, a USB-C data cable.

Result: project `C:\dev\quadplane-vr-trainer` in Git, scene `Assets/Scenes/Game.unity` running on the Quest 2 at 72 fps, Unity AI with this skill pack loaded.

Time: 3 to 5 hours, mostly downloads and the first build.

## Step 1.0 (Assistant): what to ask first

Ask the user which of these already exist: Unity Hub, a Unity 6.3 Editor with Android modules, the project folder, a Git repository, developer mode on the headset. Skip the steps that are done, but still run each skipped step's **Expect** check.

## Step 1.1: Install Unity 6.3 LTS with Android support (YOU)

Do:
1. Install Unity Hub from unity.com/download, sign in with a Unity ID, activate a free Personal licence (Hub > Preferences > Licenses).
2. Hub > Installs > Install Editor: the newest **6000.3.x** LTS release (not 6000.4 or later). Tick **Android Build Support** with **OpenJDK** and **Android SDK & NDK Tools**.
3. Install Git for Windows (it includes Git LFS).

Expect: Hub > Installs lists the 6000.3.x Editor with an Android icon; `git --version` and `git lfs version` print versions in PowerShell.

If it fails:
1. Sign-in never returns to the Hub: quit the Hub from the tray, set Edge or Chrome as default browser, sign in again.
2. Android modules fail: uninstall the Editor, reboot, install again with all three modules ticked in one run.
3. 6000.3 not listed: use the Hub's Archive tab. Fallback: any 6000.1 or later release (the Meta Quest build profile needs 6.1+); note the version.

## Step 1.2: Create the project and put it in Git (YOU)

Do:
1. Hub > Projects > New project, Editor 6000.3.x, template **Universal 3D**, name `quadplane-vr-trainer`, location `C:\dev` (short path, not in OneDrive). Untick any Unity Cloud / Version Control option. Create.
2. `Edit > Project Settings > Editor`: Asset Serialization **Force Text**, Version Control **Visible Meta Files** (normally already set).
3. In File Explorer create two files in the project root (beside `Assets`):

`.gitignore`:

```gitignore
/[Ll]ibrary/
/[Tt]emp/
/[Oo]bj/
/[Bb]uild/
/[Bb]uilds/
/[Ll]ogs/
/[Uu]ser[Ss]ettings/
/[Mm]emoryCaptures/
/[Rr]ecordings/
.vs/
.vscode/
.idea/
*.csproj
*.sln
*.slnx
*.suo
*.user
*.userprefs
*.pidb
*.booproj
*.svd
*.pdb
*.mdb
*.opendb
*.VC.db
*.apk
*.aab
*.unitypackage
*.symbols.zip
sysinfo.txt
crashlytics-build.properties
.DS_Store
Thumbs.db
.claude/settings.local.json
```

`.gitattributes`:

```gitattributes
*.fbx filter=lfs diff=lfs merge=lfs -text
*.obj filter=lfs diff=lfs merge=lfs -text
*.blend filter=lfs diff=lfs merge=lfs -text
*.glb filter=lfs diff=lfs merge=lfs -text
*.png filter=lfs diff=lfs merge=lfs -text
*.jpg filter=lfs diff=lfs merge=lfs -text
*.tga filter=lfs diff=lfs merge=lfs -text
*.tif filter=lfs diff=lfs merge=lfs -text
*.psd filter=lfs diff=lfs merge=lfs -text
*.exr filter=lfs diff=lfs merge=lfs -text
*.hdr filter=lfs diff=lfs merge=lfs -text
*.wav filter=lfs diff=lfs merge=lfs -text
*.mp3 filter=lfs diff=lfs merge=lfs -text
*.ogg filter=lfs diff=lfs merge=lfs -text
*.mp4 filter=lfs diff=lfs merge=lfs -text
*.ttf filter=lfs diff=lfs merge=lfs -text
*.otf filter=lfs diff=lfs merge=lfs -text
```

4. PowerShell:

```powershell
cd C:\dev\quadplane-vr-trainer
git init -b main
git lfs install
git add .
git status --short | Select-String -Pattern "Library/|Temp/|\.apk"
git commit -m "Empty Universal 3D project"
```

If Git asks "Please tell me who you are", set `git config --global user.name` and `user.email` (a no-reply address keeps yours private; it is stored in every commit).

Expect: the Editor opens with `SampleScene`; the `Select-String` line prints nothing; `git log --oneline` shows one commit.

If it fails:
1. The Editor closes during the first import: delete the folder, create it again outside OneDrive and away from real-time antivirus scanning.
2. `Library/` paths are staged: the `.gitignore` is misnamed (`.gitignore.txt`). `Rename-Item .gitignore.txt .gitignore`, then `git rm -r --cached .` and `git add .` again.
3. Fallback: the Hub's **VR Template** also works; it has OpenXR and XR Interaction Toolkit preinstalled (steps 1.5 and 1.8 become checks).

## Step 1.3: Name the app (YOU)

Do: `Edit > Project Settings > Player`: Company Name (no spaces), Product Name `Quadplane VR Trainer`.

Expect: values stay. If greyed out, wait for compiling to finish or leave Play mode.

## Step 1.4: Meta Quest build profile and Player settings (YOU)

Do:
1. `File > Build Profiles > Add Build Profile`, select **Meta Quest**, leave Partner Packages unticked, **Add Build Profile**. Select the new profile and switch to it (button **Switch Profile**, **Switch Platform** or **Enable Platform** depending on the version). Accept restarting for the new Input System if asked.
2. In the profile click **Player Settings** > Android/Meta Quest tab > Other Settings and compare:

| Setting | Value |
| --- | --- |
| Graphics APIs | Vulkan only |
| Scripting Backend | IL2CPP |
| Target Architectures | ARM64 only |
| Minimum API Level | Android 10 (API 29) |
| Target API Level | Android 12L (API 32) |
| Color Space | Linear |
| Internet Access | Require (the later MAVLink link needs it; harmless now) |
| Package Name | Override, `com.<yourname>.quadplanetrainer` |
| Active Input Handling | Input System Package (New) |

Expect: the Meta Quest profile is Active; Package Manager lists **OpenXR Plugin**; every row matches.

If it fails:
1. Meta Quest greyed out: Android modules missing (step 1.1).
2. Values not editable: enable the profile's **Player Settings Overrides**.
3. API 29 or 32 not offered: leave Target API on Automatic; Unity offers the download at the first build.
4. Fallback: switch to plain **Android** and set the table by hand.

## Step 1.5: OpenXR and Meta Quest Support (YOU)

Do: `Edit > Project Settings > XR Plug-in Management`, Android tab:
1. Tick **OpenXR** (never Oculus). Leave Initialize XR on Startup ticked.
2. `XR Plug-in Management > OpenXR`, Android tab: Enabled Interaction Profiles **+ Oculus Touch Controller Profile**; OpenXR Feature Groups tick **Meta Quest Support**; its gear: Quest 2 in Target Devices, **Force Remove Internet Permission off**.
3. Render Mode **Single Pass Instanced / Multi-view**, Latency Optimization **Prioritize Input Polling**, Depth Submission Mode **None** for now, **Offscreen Rendering Only (Vulkan)** on.
4. `XR Plug-in Management > Project Validation`, Android tab: **Fix All** for red entries; fix yellow ones about graphics API, architecture, scripting backend and input system.

Expect: OpenXR ticked, one interaction profile, Meta Quest Support ticked, no red validation entries.

If it fails:
1. Meta Quest Support missing: you are on the Windows tab.
2. A red entry returns after every fix: close Unity, delete the `Library` folder, reopen.
3. Fallback: build with warnings, never with red errors (the result is a flat 2D app or a black screen).

## Step 1.6: URP settings for Quest 2 (YOU)

Do:
1. `Project Settings > Quality`: note the level ticked for Android/Meta Quest and its **Render Pipeline Asset** (usually `Mobile_RPAsset`; assign it if empty).
2. That URP asset: Depth Texture off, Opaque Texture off, HDR off, Anti Aliasing (MSAA) 4x, Render Scale 1, Main Light shadows off, Additional Lights Disabled.
3. Its renderer (`Mobile_Renderer`): Rendering Path Forward, Depth Priming Disabled, remove Screen Space Ambient Occlusion if listed.

Expect: the Game view still renders; nothing pink.

If it fails: pink materials mean the quality level has no URP asset. Fallback: skip; an empty scene still reaches 72 fps.

## Step 1.7: XR Interaction Toolkit and Starter Assets (YOU)

Do: `Window > Package Manager > + > Install package by name`: `com.unity.xr.interaction.toolkit` (leave version empty). Accept the input backend restart; answer **No Thanks** to the Interaction Layer Mask Updater. Then the package's **Samples** tab > **Starter Assets** > **Import**. Also accept **Import TMP Essentials** when Unity first asks (or `Window > TextMeshPro > Import TMP Essential Resources`).

Expect: XR Interaction Toolkit 3.x and Input System installed; `Assets/Samples/XR Interaction Toolkit/<version>/Starter Assets/Prefabs` exists.

If it fails: Shader Graph compile errors: Project Validation > Fix. Fallback: skip Starter Assets and use `GameObject > XR > XR Origin (VR)` in step 1.8.

## Step 1.8: The game scene (AI)

Do:
1. `File > New Scene > Basic (URP)`, save as `Assets/Scenes/Game.unity`. Delete its **Main Camera**.
2. Drag `Starter Assets/Prefabs/XR Origin (XR Rig)` into the Hierarchy at (0, 0, 0). On its **XR Origin** component set **Tracking Origin Mode** to **Floor**. If no XR Interaction Manager exists: `GameObject > XR > Interaction Manager`. Also make sure an EventSystem with an **XR UI Input Module** exists (`GameObject > XR > UI Event System` if missing).
3. `3D Object > Plane` at (0, 0, 0); a Cube at (0, 1, 2) scale 0.3; two more cubes at (-1.5, 0.5, 1) and (1.5, 1.5, 1).
4. Save. `File > Build Profiles > Open Scene List > Add Open Scenes`; untick `SampleScene` so `Game` is the only ticked scene.

Expect: Hierarchy has the XR Origin with `Camera Offset` and `Main Camera`, a Directional Light, the plane, three cubes; no Console errors.

If it fails: "two cameras tagged MainCamera": delete the original camera. Prefab shows missing scripts: re-import Starter Assets. Fallback: `GameObject > XR > XR Origin (VR)`.

## Step 1.9: Headset developer mode and USB (YOU)

Do:
1. developers.meta.com with the headset's Meta account (18 or older): verify the account (SMS or payment card) and create a developer team (any name).
2. Phone, **Meta Horizon** app > headset > Headset Settings > **Developer Mode** on.
3. Install **Oculus ADB Drivers** (Meta developer downloads, right-click the `.inf` > Install) and **Meta Quest Developer Hub**.
4. Connect the headset by the USB-C data cable, put it on, accept **Allow USB debugging** with **Always allow from this computer**.
5. PowerShell (path from `Edit > Preferences > External Tools`, folder `platform-tools`):

```powershell
$adb = "C:\Program Files\Unity\Hub\Editor\<version>\Editor\Data\PlaybackEngines\AndroidPlayer\SDK\platform-tools\adb.exe"
& $adb devices
```

Expect: one line ending in `device`.

If it fails: empty list: another cable (many are charge-only), another port, reinstall the driver. `unauthorized`: accept the prompt in the headset (enable **MTP Notification** under Settings > Developer, replug). `offline`: `& $adb kill-server`, `& $adb start-server`, replug.

## Step 1.10: Build And Run, and check (YOU)

Do:
1. `File > Build Profiles`, Meta Quest profile, Run Device: Refresh and pick the headset, tick Development Build, **Build And Run**, save as `Builds/game.apk`. The first IL2CPP build takes 10 to 20 minutes.
2. In the headset: look around, step sideways, close one eye then the other. Leave the app, open **Library > Unknown Sources**, start `Quadplane VR Trainer` again with the cable unplugged.
3. Frame rate: Meta Quest Developer Hub > Device Manager > OVR Metrics Tool > Install, switch on Metrics HUD (install it before starting the app). Rebuild with Development Build off and read FPS for 60 s.

Expect: stereo view on the grey plane with three cubes at natural eye height, tracking without lag; the app starts standalone; 72 fps steady.

If it fails:
1. A flat window in the home environment: OpenXR or Meta Quest Support not enabled on the Android tab (1.5).
2. Black screen or endless loading dots: scene not in the list, Graphics API not Vulkan only, red validation entries. Read `& $adb logcat -s Unity`.
3. One eye only: set Render Mode to Multi-pass to test; a custom shader lacks single-pass support.
4. `INSTALL_FAILED_UPDATE_INCOMPATIBLE`: `& $adb uninstall com.<yourname>.quadplanetrainer`.
5. Below 72 fps in this empty scene: Development Build still on, or MSAA above 4x, or battery saver.

## Step 1.11: Unity AI and this skill pack (YOU)

Do:
1. Commit: `git add -A`, `git commit -m "Quest build working"`.
2. Install the Assistant (AI toolbar button or Package Manager `com.unity.ai.assistant`), sign in with the Unity ID, link the project to Unity Cloud when the Assistant asks (linking is not Unity Version Control; Git stays). Unity Personal gets trial credits, then a paid credit plan; use Ask and Plan modes for questions, Agent mode for steps marked AI or CHECK.
3. Copy the folder `unity-ai-game/Assets/AIAssistantSkills` from the project docs into the project's `Assets` folder, so that `Assets/AIAssistantSkills/game-trainer/SKILL.md` exists. Copy only this pack: the older `unity-ai` pack (skills `vr-quadplane-trainer`, `vr-trainer-phase-NN`) describes the SITL-first order and must not be in the same project.
4. `Edit > Preferences > AI > Skills` (or `Project Settings > AI > Skills`): set the nine `game-...` skills to **Allow**.
5. Build And Run once more (the Assistant package is Editor-only; this checks it broke nothing). Commit: `git add -A`, `git commit -m "Unity AI and game skills"`.
6. Ask mode test: *"Which skill builds the simulated autopilot, and what is our Unity axis convention?"*

Expect: nine skills listed, none with a parse issue; the answer names `game-03-simulator` and x = East, y = Up, z = North; the build still runs.

If it fails:
1. Skills missing: the folder must sit under `Assets` and each file be named exactly `SKILL.md`; restart the Editor.
2. Editor slows down or a compile error appears after installing the Assistant: remove the package; Claude Code with the Unity CLI can do the AI steps instead, or do them by hand from the skills.
3. Fallback: no AI tool at all. Every AI step in these skills is complete enough to do by hand.

## Stage 1 checkpoint

| # | Test | Pass |
| --- | --- | --- |
| 1 | `& $adb devices` | One `device` line |
| 2 | Project Validation, Android | No red entries |
| 3 | Build And Run `Game` | App runs standalone, stereo, tracked, 72 fps |
| 4 | Unity AI Ask-mode test | Correct answer from the skills |
| 5 | `git status` | Clean; tag it: `git tag stage-1` |

## Record

Unity Editor version, package versions (OpenXR, XR Interaction Toolkit, Input System, URP), package name, adb path, measured fps, Horizon OS version, Unity AI version.
