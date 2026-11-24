using System;
using System.Collections.Generic;
using UnityEngine;

// One frame of derived flight state. Positions in metres from the pad.
// along = take-off heading direction, right = 90 degrees clockwise from it, up = above the pad.
public struct FlightSample
{
    public double t;                       // MavLinkBridge.Now
    public bool linkUp, armed, posValid, hasExtState, onGround, fixedWing;
    public uint mode;
    public byte systemStatus, vtolState, landedState;
    public float along, right, up, east, north, distance;
    public float airspeed, groundspeed, climb;
    public float rollDeg, pitchDeg, yawDeg;  // yaw 0..360, 0 = north
}

public class FlightView : MonoBehaviour
{
    public MavLinkBridge bridge;
    [Header("Pad = SITL start location (-L), step 8.2.1")]
    public double padLat = -35.363261;
    public double padLon = 149.165230;
    public float takeoffHeadingDeg = 353f;
    [Header("Heuristics, step 8.2.1")]
    public float fwAirspeed = 18f;          // max(AIRSPEED_MIN, Q_ASSIST_SPEED)
    public float transitionSeconds = 5f;    // Q_TRANSITION_MS / 1000
    public float groundHeight = 0.5f;       // m above the pad that still counts as on the ground

    public FlightSample Current { get; private set; }
    public float LastTouchdownDescent { get; private set; }
    public event Action<float> Touchdown;   // descent speed (m/s) just before ground contact
    public event Action Liftoff;
    public event Action<string> StatusText;

    double mPerDegLat, mPerDegLon;
    float up0;
    bool onGround = true, transitionText;
    double rawGroundSince = -1, fwSince = -1;
    float pendingDescent;
    readonly Queue<KeyValuePair<double, float>> descent = new Queue<KeyValuePair<double, float>>();
    readonly List<string> texts = new List<string>();

    void Awake()
    {
        const double a = 6378137.0, e2 = 0.00669437999014;      // WGS84, as in Phase 4
        double lat = padLat * Math.PI / 180.0;
        double s = Math.Sin(lat), w = 1.0 - e2 * s * s;
        mPerDegLat = a * (1.0 - e2) / (w * Math.Sqrt(w)) * Math.PI / 180.0;
        mPerDegLon = a / Math.Sqrt(w) * Math.Cos(lat) * Math.PI / 180.0;
    }

    // Call while the aircraft sits disarmed on the pad. Removes the small height SITL reports at rest.
    public void CaptureGround()
    {
        MavState s = bridge.GetState();
        if (s.hasPosition) up0 = s.position.relAltMm * 0.001f;
        onGround = true; rawGroundSince = -1; fwSince = -1; transitionText = false; descent.Clear();
    }

    public static string ModeName(uint m)
    {
        switch (m)
        {
            case 5: return "FBWA";
            case 11: return "RTL";
            case 15: return "GUIDED";
            case 17: return "QSTABILIZE";
            case 18: return "QHOVER";
            case 19: return "QLOITER";
            case 20: return "QLAND";
            case 21: return "QRTL";
            default: return "MODE " + m;
        }
    }

    float MaxDescent()
    {
        float m = 0f;
        foreach (var kv in descent) if (kv.Value > m) m = kv.Value;
        return m;
    }

    void Update()
    {
        if (bridge == null) return;
        MavState s = bridge.GetState();
        double now = MavLinkBridge.Now;
        if (!(s.hasHeartbeat && now - s.lastHeartbeatTime < 3.0))
        {
            // Link down (or the bridge restarted after a pause): freeze the last state, so a missing
            // heartbeat never looks like a disarm or a touchdown.
            FlightSample last = Current; last.t = now; last.linkUp = false; Current = last;
            return;
        }
        var f = new FlightSample { t = now, linkUp = true };
        f.armed = s.Armed;
        f.mode = s.customMode;
        f.systemStatus = s.systemStatus;
        f.hasExtState = s.hasExtState && now - s.lastExtTime < 2.0;   // stale values are ignored
        f.vtolState = s.vtolState;
        f.landedState = s.landedState;
        f.posValid = s.hasPosition && s.position.latE7 != 0 && now - s.position.recvTime < 1.0;
        if (s.hasPosition)
        {
            f.north = (float)((s.position.latE7 * 1e-7 - padLat) * mPerDegLat);
            f.east = (float)((s.position.lonE7 * 1e-7 - padLon) * mPerDegLon);
            f.up = s.position.relAltMm * 0.001f - up0;
        }
        float h = takeoffHeadingDeg * Mathf.Deg2Rad;
        f.along = f.east * Mathf.Sin(h) + f.north * Mathf.Cos(h);
        f.right = f.east * Mathf.Cos(h) - f.north * Mathf.Sin(h);
        f.distance = Mathf.Sqrt(f.east * f.east + f.north * f.north);
        f.airspeed = s.airspeed; f.groundspeed = s.groundspeed; f.climb = s.climb;
        f.rollDeg = s.attitude.roll * Mathf.Rad2Deg;
        f.pitchDeg = s.attitude.pitch * Mathf.Rad2Deg;
        f.yawDeg = Mathf.Repeat(s.attitude.yaw * Mathf.Rad2Deg, 360f);

        texts.Clear();
        bridge.DrainStatusText(texts);
        foreach (string t in texts)
        {
            if (t.StartsWith("Transition done", StringComparison.Ordinal)) transitionText = true;
            if (StatusText != null) StatusText(t);
        }
        if (f.mode != 5) transitionText = false;

        // Descent speeds of the last second, for touchdown speed.
        descent.Enqueue(new KeyValuePair<double, float>(now, -f.climb));
        while (descent.Count > 0 && now - descent.Peek().Key > 1.0) descent.Dequeue();

        // On-ground heuristic. EXTENDED_SYS_STATE ON_GROUND is trusted only near the ground.
        bool still = f.up < groundHeight && Mathf.Abs(f.climb) < 0.3f && f.groundspeed < 1.0f;
        bool raw = still || (f.up < 1.0f && (!f.armed || (f.hasExtState && f.landedState == 1)));
        if (onGround)
        {
            if (f.armed && f.up > groundHeight + 0.5f) { onGround = false; rawGroundSince = -1; if (Liftoff != null) Liftoff(); }
        }
        else if (raw)
        {
            if (rawGroundSince < 0) { rawGroundSince = now; pendingDescent = MaxDescent(); }
            if (now - rawGroundSince >= 1.0)
            {
                onGround = true;
                LastTouchdownDescent = pendingDescent;
                if (Touchdown != null) Touchdown(pendingDescent);
            }
        }
        else rawGroundSince = -1;
        f.onGround = onGround;

        // Transition complete: EXTENDED_SYS_STATE FW, or "Transition done",
        // or (heuristic) FBWA above the transition airspeed for the transition time plus 1 s.
        bool fast = f.armed && f.mode == 5 && f.airspeed >= fwAirspeed;
        if (fast) { if (fwSince < 0) fwSince = now; } else fwSince = -1;
        f.fixedWing = f.armed && f.mode == 5 &&
            ((f.hasExtState && f.vtolState == 4) || transitionText ||
             (fwSince >= 0 && now - fwSince >= transitionSeconds + 1.0));

        Current = f;
    }
}
