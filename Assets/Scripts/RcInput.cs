using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;

// Game stage 11: the RadioMaster Pocket over USB (EdgeTX "USB Joystick (HID)" mode) as the flight radio.
//
// Radio channels (the Pocket's mixer), read as joystick axes:
//   CH1 Rudder   CH2 Elevator   CH3 Throttle   CH4 Aileron
//   CH5 SA (2 positions)   CH6 SB (3 positions)   CH7 SC (3 positions)   CH8 SD (2 positions)
// EdgeTX "Classic" joystick mode sends CH1..CH8 as the axes X, Y, Z, Rx, Ry, Rz, Slider, Dial; the default
// control paths below are those axes as Unity names them. Check them with the context menu "Log controls".
//
// This script only gathers the radio and passes it to SITL (RC_CHANNELS_OVERRIDE through RcLink); arming,
// failsafes and modes are SITL's job. Output, in ArduPilot's default order (RCMAP 1 roll, 2 pitch, 3 throttle, 4 yaw):
//   1 roll (CH4)  2 pitch (CH2)  3 throttle (CH3)  4 yaw (CH1)  5, 6 not sent (65535)
//   7 not sent by default (sendSAOnCh7: SA as the RC7_OPTION 153 arm switch)
//   8 flight-mode slot from SB and SD (FLTMODE_CH 8 needs six levels; one 2-position switch alone gives two)
// So arming is whatever SITL does with the sticks: ArduPlane's ARMING_RUDDER arms with throttle down and
// rudder right (hold about 2 s), and disarms with rudder left when landed.
// SA and SC are read (properties SA, SC) but not sent unless asked.
//
// Unity normally stops reading joysticks when its window is not focused (clicking the SITL terminal does that);
// keepReadingInBackground turns that off at runtime (Project Settings are not touched).
//
// When this component is enabled and the radio is plugged in, it takes over from the Touch controllers
// (VirtualRadioLink stops feeding RcLink). Unplug the radio and the Touch controllers fly again.
public class RcInput : MonoBehaviour
{
    [Serializable]
    public class Channel
    {
        public string name = "";
        public string control = "";              // control path on the joystick, e.g. "stick/x" or "rz"
        public float min = -1f, center = 0f, max = 1f;   // raw values, set by calibration
        public bool reversed;
        [NonSerialized] public AxisControl c;
        [NonSerialized] public float raw;
    }

    [Serializable]
    class Saved { public string device; public Channel[] channels; }

    // Indices into channels (radio channel number minus 1).
    public const int Rud = 0, Ele = 1, Thr = 2, Ail = 3, ChSA = 4, ChSB = 5, ChSC = 6, ChSD = 7;

    public RcLink link;
    public string deviceNameContains = "";        // empty: the first joystick, preferring RadioMaster / EdgeTX names
    public Channel[] channels =
    {
        new Channel { name = "CH1 Rudder",   control = "stick/x" },
        new Channel { name = "CH2 Elevator", control = "stick/y" },
        new Channel { name = "CH3 Throttle", control = "z" },
        new Channel { name = "CH4 Aileron",  control = "rx" },
        new Channel { name = "CH5 SA",       control = "ry" },
        new Channel { name = "CH6 SB",       control = "rz" },
        new Channel { name = "CH7 SC",       control = "slider" },
        new Channel { name = "CH8 SD",       control = "dial" },
    };
    [Range(0f, 0.2f)] public float deadband = 0.02f;   // sticks only; trims and expo stay on the radio
    public bool armIsSwitchDown = true;           // SA down = ARM (EdgeTX: up -100, down +100)
    public bool sendSAOnCh7;                      // off: arming follows SITL (rudder arming); on: SA drives RC channel 7
    public bool keepReadingInBackground = true;   // keep reading the radio when Unity is not the focused window
    public bool useSavedCalibration = true;       // load the last calibration (PlayerPrefs) at start
    // Slot centres for FLTMODE1..6 (Phase 5): SD up: SB up QLOITER, middle QHOVER, down FBWA;
    // SD down: SB up QLAND, middle QRTL, down QSTABILIZE.
    public ushort[] modePwm = { 1165, 1295, 1425, 1555, 1685, 1815 };

    public static RcInput Current { get; private set; }
    public bool Connected { get; private set; }   // radio found and all four sticks readable
    public bool Calibrating { get; private set; }
    public bool SA { get; private set; }          // true = ARM position
    public int SB { get; private set; }           // 0 up, 1 middle, 2 down
    public int SC { get; private set; }           // 0 up, 1 middle, 2 down (spare, not sent)
    public bool SD { get; private set; }          // false = up ("fly"), true = down ("recover")
    public float Throttle01 { get; private set; }
    public float Roll { get; private set; }         // aileron stick, -1 left .. +1 right
    public float Pitch { get; private set; }        // elevator stick, same sense as RC channel 2 (+1 = high PWM)
    public float Yaw { get; private set; }          // rudder stick, -1 left .. +1 right
    // Set by the starting guide: the rudder goes to SITL centred, so the arming practice cannot arm the aircraft.
    public static bool CentreYawForGuide;
    public string DeviceName { get; private set; } = "";
    public string Status { get; private set; } = "RADIO: not found";

