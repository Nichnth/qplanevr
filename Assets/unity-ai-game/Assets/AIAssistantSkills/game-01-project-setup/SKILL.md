---
name: game-01-project-setup
description: Stage 1 of the VR quadplane trainer game - install Unity 6.3 LTS and the Meta Horizon Link app, create the URP project for Windows, OpenXR, XR Interaction Toolkit, Git, connect the Quest 2 by Link, first Play and first PC build, Unity AI. Activate when the user works on stage 1 or names a step 1.x.
---

# Stage 1: Unity project, first VR test over Link, Unity AI

Follow the `game-trainer` skill rules. Almost every step here is **YOU**: settings windows, installers and the headset. The Assistant explains each step and checks the results the user reports.

How this game runs: it is a **PC VR game**. It runs on the Windows PC. The Quest 2 is connected to the PC with **Meta Horizon Link** (by cable, or by Wi-Fi with Air Link) and shows the picture. Nothing is installed on the headset.

You need: a Windows PC with a graphics card that supports Link, the Quest 2 with its two controllers, and a Link cable (or a 5 GHz Wi-Fi router for Air Link).

Result: project `C:\dev\quadplane-vr-trainer` in Git, scene `Assets/Scenes/Game.unity` that you see in the headset when you press Play, at 72 fps, and Unity AI with this skill pack loaded.

Time: 2 to 4 hours, mostly downloads.

## Step 1.0 (Assistant): what to ask first

Ask the user which of these already exist: Unity Hub, a Unity 6.3 Editor, the Meta Horizon Link app, the project folder, a Git repository. Skip the steps that are done, but still run each skipped step's **Expect** check.

## Step 1.1: Install the programs (YOU)

Goal: everything needed is installed on the PC.

Do:
1. **Unity Hub:** download it from unity.com/download and install it. Sign in with a Unity ID. Activate the free Personal licence (**Hub > Preferences > Licenses**).
2. **Unity Editor:** in the Hub, open **Installs > Install Editor** and choose the newest **6000.3.x** LTS release (not 6000.4 or later). No extra modules are needed. Windows support is included.
3. **Git for Windows:** download it from git-scm.com and install it. It includes Git LFS.
4. **Meta Horizon Link app:** download it from meta.com (search "Meta Horizon Link app" or "Quest Link software") and install it. Log in with the Meta account of your headset.

Expect:
1. Hub > Installs lists the 6000.3.x Editor.
2. In PowerShell, `git --version` and `git lfs version` both print a version.
3. The Meta Horizon Link app opens and shows your account.

If it fails:
1. Unity sign-in never returns to the Hub: quit the Hub from the taskbar tray, set Edge or Chrome as your default browser, then sign in again.
2. 6000.3 is not listed: use the Hub's **Archive** tab. If you must use another version, write it down.

## Step 1.2: Create the project and put it in Git (YOU)

Goal: an empty Unity project with a Git restore point.

Do:
1. In the Hub: **Projects > New project**. Pick Editor 6000.3.x and the template **Universal 3D**. Name `quadplane-vr-trainer`. Location `C:\dev` (a short path, not in OneDrive). Untick any Unity Cloud or Version Control option. Press **Create**.
2. In Unity: **Edit > Project Settings > Editor**. Check that Asset Serialization is **Force Text** and Version Control is **Visible Meta Files**. They normally are already.
3. In File Explorer, create these two text files in the project folder (next to the `Assets` folder). Copy their content exactly.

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

4. In PowerShell, type these lines one by one:

```powershell
cd C:\dev\quadplane-vr-trainer
git init -b main
git lfs install
git add .
git status --short | Select-String -Pattern "Library/|Temp/"
git commit -m "Empty Universal 3D project"
```

If Git asks "Please tell me who you are", set `git config --global user.name` and `git config --global user.email`. A no-reply e-mail address keeps your real one private. It is stored in every commit.

Expect:
1. Unity opens with `SampleScene`.
2. The `Select-String` line prints nothing.
3. `git log --oneline` shows one commit.

If it fails:
1. Unity closes during the first import: delete the folder and create the project again, outside OneDrive.
2. The `Select-String` line prints `Library/` paths: the file got saved as `.gitignore.txt`. Type `Rename-Item .gitignore.txt .gitignore`, then `git rm -r --cached .` and `git add .` again.
3. Fallback: the Hub's **VR** template also works. It comes with OpenXR and the XR Interaction Toolkit already installed, so steps 1.5 and 1.7 become checks.

