---
name: game-11-radio
description: Stage 11 of the VR quadplane trainer - the RadioMaster Pocket (EdgeTX) as a USB joystick on the Windows PC, simulator model with RF off, switch mixes, RcInput configuration and calibration, arming and mode switching from the radio, how-to toggle on SE, failsafe tests, latency, and switching the menu and logger from the Touch controllers to the radio. Activate when the user works on stage 11 or names a step 11.x.
---

# Stage 11: Fly with the RadioMaster radio

Follow the `game-trainer` skill rules. Stage 10 must be done: SITL flies in the game with the Touch controllers through `VirtualRadioLink`.

What this stage does: the trainee should fly with the same kind of radio as on the real aircraft. The RadioMaster Pocket plugs into the PC with a USB cable and shows up as a joystick. `RcInput` (created in stage 10, still disabled) reads it, applies a calibration, and hands the same eight channels to `RcLink` that `VirtualRadioLink` handed over until now. The pilot holds the radio and wears the headset. The Touch controllers stay available for menus (trigger), recentring and the FPV panel.

No new code. One small edit to two existing scripts in step 11.9.

Safety: the radio model used here must have **both RF modules OFF** (step 11.2). A radio bound to a real aircraft and transmitting while you practise arming is a real hazard.

Result: a complete SITL flight with the radio only.

## Step 11.0 (Assistant): look at the project

Check and report: `RC` exists with **Rc Link** (Own Socket off) and **Rc Input** (disabled); `Radio` has **Virtual Radio Link**; `Mavlink` uses the real bridge (no "GAME TRACK STAND-IN" comment) with `Rc Link` = `RC`; `sitl/params/trainer.parm` exists in the repository. If any is missing, say so and stop: stage 10 (`game-10-mavlink`) builds them.

## Step 11.1: Read the radio's firmware version (YOU)

Do: radio on. Press **SYS**, then **PAGE>** until the page **VERSION** shows. Write down the VERS line.

Expect: EdgeTX 2.x. The channel-to-axis order below applies to EdgeTX 2.9 and later. On an older version it is found by test anyway (step 11.5).

If it fails: the splash says OpenTX: menu names differ slightly; continue, everything is checked by test.

## Step 11.2: A simulator model with RF off (YOU)

Do:
1. **SYS** > PAGE> to **RADIO SETUP**, scroll to **USB Mode**, set **Ask**.
2. **MDL**: choose an empty slot, create a model, name it `VRSIM`.
3. In its **SETUP** page: **Internal RF** Mode **OFF**. **External RF** Mode **OFF**. **USB Joystick** **Classic**.

Expect: both RF modes read OFF.

If it fails: a throttle or switch warning blocks the model: throttle stick down, switches up. No USB Joystick line: older EdgeTX; Classic is the only behaviour, continue.

## Step 11.3: Put the switches on channels (YOU)

Why: over USB the radio sends its output channels, not its switches. A switch is invisible to the PC until a mix puts it on a channel. In Classic mode channels 1 to 8 become joystick axes and channels 9 and up become buttons. Three-position switches need an axis, so they go on channels 5 to 8.

Do: on the `VRSIM` model's **MIXES** page, one mix per channel, weight 100, no curve, no switch condition:

| Channel | Source | What it is for |
| --- | --- | --- |
| CH1 to CH4 | the four sticks (already there) | roll, pitch, throttle, yaw, in the radio's own order |
| CH5 | SA (2 positions, left shoulder) | arm / disarm |
| CH6 | SB (3 positions) | mode switch |
| CH7 | SC (3 positions) | spare |
| CH8 | SD (2 positions, right shoulder) | mode set "fly" / "recover" |
| CH9 | SE (push button) | how-to panel |

To add a mix: highlight the CH line, long-press the wheel, edit, set **Source** (move the switch while the Source field is selected and EdgeTX picks it), exit with RTN. Write down the stick order of CH1 to CH4 (for example Ail, Ele, Thr, Rud).

Expect: on the radio's channel monitor every channel moves with its control; SB and SC give three positions, SA and SD two.

If it fails: a bar does not move: re-edit the mix and move the control while Source is selected.

## Step 11.4: Connect to Windows (YOU)

Do:
1. Radio on, `VRSIM` selected. Plug a USB-C **data** cable into the radio's **data** port and into the PC. Only the data port makes the radio ask for a USB mode. Mark it with tape.
2. On the radio choose **USB Joystick (HID)**.
3. Win+R, `joy.cpl`, Enter. Select the controller, **Properties**. Move every stick and switch, press SE.

Expect: one game controller listed (the name may be another RadioMaster radio). Sticks and switches move axes across the full range; SE lights button 1.

