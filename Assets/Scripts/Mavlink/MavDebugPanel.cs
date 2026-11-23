using System.Text;
using TMPro;
using UnityEngine;

public class MavDebugPanel : MonoBehaviour
{
    public MavLinkBridge bridge;
    public AircraftFollower follower;
    public TMP_Text text;

    MavStats prev;
    double prevTime;
    readonly StringBuilder sb = new StringBuilder(512);

    void Update()
    {
        double now = MavLinkBridge.Now;
        double dt = now - prevTime;
        if (dt < 1.0 || bridge == null || text == null) return;
        MavStats s = bridge.GetStats();
        MavState st = bridge.GetState();
        double age = s.lastFrameTime > 0 ? now - s.lastFrameTime : -1;

        sb.Length = 0;
        sb.Append("codec self-test: ").Append(s.selfTestPassed ? "PASS" : "FAIL").Append('\n');
        sb.Append("remote: ").Append(s.remote ?? "none").Append('\n');
        if (age < 0) sb.Append("link: NO PACKETS YET\n");
        else if (age > 2.0) sb.Append("link: LOST, age ").Append(age.ToString("F1")).Append(" s\n");
        else sb.Append("link age: ").Append((age * 1000).ToString("F0")).Append(" ms\n");
        sb.Append("Hz  HB ").Append(((s.nHeartbeat - prev.nHeartbeat) / dt).ToString("F1"))
          .Append("  ATT ").Append(((s.nAttitude - prev.nAttitude) / dt).ToString("F1"))
          .Append("  POS ").Append(((s.nPosition - prev.nPosition) / dt).ToString("F1"))
          .Append("  HUD ").Append(((s.nVfrHud - prev.nVfrHud) / dt).ToString("F1")).Append('\n');
        sb.Append("ok ").Append(s.ok).Append("  badCRC ").Append(s.badCrc).Append("  unknown ").Append(s.unknown)
          .Append("  v1 ").Append(s.v1).Append("  lost ").Append(s.seqLost).Append('\n');
        sb.Append("unsupported ").Append(s.unsupported).Append("  truncated ").Append(s.truncated)
          .Append("  garbage ").Append(s.garbage).Append('\n');
        sb.Append("vehicle ").Append(st.vehicleSys).Append('/').Append(st.vehicleComp)
          .Append("  mode ").Append(st.customMode).Append(st.Armed ? "  ARMED" : "  disarmed").Append('\n');
        const float r2d = Mathf.Rad2Deg;
        sb.Append("roll ").Append((st.attitude.roll * r2d).ToString("F1"))
          .Append("  pitch ").Append((st.attitude.pitch * r2d).ToString("F1"))
          .Append("  yaw ").Append((st.attitude.yaw * r2d).ToString("F1")).Append(" deg\n");
        if (follower != null)
        {
            Vector3 p = follower.transform.localPosition;
            sb.Append("east ").Append(p.x.ToString("F1")).Append("  up ").Append(p.y.ToString("F1"))
              .Append("  north ").Append(p.z.ToString("F1")).Append(" m\n");
            sb.Append("late frames ").Append(follower.LateFrames)
              .Append("  delay ").Append((follower.renderDelay * 1000).ToString("F0")).Append(" ms\n");
        }
        sb.Append("BAT ").Append(st.hasBattery ? st.batteryMv : 0).Append(" mV ").Append(st.batteryPct)
          .Append(" %  HOME ").Append(st.hasHome ? "yes" : "no").Append('\n');
        sb.Append("ext ").Append(st.hasExtState ? (st.vtolState + "/" + st.landedState) : "none")
          .Append("  sys ").Append(st.systemStatus).Append('\n');
        sb.Append("ack cmd ").Append(st.ackCommand).Append(" result ").Append(st.ackResult).Append('\n');
        sb.Append("text: ").Append(st.statusText ?? "").Append('\n');
        if (!string.IsNullOrEmpty(s.lastError)) sb.Append("error: ").Append(s.lastError);
        text.SetText(sb);

        prev = s; prevTime = now;
    }
}