    InputDevice dev;
    bool loggedMissing;
    float nextStatus, nextSearch;
    readonly ushort[] pwm = { 1500, 1500, 1000, 1500, 65535, 65535, 1000, 1165 };
    static readonly string[] PosName = { "up", "middle", "down" };
    const string Key = "rc_cfg_v3";

    // 0 roll, 1 pitch, 2 throttle, 3 yaw, ... 6 arm, 7 mode (same accessor as VirtualRadio).
    public ushort Pwm(int i) { return pwm[i]; }

    void Awake()
    {
        if (!useSavedCalibration || !PlayerPrefs.HasKey(Key)) return;
        var s = new Saved();
        JsonUtility.FromJsonOverwrite(PlayerPrefs.GetString(Key), s);
        if (s.channels != null && s.channels.Length == 8) { channels = s.channels; deviceNameContains = s.device ?? ""; }
    }

    void OnEnable()
    {
        Current = this;
        if (keepReadingInBackground)
        {
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
#if UNITY_EDITOR
            InputSystem.settings.editorInputBehaviorInPlayMode =
                InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
#endif
        }
    }

    void OnDisable()
    {
        if (Current == this) Current = null;
        Connected = false;
    }

    static bool Contains(string s, string part) { return s.IndexOf(part, StringComparison.OrdinalIgnoreCase) >= 0; }

    InputDevice Find()
    {
        InputDevice first = null;
        foreach (InputDevice d in InputSystem.devices)
        {
            if (!(d is Joystick)) continue;
            string n = d.displayName ?? d.name;
            if (deviceNameContains.Length > 0) { if (Contains(n, deviceNameContains)) return d; continue; }
            if (Contains(n, "radiomaster") || Contains(n, "edgetx") || Contains(n, "opentx") || Contains(n, "pocket")) return d;
            if (first == null) first = d;
        }
        return first;
    }

    void Bind()
    {
        foreach (Channel ch in channels)
            ch.c = string.IsNullOrEmpty(ch.control) ? null : dev.TryGetChildControl<AxisControl>(ch.control);
        var sb = new System.Text.StringBuilder("RcInput: radio '").Append(DeviceName).Append("' found.");
        foreach (Channel ch in channels)
            sb.Append("\n  ").Append(ch.name).Append(" -> '").Append(ch.control).Append("'")
              .Append(ch.c == null ? "  NOT FOUND" : "");
        Debug.Log(sb.ToString());
        LogControls();
    }

    // -1..+1 from the calibrated ends (works for axes Unity reports as -1..1 or 0..1).
    static float Norm(Channel ch)
    {
        float span = ch.max - ch.min;
        float v = span > 0.05f ? Mathf.Clamp(2f * (ch.raw - ch.min) / span - 1f, -1f, 1f) : Mathf.Clamp(ch.raw, -1f, 1f);
        return ch.reversed ? -v : v;
    }

    float Stick(Channel ch)
    {
        float lo = ch.center - ch.min, hi = ch.max - ch.center;
        float v = ch.raw < ch.center ? (lo > 0.01f ? (ch.raw - ch.center) / lo : 0f)
                                     : (hi > 0.01f ? (ch.raw - ch.center) / hi : 0f);
        v = Mathf.Clamp(v, -1f, 1f);
        float m = Mathf.Abs(v);
        v = m < deadband ? 0f : Mathf.Sign(v) * (m - deadband) / (1f - deadband);
        return ch.reversed ? -v : v;
    }

    static int Pos3(Channel ch) { float v = Norm(ch); return v < -0.33f ? 0 : v > 0.33f ? 2 : 1; }
    static bool Down(Channel ch) { return Norm(ch) > 0f; }
    static ushort P(float v) { return (ushort)Mathf.RoundToInt(1500f + 500f * Mathf.Clamp(v, -1f, 1f)); }

