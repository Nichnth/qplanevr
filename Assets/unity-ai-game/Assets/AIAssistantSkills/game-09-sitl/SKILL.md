---
name: game-09-sitl
description: Stage 9 of the VR quadplane trainer - install WSL2 and Ubuntu on this Windows PC, build ArduPilot SITL (ArduPlane, QuadPlane frame), fly it from the MAVProxy prompt, set up mirrored networking so SITL reaches Unity on 127.0.0.1, optional Mission Planner on UDP 14550. Activate when the user works on stage 9 or names a step 9.x.
---

# Stage 9: The real simulator (ArduPilot SITL) on this PC

Follow the `game-trainer` skill rules. Every step here is **YOU**: the Assistant cannot run WSL, Linux or MAVProxy commands. Explain each step, quote its Expect and If it fails, and ask for the output.

What this stage does: until now the game flew with the built-in stand-in autopilot. The real autopilot is **ArduPilot SITL** ("software in the loop"): the actual ArduPlane flight software running on a simulated QuadPlane. It runs in **WSL2** (Linux inside Windows) on this same PC. **MAVProxy** sits in front of it and forwards its MAVLink messages to the game (UDP port 14551) and, if you want, to Mission Planner (UDP port 14550). This stage only gets SITL running and flying. Stage 10 connects it to the game.

The game does not change in this stage.

Result: SITL QuadPlane flies hover, transition and return-to-home from the MAVProxy prompt, and sends to `127.0.0.1`.

Time: 2 to 4 hours, mostly the ArduPilot download and first build.

Two kinds of command boxes below:
- `powershell` boxes: type in **PowerShell** on Windows. "PowerShell (Admin)" means right-click PowerShell > Run as administrator.
- `bash` boxes: type in the **Ubuntu** window (WSL).
- Plain boxes: type at the **MAVProxy prompt** (the line ending in `>`, for example `MANUAL>` or `QLOITER>`), in the Ubuntu window where SITL runs.

## Step 9.0 (Assistant): what to ask first

Ask whether WSL and an Ubuntu distribution already exist (`wsl -l -v` in PowerShell), whether `~/ardupilot` exists in it, and whether the user ran SITL before on another computer. Skip what is done, but still run each skipped step's Expect check.

## Step 9.1: Install WSL2 and Ubuntu (YOU)

Goal: a Linux system inside Windows.

Do: PowerShell (Admin):

```powershell
wsl --install -d Ubuntu-22.04
```

Restart Windows if it asks. Ubuntu opens and asks for a new Linux user name and password (any; not your Windows password). Then in Ubuntu:

```bash
sudo apt-get update
sudo apt-get install -y git
```

Expect: `wsl -l -v` in PowerShell lists `Ubuntu-22.04` with VERSION 2.

If it fails:
1. The install hangs at 0.0%: `wsl --install --web-download -d Ubuntu-22.04`.
2. VERSION shows 1: `wsl --set-version Ubuntu-22.04 2`.
3. Virtualisation error: turn on virtualisation (Intel VT-x or AMD-V) in the PC's BIOS/UEFI settings, and the Windows feature **Virtual Machine Platform**.
4. `Ubuntu-22.04` is not offered: `wsl --list --online`, pick the newest Ubuntu LTS listed and write down which.

## Step 9.2: Mirrored networking (YOU)

Goal: SITL inside WSL and the game on Windows can reach each other at `127.0.0.1`. Without this, WSL has its own network address and the firewall gets in the way.

Do: PowerShell:

```powershell
notepad $env:USERPROFILE\.wslconfig
```

Put this in the file (create it if Notepad asks), save, close:

```ini
[wsl2]
networkingMode=mirrored
```

Then restart WSL: `wsl --shutdown`, wait 10 seconds, open Ubuntu again.

Expect: in Ubuntu, `ip addr` shows the same IP address your Windows PC has (`ipconfig` in PowerShell).

If it fails:
1. Nothing changed: the file was saved as `.wslconfig.txt`. `dir $env:USERPROFILE\.wslconfig*` shows the real name. Rename it.
2. Mirrored mode is not supported (older Windows 11): leave the file empty and use the NAT fallback in stage 10 step 10.2 ("If it fails").
3. If your PC has 16 GB of memory or less and the build in 9.3 gets `Killed`, add `memory=6GB` and `swap=8GB` lines under `[wsl2]`.

## Step 9.3: Download and build ArduPilot (YOU)

Goal: the ArduPlane flight software, compiled for the simulator.

Do: in Ubuntu (this takes 30 to 60 minutes):

```bash
cd ~
git clone --recurse-submodules https://github.com/ArduPilot/ardupilot
cd ardupilot
Tools/environment_install/install-prereqs-ubuntu.sh -y
. ~/.profile
```

Close the Ubuntu window and open a new one, then:

```bash
cd ~/ardupilot
./waf configure --board sitl
./waf plane
mkdir -p ~/sitl-run
```

`~/sitl-run` is the folder SITL is always started from. SITL stores its parameters (`eeprom.bin`) and logs in the folder it starts in, so one fixed folder keeps them together.

Expect: the last `waf` line says `'plane' finished successfully`. `ls ~/ardupilot/build/sitl/bin` lists `arduplane`. `which sim_vehicle.py` prints a path.

If it fails:
1. The clone is in `/mnt/c/...`: it must be in the Linux home folder (`~`), which is much faster. Delete it and clone again from `cd ~`.
2. Clone or submodule errors: `cd ~/ardupilot && git submodule update --init --recursive`.
3. `sim_vehicle.py: command not found`: the profile was not reloaded. Close every Ubuntu window and open a new one, or type `. ~/.profile`.
4. The script stopped with an error: run it again. It is safe to repeat. Read the first error line it prints.
5. The build ends with `Killed`: not enough memory. Add the memory lines from step 9.2 item 3, `wsl --shutdown`, and build with `./waf plane -j2`.

