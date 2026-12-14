using System;
using System.Globalization;
using TMPro;
using UnityEngine;

public class FpvHud : MonoBehaviour
{
    public MavLinkBridge bridge;
    public TMP_Text modeText, armText, batteryText, bottomText, banner;
    public float updateHz = 10f;
    public float linkTimeoutSeconds = 2f;
    public int lowBatteryPercent = 30;

    static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
    static readonly Color ArmedColor = new Color(1f, 0.45f, 0.2f), SafeColor = new Color(0.6f, 1f, 0.6f);
    float next;
    bool sized;
    bool haveFirst; int firstLatE7, firstLonE7;

    public static string ModeName(uint m)
    {
        switch (m)
        {
            case 0: return "MANUAL"; case 1: return "CIRCLE"; case 2: return "STABILIZE";
            case 3: return "TRAINING"; case 4: return "ACRO"; case 5: return "FBWA";
            case 6: return "FBWB"; case 7: return "CRUISE"; case 8: return "AUTOTUNE";
            case 10: return "AUTO"; case 11: return "RTL"; case 12: return "LOITER";
            case 13: return "TAKEOFF"; case 14: return "AVOID_ADSB"; case 15: return "GUIDED";
            case 16: return "INITIALISING"; case 17: return "QSTABILIZE"; case 18: return "QHOVER";
            case 19: return "QLOITER"; case 20: return "QLAND"; case 21: return "QRTL";
            case 22: return "QAUTOTUNE"; case 23: return "QACRO"; case 24: return "THERMAL";
            case 25: return "LOITER_ALT_QLAND"; case 26: return "AUTOLAND";
            default: return "MODE " + m;
        }
    }

    // Flat-earth distance, fine for the few kilometres of a training field.
    public static double DistanceM(int latAE7, int lonAE7, int latBE7, int lonBE7)
    {
        const double R = 6371000.0, k = 1e-7 * Math.PI / 180.0;
        double dLat = (latBE7 - latAE7) * k;
        double dLon = (lonBE7 - lonAE7) * k * Math.Cos(latAE7 * k);
        return R * Math.Sqrt(dLat * dLat + dLon * dLon);
    }

    void Update()
    {
        if (bridge == null || Time.unscaledTime < next) return;
        next = Time.unscaledTime + 1f / Mathf.Max(1f, updateHz);

        MavState s = bridge.GetState();
        MavStats st = bridge.GetStats();
        if (!sized && bottomText != null)
        {
            // the bottom band now holds three lines (flight data and the radio); shrink to fit, never grow
            sized = true;
            bottomText.enableAutoSizing = true;
            bottomText.fontSizeMax = bottomText.fontSize;
            bottomText.fontSizeMin = bottomText.fontSize * 0.5f;
        }
        bool link = s.hasHeartbeat && MavLinkBridge.Now - st.lastFrameTime < linkTimeoutSeconds;
        banner.text = link ? "" : st.ok == 0 ? "NO LINK\n<size=50%>Is SITL running?</size>" : "NO LINK";
        if (!s.hasHeartbeat) { modeText.text = "--"; armText.text = ""; batteryText.text = ""; bottomText.text = RadioLine(); return; }

        modeText.text = ModeName(s.customMode);
        armText.text = s.Armed ? "ARMED" : "DISARMED";
        armText.color = s.Armed ? ArmedColor : SafeColor;

        if (!s.hasBattery) { batteryText.text = "BAT --"; batteryText.color = Color.white; }
        else if (s.batteryMv == 0 || s.batteryMv == ushort.MaxValue) { batteryText.text = "BAT n/a"; batteryText.color = Color.white; }
        else
        {
            string v = (s.batteryMv / 1000f).ToString("0.0", Inv) + "V";
            batteryText.text = s.batteryPct >= 0 ? v + " " + s.batteryPct + "%" : v;
            batteryText.color = s.batteryPct >= 0 && s.batteryPct < lowBatteryPercent ? new Color(1f, 0.63f, 0.65f) : Color.white;
        }

        string alt = s.hasPosition ? (s.position.relAltMm / 1000f).ToString("0.0", Inv) : "--";
        string home = "--";
        if (s.hasPosition)
        {
            if (!haveFirst) { haveFirst = true; firstLatE7 = s.position.latE7; firstLonE7 = s.position.lonE7; }
            if (s.hasHome) home = DistanceM(s.homeLatE7, s.homeLonE7, s.position.latE7, s.position.lonE7).ToString("0", Inv) + "m";
            else home = DistanceM(firstLatE7, firstLonE7, s.position.latE7, s.position.lonE7).ToString("0", Inv) + "m*";
        }
        bottomText.text =
            "ALT " + alt + "m  VS " + s.climb.ToString("+0.0;-0.0", Inv) + "  HDG " + ((s.heading % 360 + 360) % 360).ToString("000", Inv) + "\n" +
            "AS " + s.airspeed.ToString("0.0", Inv) + "  GS " + s.groundspeed.ToString("0.0", Inv) + " m/s  HOME " + home + "\n" +
            RadioLine();
    }

    // Radio input: throttle, the other sticks (-100..100) and the mode switches. RadioMaster when connected, else Touch.
    static string RadioLine()
    {
        RcInput rc = RcInput.Current;
        if (rc != null && rc.Calibrating) return "RADIO: calibrating";
        if (rc == null || !rc.Connected)
        {
            VirtualRadio v = FindVirtual();
            if (v == null || !v.isActiveAndEnabled) return "RADIO: not found";
            return "THR " + Mathf.RoundToInt(v.Throttle01 * 100f) + "%  Y " + Pwm(v.Pwm(3)) + " P " + Pwm(v.Pwm(1)) +
                   " R " + Pwm(v.Pwm(0)) + "  SB " + SbName[Mathf.Clamp(v.SB, 0, 2)] + "  SD " + (v.SD ? "dn" : "up") + " Touch";
        }
        return "THR " + Mathf.RoundToInt(rc.Throttle01 * 100f) + "%  Y " + Pct(rc.Yaw) + " P " + Pct(rc.Pitch) +
               " R " + Pct(rc.Roll) + "  SB " + SbName[Mathf.Clamp(rc.SB, 0, 2)] + "  SD " + (rc.SD ? "dn" : "up");
    }

    static readonly string[] SbName = { "up", "mid", "dn" };
    static string Pwm(ushort p) { return Pct((p - 1500) / 500f); }
    static string Pct(float v) { return Mathf.RoundToInt(v * 100f).ToString("+0;-0;0", Inv); }

    static VirtualRadio virt; static float nextVirt;
    static VirtualRadio FindVirtual()
    {
        if (virt == null && Time.unscaledTime >= nextVirt) { nextVirt = Time.unscaledTime + 2f; virt = FindFirstObjectByType<VirtualRadio>(); }
        return virt;
    }
}