## Step 1.3: Name the app (YOU)

Goal: the game has its name. The name also decides where its log files go.

Do: **Edit > Project Settings > Player**.
1. Company Name: any name without spaces.
2. Product Name: `Quadplane VR Trainer`.

Expect: the values stay. If they are greyed out, wait for Unity to finish compiling, or stop Play mode.

## Step 1.4: Check the Windows build settings (YOU)

Goal: the project builds a Windows PC game. A new project already does, so this is only a check.

Do:
1. Open **File > Build Profiles**. **Windows** must be the active profile. If it is not, select it and press **Switch Platform**.
2. Press **Player Settings** and open **Other Settings**. Compare:

| Setting | Value |
| --- | --- |
| Color Space | Linear |
| Active Input Handling | Input System Package (New) |

If Unity asks to restart after you change Active Input Handling, press Yes.

Expect: Windows is active and both rows match.

## Step 1.5: Turn on VR with OpenXR (YOU)

Goal: Unity sends the picture to a VR headset and reads the Touch controllers.

Do:
1. Open **Edit > Project Settings > XR Plug-in Management**. Click **Install XR Plugin Management** if Unity asks.
2. Choose the **Windows** tab (the monitor icon). Tick **OpenXR**. Never tick Oculus.
3. In the left list, click **OpenXR** (under XR Plug-in Management). Stay on the **Windows** tab.
4. Find **Enabled Interaction Profiles**. Press the **+** below it and pick **Oculus Touch Controller Profile**. This tells Unity you use Quest 2 controllers.
5. On the same page set **Render Mode** to **Single Pass Instanced**.
6. If the page has **Play Mode OpenXR Runtime**, set it to **Oculus** (or **Meta**). If it is not there, leave it. Step 1.9 sets the runtime in the Link app instead.
7. In the left list, click **Project Validation**, Windows tab. Press **Fix All**.

Expect: OpenXR ticked on the Windows tab, one interaction profile, no red entries in Project Validation.

If it fails:
1. A red entry comes back after every fix: close Unity, delete the project's `Library` folder, open the project again.
2. You see a **Meta Quest Support** option: that belongs to the Android tab, which this project does not use. Leave it off.

## Step 1.6: Keep the graphics light (YOU)

Goal: the picture is cheap to draw, so VR stays smooth. VR draws everything twice (once per eye) at a high frame rate.

Do:
1. **Edit > Project Settings > Quality**. Note which level is ticked (green) in the **Windows** column, for example **PC**. Click it and note its **Render Pipeline Asset**, for example `PC_RPAsset`.
2. Click that asset (it is in `Assets/Settings`) and set in the Inspector:
   1. Depth Texture: off.
   2. Opaque Texture: off.
   3. HDR: off.
   4. Anti Aliasing (MSAA): 4x.
   5. Render Scale: 1.
   6. Main Light, Cast Shadows: off.
   7. Additional Lights: Disabled.

Expect: the Game view still shows the scene, and nothing is pink.

If it fails: pink materials mean the quality level has no URP asset. Put the asset from item 1 into its Render Pipeline Asset field.

## Step 1.7: XR Interaction Toolkit (YOU)

Goal: the ready-made VR player (head and two hands) and its controller input.

Do:
1. **Window > Package Manager > + > Install package by name**. Type `com.unity.xr.interaction.toolkit`. Leave the version empty. Press Install.
2. If Unity asks to switch the input system and restart, press Yes.
3. If it asks about the **Interaction Layer Mask Updater**, press **No Thanks**.
4. In Package Manager, select XR Interaction Toolkit, open its **Samples** tab, and press **Import** next to **Starter Assets**.
5. When Unity first asks to **Import TMP Essentials**, accept. If you missed it: **Window > TextMeshPro > Import TMP Essential Resources**.

Expect: XR Interaction Toolkit 3.x is installed, and the folder `Assets/Samples/XR Interaction Toolkit/<version>/Starter Assets/Prefabs` exists.

If it fails: red errors about Shader Graph: **Project Validation > Fix All**. Fallback: skip Starter Assets and use **GameObject > XR > XR Origin (VR)** in step 1.8.

## Step 1.8: The game scene (AI)

