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
        bool link = s.hasHeartbeat && MavLinkBridge.Now - st.lastFrameTime < linkTimeoutSeconds;
        banner.text = link ? "" : "NO LINK";
        if (!s.hasHeartbeat) { modeText.text = "--"; armText.text = ""; batteryText.text = ""; bottomText.text = ""; return; }

        modeText.text = ModeName(s.customMode);
        armText.text = s.Armed ? "ARMED" : "DISARMED";
        armText.color = s.Armed ? ArmedColor : SafeColor;

        if (!s.hasBattery) { batteryText.text = "BAT --"; batteryText.color = Color.white; }
        else if (s.batteryMv == 0 || s.batteryMv == ushort.MaxValue) { batteryText.text = "BAT n/a"; batteryText.color = Color.white; }
        else
        {
            string v = (s.batteryMv / 1000f).ToString("0.0", Inv) + "V";
            batteryText.text = s.batteryPct >= 0 ? v + " " + s.batteryPct + "%" : v;
            batteryText.color = s.batteryPct >= 0 && s.batteryPct < lowBatteryPercent ? Color.red : Color.white;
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
            "AS " + s.airspeed.ToString("0.0", Inv) + "  GS " + s.groundspeed.ToString("0.0", Inv) + " m/s  HOME " + home;
    }
}