    void Update()
    {
        if (dev == null || !dev.added)
        {
            Connected = false;
            dev = null;
            if (Time.unscaledTime < nextSearch) return;
            nextSearch = Time.unscaledTime + 1f;
            dev = Find();
            if (dev == null)
            {
                Status = "RADIO: not found (USB Joystick mode on the Pocket?)";
                if (!loggedMissing)
                {
                    loggedMissing = true;
                    var sb = new System.Text.StringBuilder("RcInput: no joystick found. Devices Unity sees:");
                    foreach (InputDevice d in InputSystem.devices)
                        sb.Append("\n  ").Append(d.displayName ?? d.name).Append(" (").Append(d.layout).Append(')');
                    Debug.Log(sb.ToString());
                }
                return;
            }
            loggedMissing = false;
            DeviceName = dev.displayName ?? dev.name;
            Bind();
        }

        for (int i = 0; i < 4; i++)
            if (channels[i].c == null)
            {
                Connected = false;
                Status = "RADIO: " + channels[i].name + " control '" + channels[i].control + "' not found. Use Log controls.";
                return;
            }
        foreach (Channel ch in channels)
        {
            if (ch.c == null) continue;
            ch.raw = ch.c.ReadValue();
            if (Calibrating) { ch.min = Mathf.Min(ch.min, ch.raw); ch.max = Mathf.Max(ch.max, ch.raw); }
        }
        if (Calibrating)
        {
            Connected = false;                    // no RC to SITL while calibrating: do it on the ground
            Status = "CALIBRATING: every stick to every corner, every switch through every position, then End calibration";
            return;
        }
        Connected = true;

        // Sticks: ArduPilot order 1 roll, 2 pitch, 3 throttle, 4 yaw.
        Roll = Stick(channels[Ail]); Pitch = Stick(channels[Ele]); Yaw = Stick(channels[Rud]);
        pwm[0] = P(Roll);
        pwm[1] = P(Pitch);
        Channel t = channels[Thr];
        float span = t.max - t.min;
        Throttle01 = span > 0.05f ? Mathf.Clamp01((t.raw - t.min) / span) : 0f;
        if (t.reversed) Throttle01 = 1f - Throttle01;
        pwm[2] = (ushort)Mathf.RoundToInt(1000f + 1000f * Throttle01);
        pwm[3] = CentreYawForGuide ? (ushort)1500 : P(Yaw);
        pwm[4] = 65535; pwm[5] = 65535;           // channels 5 and 6: leave alone

        // Switches.
        bool saDown = channels[ChSA].c != null && Down(channels[ChSA]);
        SA = armIsSwitchDown ? saDown : !saDown;
        SB = channels[ChSB].c != null ? Pos3(channels[ChSB]) : 0;
        SC = channels[ChSC].c != null ? Pos3(channels[ChSC]) : 0;
        SD = channels[ChSD].c != null && Down(channels[ChSD]);

        pwm[6] = (ushort)(!sendSAOnCh7 || channels[ChSA].c == null ? 65535 : SA ? 2000 : 1000);
        pwm[7] = channels[ChSB].c == null && channels[ChSD].c == null ? (ushort)65535 : modePwm[(SD ? 3 : 0) + SB];

        if (link != null) link.SetChannels(pwm);

        if (Time.unscaledTime >= nextStatus)      // 5 Hz, not every frame
        {
            nextStatus = Time.unscaledTime + 0.2f;
            Status = "RADIO: " + DeviceName +
                     "\nSA " + (SA == armIsSwitchDown ? "down" : "up") + "  SB " + PosName[SB] + "  SC " + PosName[SC] +
                     "  SD " + (SD ? "down (recover)" : "up (fly)") +
                     "\nTHR " + Mathf.RoundToInt(Throttle01 * 100f) + "%  RC " + pwm[0] + " " + pwm[1] + " " + pwm[2] + " " + pwm[3] +
                     "  ch8 " + pwm[7] + (sendSAOnCh7 ? "  ch7 " + pwm[6] : "") +
                     (link != null && !link.LinkUp ? "\nNo heartbeat from SITL: nothing is sent" : "");
        }
    }

    // Overrides stop while calibrating: calibrate on the ground only.
    [ContextMenu("Start calibration")]
    public void StartCalibration()
    {
        foreach (Channel ch in channels) { ch.min = ch.raw; ch.max = ch.raw; }
        Calibrating = true;
    }

    // Call with rudder, elevator and aileron released to centre.
    [ContextMenu("End calibration")]
    public void EndCalibration()
    {
        if (!Calibrating) return;
        for (int i = 0; i < channels.Length; i++)
        {
            Channel ch = channels[i];
            ch.center = i == Rud || i == Ele || i == Ail ? ch.raw : (ch.min + ch.max) * 0.5f;
        }
        Calibrating = false;
        Save();
    }

    [ContextMenu("Save settings")]
    public void Save()
    {
        PlayerPrefs.SetString(Key, JsonUtility.ToJson(new Saved { device = deviceNameContains, channels = channels }));
        PlayerPrefs.Save();
    }

    // Lists every joystick and its axes with their current values: move one stick and see which line changes.
    [ContextMenu("Log controls")]
    public void LogControls()
    {
        bool any = false;
        foreach (InputDevice d in InputSystem.devices)
        {
            if (!(d is Joystick) && !(d is Gamepad)) continue;
            any = true;
            var sb = new System.Text.StringBuilder();
            sb.Append("Device '").Append(d.displayName ?? d.name).Append("'").Append(d == dev ? " (in use)" : "").Append('\n');
            foreach (InputControl c in d.allControls)
                if (c is AxisControl && !(c is ButtonControl))
                    sb.Append("  ").Append(c.path.Substring(d.path.Length + 1)).Append(" = ")
                      .Append(((AxisControl)c).ReadValue().ToString("F2")).Append('\n');
            Debug.Log(sb.ToString());
        }
        if (!any) Debug.Log("No joystick found. On the Pocket: plug in USB, choose 'USB Joystick (HID)'.");
    }

    [ContextMenu("Forget saved settings")]
    public void Forget() { PlayerPrefs.DeleteKey(Key); }
}