Do:
1. `File > New Scene > Basic (URP)`, save as `Assets/Scenes/Game.unity`. Delete its **Main Camera**.
2. Drag `Starter Assets/Prefabs/XR Origin (XR Rig)` into the Hierarchy at (0, 0, 0). On its **XR Origin** component set **Tracking Origin Mode** to **Floor**. If no XR Interaction Manager exists: `GameObject > XR > Interaction Manager`. Also make sure an EventSystem with an **XR UI Input Module** exists (`GameObject > XR > UI Event System` if missing).
3. `3D Object > Plane` at (0, 0, 0); a Cube at (0, 1, 2) scale 0.3; two more cubes at (-1.5, 0.5, 1) and (1.5, 1.5, 1).
4. Save. `File > Build Profiles > Open Scene List > Add Open Scenes`; untick `SampleScene` so `Game` is the only ticked scene.

Expect: Hierarchy has the XR Origin with `Camera Offset` and `Main Camera`, a Directional Light, the plane, three cubes; no Console errors.

If it fails: "two cameras tagged MainCamera": delete the original camera. Prefab shows missing scripts: re-import Starter Assets. Fallback: `GameObject > XR > XR Origin (VR)`.

## Step 1.9: Connect the headset with Link (YOU)

Goal: the PC can show VR in your Quest 2.

Do:
1. Open the **Meta Horizon Link** app on the PC.
2. Make it the PC's VR system: **Settings > General > OpenXR Runtime**, press **Set Meta Horizon Link as active** (if it already says it is active, skip this).
3. Set the frame rate: **Devices > Quest 2 > Graphics Preferences > Refresh Rate: 72 Hz**. All frame-rate numbers in these skills assume 72. You can try 90 later.
4. Connect the headset:
   - **Cable:** plug the Link cable into the headset and into a fast (USB 3) port on the PC.
   - **Air Link:** headset and PC on the same network, PC ideally on a network cable, headset on 5 GHz Wi-Fi.
5. Put the headset on. Open **Quick Settings** (click the clock on the menu bar), choose **Link** (or **Quest Link**), pick your PC, and press **Launch**.

Expect: the headset shows the grey Link home environment. The Link app on the PC shows the Quest 2 as connected.

If it fails:
1. The headset does not find the PC: check the Link app is open on the PC, and try another cable or USB port. Many cables only charge.
2. The Link app says the graphics card is not supported: Link needs a stronger graphics card. Check Meta's list of supported graphics cards.
3. Air Link stutters: use the cable. Air Link depends on the Wi-Fi.

## Step 1.10: See the game in the headset (YOU)

Goal: press Play in Unity and stand in the scene.

Do:
1. Keep the headset in Link (step 1.9).
2. In Unity, open `Assets/Scenes/Game.unity` and press **Play**.
3. Put the headset on and test:
   1. Look around.
   2. Take a step to the side.
   3. Close one eye, then the other. Both eyes must see the scene.
4. Press **Play** again in Unity to stop.

Expect: you stand on a grey floor with three cubes around you, at a natural height. The view follows your head smoothly.

If it fails:
1. The Game view moves but the headset stays in the Link home: OpenXR is not ticked on the **Windows** tab (step 1.5), or Link is not the active OpenXR runtime (step 1.9, item 2).
2. Red error "Failed to initialize OpenXR" or similar in the Console: start Link in the headset first, then press Play.
3. Only one eye shows the scene: set Render Mode to **Multi-pass** (step 1.5) to test.
4. The floor is at chest height: redo the floor and boundary setup in the headset.

### The PC build and the frame rate

Play mode in Unity is slower than the finished game, so the frame rate is measured on a real build.

Do:
1. Open **File > Build Profiles**, keep **Windows**, untick **Development Build**.
2. Press **Build And Run**. When asked for a folder, make a folder `Builds\Game` inside the project and choose it. Unity builds `Quadplane VR Trainer.exe` and starts it. With Link running, it appears in the headset.
3. Turn on the frame-rate display: open `C:\Program Files\Oculus\Support\oculus-diagnostics\OculusDebugTool.exe`, set **Performance HUD** to **Performance Summary**. The numbers appear in the headset.
4. Watch the app frame rate for one minute.
5. Close the game: press Alt+F4 on the PC, or quit from the Meta menu in the headset.

Expect: 72 fps, steady (71 to 72 is fine).

If it fails (clearly below 72 in this empty scene):
1. **Development Build** is still ticked.
2. Anti Aliasing (MSAA) is above 4x (step 1.6).
3. Air Link: try the cable.
4. If Oculus Debug Tool is not in that folder, look in the folder where the Link app is installed, under `Support\oculus-diagnostics`.

