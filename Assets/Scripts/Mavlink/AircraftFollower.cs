using System;
using System.Collections.Generic;
using UnityEngine;

public class AircraftFollower : MonoBehaviour
{
    public enum TestPose { None, RollRight20, PitchUp20, YawEast90, Climb10m, East10m, North10m }

    public MavLinkBridge bridge;
    public float renderDelay = 0.03f;      // seconds behind the newest data
    public TestPose testPose = TestPose.None;
    public int LateFrames { get; private set; }
    // Training levels: each level is its own scene, so the origin must not depend on where the aircraft
    // happens to be when the scene loads. On: the origin is this fixed point, the pad (= SITL home, CMAC).
    public bool useFixedOrigin = true;
    public double originLat = -35.363261, originLon = 149.165230;

    struct TimedRot { public double t; public Quaternion q; }
    struct TimedPos { public double t; public Vector3 p; }

    readonly List<AttitudeSample> tmpAtt = new List<AttitudeSample>();
    readonly List<PositionSample> tmpPos = new List<PositionSample>();
    readonly List<TimedRot> rots = new List<TimedRot>();
    readonly List<TimedPos> poss = new List<TimedPos>();

    bool haveOffset; double offset, lastVehicleTime;
    bool haveOrigin; int lat0E7, lon0E7; double metresPerDegLat, metresPerDegLon;

    // MAVLink roll, pitch, yaw (radians, aeronautical frame) to a Unity rotation.
    public static Quaternion ToUnityRotation(float roll, float pitch, float yaw)
    {
        return Quaternion.Euler(-pitch * Mathf.Rad2Deg, yaw * Mathf.Rad2Deg, -roll * Mathf.Rad2Deg);
    }

    [ContextMenu("Reset Origin")]
    public void ResetOrigin() { haveOrigin = false; poss.Clear(); }

    Vector3 ToUnityPosition(PositionSample s)
    {
        if (!haveOrigin)
        {
            lat0E7 = useFixedOrigin ? (int)Math.Round(originLat * 1e7) : s.latE7;
            lon0E7 = useFixedOrigin ? (int)Math.Round(originLon * 1e7) : s.lonE7;
            haveOrigin = true;
            const double a = 6378137.0, e2 = 0.00669437999014;      // WGS84
            double lat = lat0E7 * 1e-7 * Math.PI / 180.0;
            double sin = Math.Sin(lat), w = 1.0 - e2 * sin * sin;
            double meridian = a * (1.0 - e2) / (w * Math.Sqrt(w));
            double primeVertical = a / Math.Sqrt(w);
            metresPerDegLat = meridian * Math.PI / 180.0;
            metresPerDegLon = primeVertical * Math.Cos(lat) * Math.PI / 180.0;
        }
        double north = (s.latE7 - lat0E7) * 1e-7 * metresPerDegLat;
        double east = (s.lonE7 - lon0E7) * 1e-7 * metresPerDegLon;
        return new Vector3((float)east, s.relAltMm * 0.001f, (float)north);   // x East, y Up, z North
    }

    // Maps a vehicle timestamp onto the vehicle clock in seconds, and tracks the clock offset.
    double Stamp(uint timeBootMs, double recvTime)
    {
        double vt = timeBootMs * 0.001;
        if (haveOffset && vt < lastVehicleTime - 1.0)      // the simulator restarted
        {
            rots.Clear(); poss.Clear(); haveOffset = false;
        }
        if (vt > lastVehicleTime || !haveOffset) lastVehicleTime = vt;
        double d = recvTime - vt;
        if (!haveOffset || d < offset) { offset = d; haveOffset = true; }   // least-delayed packet wins
        else offset += (d - offset) * 0.001;                                 // slow drift correction
        return vt;
    }

    void Update()
    {
        if (testPose != TestPose.None) { ApplyTestPose(); return; }
        if (bridge == null) return;

        tmpAtt.Clear(); bridge.DrainAttitude(tmpAtt);
        for (int i = 0; i < tmpAtt.Count; i++)
        {
            AttitudeSample s = tmpAtt[i];
            double t = Stamp(s.timeBootMs, s.recvTime);
            rots.Add(new TimedRot { t = t, q = ToUnityRotation(s.roll, s.pitch, s.yaw) });
        }
        tmpPos.Clear(); bridge.DrainPosition(tmpPos);
        for (int i = 0; i < tmpPos.Count; i++)
        {
            PositionSample s = tmpPos[i];
            if (s.latE7 == 0 && s.lonE7 == 0) continue;     // no position yet
            double t = Stamp(s.timeBootMs, s.recvTime);
            poss.Add(new TimedPos { t = t, p = ToUnityPosition(s) });
        }
        if (!haveOffset) return;

        double renderTime = MavLinkBridge.Now - offset - renderDelay;
        bool late = false;
        if (rots.Count > 0) transform.localRotation = SampleRot(renderTime, ref late);
        if (poss.Count > 0) transform.localPosition = SamplePos(renderTime, ref late);
        if (late) LateFrames++;
    }

    Quaternion SampleRot(double t, ref bool late)
    {
        while (rots.Count > 2 && rots[1].t <= t) rots.RemoveAt(0);
        if (rots.Count == 1 || t <= rots[0].t) return rots[0].q;
        TimedRot a = rots[0], b = rots[1];
        if (t >= b.t) { late = true; return b.q; }          // buffer ran dry: hold the newest pose
        return Quaternion.Slerp(a.q, b.q, (float)((t - a.t) / (b.t - a.t)));
    }

    Vector3 SamplePos(double t, ref bool late)
    {
        while (poss.Count > 2 && poss[1].t <= t) poss.RemoveAt(0);
        if (poss.Count == 1 || t <= poss[0].t) return poss[0].p;
        TimedPos a = poss[0], b = poss[1];
        if (t >= b.t) { late = true; return b.p; }
        return Vector3.Lerp(a.p, b.p, (float)((t - a.t) / (b.t - a.t)));
    }

    void ApplyTestPose()
    {
        const float d20 = 20f * Mathf.Deg2Rad, d90 = 90f * Mathf.Deg2Rad;
        Vector3 p = Vector3.zero; float roll = 0, pitch = 0, yaw = 0;
        switch (testPose)
        {
            case TestPose.RollRight20: roll = d20; break;
            case TestPose.PitchUp20: pitch = d20; break;
            case TestPose.YawEast90: yaw = d90; break;
            case TestPose.Climb10m: p = new Vector3(0, 10, 0); break;
            case TestPose.East10m: p = new Vector3(10, 0, 0); break;
            case TestPose.North10m: p = new Vector3(0, 0, 10); break;
        }
        transform.localPosition = p;
        transform.localRotation = ToUnityRotation(roll, pitch, yaw);
    }
}