## Step 9.4: Start SITL and fly it (YOU)

Goal: see that the simulated QuadPlane flies.

Do: in Ubuntu:

```bash
cd ~/sitl-run
sim_vehicle.py -v ArduPlane -f quadplane -L CMAC --console --map --no-wsl2-network -w
```

- `-v ArduPlane -f quadplane`: the vehicle and frame.
- `-L CMAC`: the start location (an airfield in Australia, the same home as the game).
- `--console --map`: two extra windows with status and a map.
- `--no-wsl2-network`: needed with mirrored networking.
- `-w`: resets parameters to the defaults. Use it this first time.

Wait about 30 seconds, until the console stops printing pre-arm messages. Then at the MAVProxy prompt, one line at a time:

```
mode QLOITER
arm throttle
rc 3 1700
```

When the console shows about 30 m altitude:

```
rc 3 1500
```

After 10 seconds of hover:

```
rc 3 1700
mode FBWA
```

After 20 to 30 seconds of fixed-wing flight:

```
mode QRTL
```

`rc 3 1700` pushes the throttle stick (channel 3) up; 1500 is mid-stick. QLOITER holds position and height, FBWA is stabilised fixed-wing flight, QRTL flies home and lands. These are the same modes as in the game.

Expect: a console window and a map window open. The aircraft climbs, holds at about 30 m, flies forward faster and faster in FBWA, then turns back, lands at the start point and disarms.

If it fails:
1. `arm throttle` is refused: the reason is printed. In the first minute it is normally the GPS or position estimate not ready yet. Wait and repeat.
2. It arms, then disarms by itself before climbing: send `rc 3 1700` right after `arm throttle`.
3. `mode QLOITER` unknown: the command is missing `-f quadplane`. Restart with `-w`.
4. In FBWA it sinks or stays slow: `rc 3 1800`.
5. No windows open: WSLg (Linux windows on Windows) is broken. Start without them: `env -u DISPLAY sim_vehicle.py -v ArduPlane -f quadplane -L CMAC --no-wsl2-network -w`. Everything works, without the map. Update WSL with `wsl --update` in PowerShell to fix the windows.
6. The map is grey: pick another map provider in the map window, View > Service. The aircraft icon works anyway.

## Step 9.5: Stop SITL cleanly (YOU)

Do: click the Ubuntu window with the MAVProxy prompt, press Ctrl+C. Then:

```bash
pgrep -a arduplane ; pgrep -a mavproxy
```

Expect: nothing listed.

If it fails: `pkill -f arduplane ; pkill -f mavproxy`. A leftover process causes "port already in use" on the next start. Last resort: `wsl --shutdown` in PowerShell.

## Step 9.6: Stop MAVProxy from changing the message rates (YOU)

Why: stage 10 asks SITL for 50 messages per second. MAVProxy, left alone, keeps asking for 4 per second, and the two requests fight. One setting stops MAVProxy doing it. MAVProxy runs the commands in the file `~/.mavinit.scr` every time it starts.

Do: in Ubuntu:

```bash
echo "set streamrate -1" > ~/.mavinit.scr
```

Expect: start SITL as in 9.4 (without `-w`), then type `set streamrate` at the prompt. It prints `-1`.

If it fails: it prints `4`: the file is not read on your MAVProxy version. Type `set streamrate -1` by hand after every SITL start, until stage 12's launcher does it.

## Step 9.7: Mission Planner (optional) (YOU)

Mission Planner is a Windows ground station: a second view of the flight with map, HUD and parameter lists. It is optional and for you only, never needed by the game.

Do: install Mission Planner from ardupilot.org. Start SITL first, then Mission Planner. If it does not connect by itself: top right, choose **UDP**, **Connect**, port `14550`. Allow it through the firewall on private networks if asked.

Expect: the Mission Planner map shows the aircraft at the same place as the MAVProxy map.

If it fails: at the MAVProxy prompt type `output`. With mirrored networking it should list `127.0.0.1:14550`. If not: `output add 127.0.0.1:14550`. Only one program can listen on a port: close QGroundControl or a second Mission Planner.

## Step 9.8: Write down the start command and home (YOU)

Do: in Ubuntu:

```bash
grep -n '^CMAC=' ~/ardupilot/Tools/autotest/locations.txt
cd ~/ardupilot && git log -1 --format='%H %cd'
```

Expect: `CMAC=-35.363261,149.165230,584,353` (latitude, longitude, altitude, heading) and one commit line. The game uses exactly this home (`game-trainer` conventions). If your file shows different numbers, tell the Assistant: `FlightView` and `SimAutopilot` hold these values.

## Stage 9 checkpoint

From a cold start (`wsl --shutdown` first):

| # | Test | Pass |
| --- | --- | --- |
| 1 | Start command from 9.4 (without `-w`) in a new Ubuntu window | Prompt, console and map, no error |
| 2 | `mode QLOITER`, `arm throttle`, `rc 3 1700`, then `rc 3 1500` | Climbs, then holds height 10 s |
| 3 | `rc 3 1700`, `mode FBWA` | Flies forward as a plane, airspeed rising |
| 4 | `mode QRTL` | Comes home, lands, disarms |
| 5 | `set streamrate` | Prints -1 |
| 6 | `output` | Lists an address on `127.0.0.1` |

Commit nothing in the Unity project; this stage changes only WSL.

## Write down

Ubuntu version, ArduPilot commit and date from 9.8, the exact start command, mirrored networking yes or no, `.wslconfig` contents, Mission Planner version if used.
