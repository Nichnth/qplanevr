using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;

// Reads the radio (USB HID joystick), applies calibration, sends 8 PWM values to RcLink.
public class RcInput : MonoBehaviour
{
    [Serializable]
    public class Axis
    {
        public string control = "";      // control name from the Phase 3 axis map, e.g. "stick/x"
        public float min = -1f, center = 0f, max = 1f;
        public bool reversed;
        public float deadband = 0.03f;
        public bool isThrottle;          // no centre, no deadband
        [NonSerialized] public AxisControl c;
        [NonSerialized] public float raw;
    }

    [Serializable]
    public class Config
    {
        public string deviceNameContains = "";   // empty: first joystick or gamepad found
        public Axis roll = new Axis(), pitch = new Axis(),
                    throttle = new Axis { isThrottle = true }, yaw = new Axis();
        // Switches use only control, min, max (from calibration) and reversed.
        public Axis armSwitch = new Axis(), modeSwitch3 = new Axis(), modeSwitch2 = new Axis();
        public bool modeFromMixer;   // 5.2.3 fallback: Mode Switch 3 already carries six levels
    }

    public RcLink link;
    public Config cfg = new Config();
    // Slot centres documented for a six-position mode channel.
    public ushort[] modePwm = { 1165, 1295, 1425, 1555, 1685, 1815 };
    public string Status { get; private set; } = "";

    InputDevice dev;
    bool calibrating, armSeenLow;
    readonly ushort[] pwm = new ushort[8];
    public ushort Pwm(int i) { return pwm[i]; }   // Phase 9 (step 9.3.2)
    const string Key = "rc_cfg_v2";

    void Awake()
    {
        if (PlayerPrefs.HasKey(Key)) JsonUtility.FromJsonOverwrite(PlayerPrefs.GetString(Key), cfg);
    }

    InputDevice Find()
    {
        foreach (InputDevice d in InputSystem.devices)
        {
            if (!(d is Joystick) && !(d is Gamepad)) continue;
            string n = d.displayName ?? d.name;
            if (cfg.deviceNameContains.Length > 0 &&
                n.IndexOf(cfg.deviceNameContains, StringComparison.OrdinalIgnoreCase) < 0) continue;
            return d;
        }
        return null;
    }

    AxisControl Get(string path)
    {
        return string.IsNullOrEmpty(path) ? null : dev.TryGetChildControl<AxisControl>(path);
    }

    // Sticks first (roll, pitch, throttle, yaw), then the three switches.
    Axis[] All()
    {
        return new[] { cfg.roll, cfg.pitch, cfg.throttle, cfg.yaw,
                       cfg.armSwitch, cfg.modeSwitch3, cfg.modeSwitch2 };
    }

    void Bind()
    {
        foreach (Axis a in All()) a.c = Get(a.control);
    }

    static ushort ToPwm(Axis a)
    {
        float v;
        if (a.isThrottle)
        {
            float span = a.max - a.min;
            v = span > 0.01f ? Mathf.Clamp01((a.raw - a.min) / span) * 2f - 1f : -1f;
        }
        else
        {
            float span = a.raw < a.center ? a.center - a.min : a.max - a.center;
            v = span > 0.01f ? Mathf.Clamp((a.raw - a.center) / span, -1f, 1f) : 0f;
            float m = Mathf.Abs(v);
            v = m < a.deadband ? 0f : Mathf.Sign(v) * (m - a.deadband) / (1f - a.deadband);
        }
        if (a.reversed) v = -v;
        return (ushort)Mathf.RoundToInt(1500f + 500f * v);
    }

    // Switch position as -1..+1 from the calibrated end values, whatever range the
    // Input System reports for that axis (-1..1 or 0..1). Uncalibrated: raw value.
    static float Sw(Axis a)
    {
        if (a.c == null) return 0f;
        float span = a.max - a.min;
        float v = span > 0.1f ? 2f * (a.raw - a.min) / span - 1f : a.raw;
        return a.reversed ? -v : v;
    }

    void Update()
    {
        if (dev == null || !dev.added)
        {
            dev = Find();
            if (dev == null) { Status = "RADIO: not found"; return; }   // no SetChannels: overrides stop
            Bind();
        }
        Axis[] all = All();
        for (int i = 0; i < all.Length; i++)
        {
            Axis a = all[i];
            if (a.c == null)
            {
                if (i < 4) { Status = "RADIO: control '" + a.control + "' missing"; return; }
                continue;                               // switch not configured
            }
            a.raw = a.c.ReadValue();
            if (calibrating) { a.min = Mathf.Min(a.min, a.raw); a.max = Mathf.Max(a.max, a.raw); }
        }
        if (calibrating) { Status = "CALIBRATING: sticks to every corner, every switch through every position"; return; }

        for (int i = 0; i < 4; i++) pwm[i] = ToPwm(all[i]);
        pwm[4] = 65535; pwm[5] = 65535;                 // channels 5 and 6: leave alone

        bool armHigh = Sw(cfg.armSwitch) > 0.33f;
        if (!armSeenLow) { if (!armHigh) armSeenLow = true; armHigh = false; }  // never start armed
        pwm[6] = (ushort)(cfg.armSwitch.c == null ? 65535 : armHigh ? 2000 : 1000);

        int slot = 0;
        if (cfg.modeSwitch3.c == null) pwm[7] = 65535;
        else if (cfg.modeFromMixer)                     // raw six-level channel, assumed -1..+1
            pwm[7] = (ushort)Mathf.RoundToInt(1500f + 500f * Mathf.Clamp(cfg.modeSwitch3.raw, -1f, 1f));
        else
        {
            float s3 = Sw(cfg.modeSwitch3);
            int pos3 = s3 < -0.33f ? 0 : s3 > 0.33f ? 2 : 1;
            int pos2 = Sw(cfg.modeSwitch2) > 0.33f ? 1 : 0;
            slot = pos2 * 3 + pos3;
            pwm[7] = modePwm[slot];
        }

        if (link != null) link.SetChannels(pwm);
        Status = "RC " + pwm[0] + " " + pwm[1] + " " + pwm[2] + " " + pwm[3] +
                 "  arm " + pwm[6] + "  ch8 " + pwm[7] + "  slot " + (slot + 1);
    }

    // Overrides stop while calibrating: calibrate on the ground only.
    [ContextMenu("Start calibration")]
    public void StartCalibration()
    {
        foreach (Axis a in All()) { a.min = a.raw; a.max = a.raw; }
        calibrating = true;
    }

    // Call with roll, pitch and yaw released to centre.
    [ContextMenu("End calibration")]
    public void EndCalibration()
    {
        Axis[] all = All();
        for (int i = 0; i < 4; i++) all[i].center = all[i].isThrottle ? (all[i].min + all[i].max) * 0.5f : all[i].raw;
        calibrating = false;
        PlayerPrefs.SetString(Key, JsonUtility.ToJson(cfg));
        PlayerPrefs.Save();
    }

    [ContextMenu("Log controls")]
    public void LogControls()
    {
        if (dev == null) { Debug.Log("No radio device"); return; }
        foreach (InputControl c in dev.allControls)
            if (c is AxisControl)
                Debug.Log(c.path.Substring(dev.path.Length + 1) + " = " + ((AxisControl)c).ReadValue());
    }

    [ContextMenu("Forget saved configuration")]
    public void Forget() { PlayerPrefs.DeleteKey(Key); }
}