If it fails:
1. No prompt on the radio: wrong port or a charge-only cable. Try the other socket and another cable.
2. Prompt but nothing in `joy.cpl`: unplug, replug, choose Joystick again.
3. Sticks do not move: wrong model selected, or the sticks need calibration on the radio (SYS > HARDWARE > Calibration).

## Step 11.5: Find the control names in Unity (CHECK, then YOU)

Do:
1. Radio plugged in. On `RC`, enable **Rc Input**. On `Radio`, disable **Virtual Radio Link** (only one source may feed `RcLink`).
2. Play (SITL not needed). Right-click the **Rc Input** header > **Log controls**. The Console lists every axis of the radio as `name = value`.
3. Move one control at a time and run **Log controls** again; note which name changes. Do this for the four sticks, SA, SB and SD.
4. For SE (a button, not listed by Log controls): `Window > Analysis > Input Debugger`, double-click the radio device, press SE and note the control that changes (for example `button1` or `trigger`).

Expect: a list such as `stick/x`, `stick/y`, `z`, `rx`, `ry`, `rz`, `slider`... with one name per stick and switch, and one button name for SE.

If it fails:
1. Console says `No radio device`: the Input System does not see it as Joystick or Gamepad. In the Input Debugger, see how it is listed, and put part of its name into `Cfg > Device Name Contains`.
2. A switch does not appear: its mix is missing (step 11.3).

## Step 11.6: Configure and calibrate (CHECK, then YOU)

Do:
1. Stop Play. On **Rc Input**, `Cfg`: type the control names from 11.5 into `Roll`, `Pitch`, `Throttle`, `Yaw` > `Control`, and `Arm Switch` (SA), `Mode Switch 3` (SB), `Mode Switch 2` (SD) > `Control`.
2. Play. Right-click Rc Input > **Start calibration**. Move both sticks into every corner twice; flip SA, SB, SD through every position. Release roll, pitch and yaw to the centre. **End calibration**. (It saves the calibration on this PC; it survives leaving Play mode.)
3. Start SITL (stage 10 step 10.7 command). In the MAVProxy prompt: `graph RC_CHANNELS.chan1_raw RC_CHANNELS.chan2_raw RC_CHANNELS.chan3_raw RC_CHANNELS.chan4_raw` (or watch the RC line on the debug panel).
4. Move one stick at a time:

| Action | Must change | Direction |
| --- | --- | --- |
| Roll stick right | channel 1 only | up, towards 2000 |
| Throttle stick up | channel 3 only | up; fully down reads 1000 |
| Yaw stick right | channel 4 only | up |
| Pitch stick back | channel 2 only | settled by flying in step 11.7 |

5. Wrong channel: swap the control names. Wrong direction: tick `Reversed` on that axis. Then calibrate again.
6. Switches: the RC line's `arm` must read 1000 with SA in the position you want as "disarmed". `slot` must count 1, 2, 3 as SB goes up to down with SD in "fly", and 4, 5, 6 with SD in "recover". Use `Reversed` inside `Arm Switch`, `Mode Switch 3`, `Mode Switch 2`, then calibrate again.
7. To keep the values in the scene too: in Play mode right-click Rc Input > Copy Component; after stopping, Paste Component Values. Save the scene.

Expect: centred sticks read 1500 (within 2), the ends reach 1000 and 2000, throttle down reads 1000, and the tables hold.

If it fails:
1. Ends stop short (for example 1080 to 1920): calibrate again, moving slowly into the corners.
2. Centre jitters 1498 to 1502: `Deadband` 0.05.
3. `arm` stays 1000 with SA high: the app waits to see SA low once after start (safety). Flip SA low, then high.
4. `RADIO: control '...' missing`: a name is mistyped. Copy it from the Console. Old names come back after a restart: right-click > **Forget saved configuration**, then set the names again.

## Step 11.7: Arm, modes, fly (YOU)

Do, SITL running, Play, headset on:
1. SD "fly", SB up (QLOITER), throttle fully down. Wait until no new `PreArm` lines appear for a few seconds. Flip SA to armed. Flip it back to disarm. Arm again.
2. Disarmed on the ground: move SB and SD through all six combinations and watch the mode name.
3. Fly: QLOITER, climb to 20 m, throttle to the middle, small roll/pitch/yaw inputs. **Pull the pitch stick back: the aircraft must move backwards (nose up).** SB middle (QHOVER). Climb to 50 m. SB down (FBWA), throttle three quarters, one wide circuit home. SB middle (back-transition). SD down with SB middle (QRTL), or QLAND overhead. After touchdown, SA to disarmed.

Expect: `ARMED` within a second of SA; the mode name follows the mode table within about a second; the flight completes and ends disarmed. No MAVProxy command needed.