From now on, every **Build And Run** in these skills means this: a Windows build, started on the PC, seen in the headset through Link.

### Where the game writes its messages

`Debug.Log` messages (frame rate, errors, test lines) go to:
1. **Play mode:** the Unity **Console** window.
2. **A built game:** the file `Player.log` in `%USERPROFILE%\AppData\LocalLow\<Company Name>\Quadplane VR Trainer\` (Company Name from step 1.3). To watch it live in PowerShell:

```powershell
Get-Content "$env:USERPROFILE\AppData\LocalLow\<Company Name>\Quadplane VR Trainer\Player.log" -Wait
```

## Step 1.11: Add Unity AI and the skills (YOU)

Goal: Unity AI Assistant is in the project and knows this game's skills.

Do:
1. Save a restore point. In PowerShell, in the project folder:

   ```powershell
   git add -A
   git commit -m "VR over Link working"
   ```

2. Install Unity AI Assistant:
   1. Click the **AI** button in the Unity toolbar. If there is none, use **Window > Package Manager > + > Install package by name** and type `com.unity.ai.assistant`.
   2. Sign in with your Unity ID.
   3. If the Assistant asks to link the project to Unity Cloud, say yes. This is only for Unity AI. Git stays your backup.
   4. Unity AI uses credits. Unity Personal gets some free trial credits. After that it needs a paid credit plan.
3. Copy the skills into the project. In PowerShell:

   ```powershell
   Copy-Item -Recurse "D:\a Bell\VR-Quadplane-Trainer\VR-Quadplane-Trainer\unity-ai-game\Assets\AIAssistantSkills" "C:\dev\quadplane-vr-trainer\Assets\"
   ```

   Check that the file `C:\dev\quadplane-vr-trainer\Assets\AIAssistantSkills\game-trainer\SKILL.md` now exists.
   Copy only this pack. Do not also copy the older `unity-ai` folder: it describes a different project setup.
4. Allow the skills:
   1. Open **Edit > Preferences > AI > Skills**. In some versions it is **Edit > Project Settings > AI > Skills**.
   2. New skills start as **Deny**. Set all fourteen `game-...` skills (`game-trainer` and `game-01` to `game-13`) to **Allow**.
5. Check that nothing broke: press **Play** with the headset in Link. The scene must still show in the headset.
6. Save another restore point:

   ```powershell
   git add -A
   git commit -m "Unity AI and game skills"
   ```

7. Test the Assistant. Switch it to **Ask** mode and type:
   *Which skill builds the simulated autopilot, and what is our Unity axis convention?*

Expect:
1. The Skills page lists fourteen `game-...` skills (`game-trainer` and `game-01` to `game-13`), all on Allow, with no error next to them.
2. The answer names `game-03-simulator` and says x = East, y = Up, z = North.
3. The scene still shows in the headset.

If it fails:
1. The skills are not listed: check that the folder is inside `Assets`, and that each file is named exactly `SKILL.md`. Then close and reopen Unity.
2. The answer is wrong or generic: the skills are still on Deny. Go back to item 4.
3. Unity becomes slow or shows red errors after installing the Assistant: remove the package in Package Manager. You can still do every step by hand from the skill files.

How to use the Assistant from now on:
1. **Ask** mode: questions and explanations. Cheap.
2. **Plan** mode: see what a step would do before anything changes. Cheap.
3. **Agent** mode: lets it do steps marked **AI** or **CHECK**. Costs more credits.
4. Name one step per message, for example: *game-02, step 2.1 only.*
5. Commit before each step, so you can go back if it goes wrong.

## Stage 1 checkpoint

Stage 1 is done when all five are true:

| # | Test | Pass |
| --- | --- | --- |
| 1 | Project Validation, Windows tab | No red entries |
| 2 | Press Play with the headset in Link | You stand in the scene, both eyes, head tracking smooth |
| 3 | Build And Run, Oculus Debug Tool HUD | 72 fps steady |
| 4 | Unity AI, Ask-mode test question | Right answer (step 1.11) |
| 5 | `git status` in PowerShell | Says nothing to commit. Then mark this point: `git tag stage-1` |

## Write down

Keep these in a text file, for later stages and for your report:
1. Unity Editor version (Unity Hub shows it).
2. Package versions from Package Manager: OpenXR, XR Interaction Toolkit, Input System, URP.
3. Meta Horizon Link app version, and cable or Air Link.
4. Graphics card model.
5. The FPS you measured.
6. The Unity AI Assistant version.