If it fails:
1. Arming refused: read the newest status lines; throttle not at 1000 (recalibrate), mode QLAND/QRTL (arming is refused there), SITL under a minute old, or `arm` not reaching 2000.
2. `slot` changes but the mode does not: `FLTMODE_CH` or the slots are not loaded (stage 10 step 10.7). A MAVProxy `rc 8` override still active: `rc 8 0`.
3. Pull back moves the aircraft forwards: tick `Reversed` on Pitch, calibrate again.
4. The aircraft flips at takeoff: channels swapped or reversed. Disarm, redo 11.6.
5. Fallback: switch `Virtual Radio Link` back on and `Rc Input` off to keep flying with the controllers.

## Step 11.8: Unplug and pause tests (YOU)

Do, hovering in QLOITER at 20 m, each one once:
1. Press the Editor's Pause for 10 s, then unpause.
2. Unplug the radio's USB cable for 10 s, plug it back.
3. Quit Play mode in the air.

Expect: in all three the RC line shows `RC OFF` within a quarter of a second (item 2: `RADIO: not found`), and about 1 s later SITL reports an RC failsafe and lands (QLAND). It never disarms in the air. After reconnecting, overrides resume; check SA before reconnecting, because an SA left in "armed" re-arms nothing but a low SA disarms on the ground.

If it fails: `RC ON` continues after unplugging: Windows still lists the device with frozen values. Note it; the trainee must not unplug in flight. Disarm and fall: `SIM_RC_FAIL` is not 1 (stage 10 step 10.7).

## Step 11.9: Menu, logger and how-to panel use the radio (AI, then CHECK)

Why: the menu shows the radio's status line, the logger records stick positions for the smoothness metric, and SE opens the how-to panel.

Do:
1. In `Assets/Scripts/Training/MainMenu.cs` change the line `public VirtualRadio rcInput;` to `public RcInput rcInput;`. Change nothing else.
2. In `Assets/Scripts/Logging/FlightLogger.cs` change the line `public VirtualRadio rc;` to `public RcInput rc;`. Change nothing else.
3. `MenuCanvas` > Main Menu: `Rc Input` = `RC`. `Logging` > Flight Logger: `Rc` = `RC`.
4. `HowToCanvas` (How To Toggle): `Radio Control` = the SE button name from step 11.5, `Radio Name Contains` = the same text as Rc Input's `Device Name Contains` (empty if that is empty).
5. Hide the Touch-radio panel: disable `RadioCanvas` (it shows the controller layout, which no longer applies). Keep `Radio` (Virtual Radio) in the scene with **Virtual Radio Link** disabled; it is the fallback.
6. Save the scene.

Expect: compiles. The menu shows the `RC ...` line from the radio. Pressing SE opens and closes the how-to panel. A test run's CSV has moving `rc1` to `rc4` columns.

If it fails: `Pwm` not found on `RcInput`: the stage 10 file lacks the line `public ushort Pwm(int i)`; recreate `RcInput.cs` from stage 10's `references/scripts.md`. To go back to the controllers: undo items 1 to 2 (`git checkout` those two files), enable `Virtual Radio Link` and `RadioCanvas`, disable `Rc Input`.

## Step 11.10: Latency (YOU)

Why: above roughly 100 ms the aircraft feels detached from the sticks; the study report should give the figure.

Do:
1. MAVProxy: `param show RC6_OPTION` must be 0.
2. `RC` > Rc Link: tick `Latency Probe`. Play for two minutes with the radio connected (SITL running). Read the `loop ms` line: mean, max, count, missed. Untick `Latency Probe` afterwards.

Expect: a mean of a few tens of milliseconds (everything is on one PC). `missed` 0 or very low. Resolution is about 20 ms.

If it fails: no `loop ms` line: SITL does not send RC_CHANNELS fast enough; read the `ack` line on the debug panel. Fallback: film the radio and the monitor at 240 fps with a phone and count frames from stick movement to aircraft movement (median of ten flicks).

## Stage 11 checkpoint

SITL started with the stage 10 command; nothing typed into MAVProxy from item 2 on.

| # | Test | Pass |
| --- | --- | --- |
| 1 | Start SITL, Play | `DISARMED`, a mode name, `RC ON` rising |
| 2 | Arm with SA in QLOITER | `ARMED` |
| 3 | Take off to 20 m, hover 20 s | Height held within a few metres |
| 4 | QHOVER, 50 m, FBWA circuit | Transition completes; mode names match the table |
| 5 | Back-transition, QRTL or QLAND | Lands near home, disarms |
| 6 | Pause in a hover | RC failsafe QLAND, no disarm in the air |
| 7 | Latency | Recorded; under 100 ms or the excess explained |
| 8 | Git | `git commit -m "Stage 11: radio"`, `git tag stage-11` |

## Write down

EdgeTX version; stick order CH1 to CH4; the control names from 11.5; reversed axes; latency figure; what each unplug and pause test did.
