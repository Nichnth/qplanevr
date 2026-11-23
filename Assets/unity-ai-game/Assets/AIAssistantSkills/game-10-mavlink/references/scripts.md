# Code for game-10-mavlink

Every file of this stage, complete. Create each one at exactly the path in its heading, with exactly this content. Do not change, merge or reformat the code. `MavLinkBridge.cs` **replaces** the stand-in file of the same name.

## `Assets/Scripts/Mavlink/MavLinkBridge.cs`

```csharp
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using UnityEngine;

// Real network bridge (game stage 10). Phase 4 listing with the Phase 5 (RcLink socket sharing),
// Phase 6 (SERVO_OUTPUT_RAW, airspeed), Phase 7 (battery, home) and Phase 8 (system state,
// EXTENDED_SYS_STATE, status text queue, SendCommand) additions already applied.

public struct AttitudeSample { public uint timeBootMs; public double recvTime; public float roll, pitch, yaw; }
public struct PositionSample { public uint timeBootMs; public double recvTime; public int latE7, lonE7, relAltMm; }

public struct MavState
{
    public bool hasHeartbeat, hasAttitude, hasPosition;
    public byte vehicleSys, vehicleComp, baseMode;
    public uint customMode;
    public AttitudeSample attitude;
    public PositionSample position;
    public float airspeed, groundspeed, altMsl, climb;
    public short heading;
    public ushort throttle;
    public byte statusSeverity;
    public string statusText;
    public int ackCommand, ackResult;
    // Phase 7 additions
    public bool hasBattery, hasHome;
    public ushort batteryMv;     // 65535 = not sent
    public short batteryCa;      // centiamps, -1 = not sent
    public sbyte batteryPct;     // -1 = not sent
    public int homeLatE7, homeLonE7, homeAltMm;
    // Phase 8 additions
    public byte systemStatus;                 // HEARTBEAT system_status (MAV_STATE)
    public double lastHeartbeatTime;          // MavLinkBridge.Now of the last vehicle heartbeat
    public bool hasExtState;
    public byte vtolState, landedState;       // EXTENDED_SYS_STATE
    public double lastExtTime;
    public bool Armed { get { return (baseMode & 128) != 0; } }
}

public struct MavStats
{
    public long ok, badCrc, unknown, v1, unsupported, truncated, garbage, seqLost;
    public long nHeartbeat, nAttitude, nPosition, nVfrHud;
    public double lastFrameTime;
    public string remote, lastError;
    public bool selfTestPassed;
}

public class MavLinkBridge : MonoBehaviour
{
    public int listenPort = 14551;
    public RcLink rcLink;   // Phase 5, optional
    public byte systemId = 255;        // ground-station system ID
    public byte componentId = 190;     // MAV_COMP_ID_MISSIONPLANNER, the usual GCS component ID
    public float attitudeHz = 50f;
    public float positionHz = 50f;
    public float vfrHudHz = 5f;
    public float extStateHz = 2f;     // Phase 8
    public float servoHz = 20f;       // Phase 6, SERVO_OUTPUT_RAW
    public float rateRequestPeriod = 5f;   // seconds between repeated SET_MESSAGE_INTERVAL requests

    public static double Now { get { return Stopwatch.GetTimestamp() / (double)Stopwatch.Frequency; } }

    readonly object gate = new object();
    MavState state;
    MavStats stats;
    readonly Queue<AttitudeSample> attQueue = new Queue<AttitudeSample>();
    readonly Queue<PositionSample> posQueue = new Queue<PositionSample>();
    readonly Queue<string> textQueue = new Queue<string>();

    public void DrainStatusText(List<string> into)
    {
        lock (gate) { while (textQueue.Count > 0) into.Add(textQueue.Dequeue()); }
    }

    // Sends one COMMAND_LONG (param1, param2, rest zero) to the vehicle. Main thread only.
    public bool SendCommand(ushort command, float param1, float param2)
    {
        IPEndPoint to; bool hasVehicle; byte ts, tc;
        lock (gate) { to = remote; hasVehicle = state.hasHeartbeat; ts = state.vehicleSys; tc = state.vehicleComp; }
        if (to == null || socket == null || !hasVehicle) return false;
        Send(to, MavCodec.IdCommandLong, MavCodec.BuildCommandLong(txPayload, ts, tc, command, param1, param2));
        return true;
    }
    IPEndPoint remote;
    bool haveSeq; byte lastSeq;

    Socket socket;
    Thread thread;
    volatile bool running;

    readonly byte[] txPayload = new byte[255];
    readonly byte[] txFrame = new byte[280];
    byte txSeq;
    double lastHeartbeatSent, lastRateRequest;

    public MavState GetState() { lock (gate) return state; }
    public MavStats GetStats() { lock (gate) return stats; }

    public void DrainAttitude(List<AttitudeSample> into)
    {
        lock (gate) { while (attQueue.Count > 0) into.Add(attQueue.Dequeue()); }
    }

    public void DrainPosition(List<PositionSample> into)
    {
        lock (gate) { while (posQueue.Count > 0) into.Add(posQueue.Dequeue()); }
    }

    void OnEnable() { StartLink(); }
    void OnDisable() { StopLink(); }
    void OnApplicationQuit() { StopLink(); }

    void OnApplicationPause(bool paused)
    {
        if (paused) StopLink();
        else if (isActiveAndEnabled) StartLink();
    }

    void StartLink()
    {
        if (thread != null) return;
        bool selfTest = MavCodec.SelfTest();
        lock (gate)
        {
            state = new MavState(); stats = new MavStats { selfTestPassed = selfTest };
            attQueue.Clear(); posQueue.Clear(); textQueue.Clear(); remote = null; haveSeq = false;
        }
        try
        {
            socket = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp);
            socket.Bind(new IPEndPoint(IPAddress.Any, listenPort));
        }
        catch (SocketException e)
        {
            UnityEngine.Debug.LogError("MavLinkBridge: cannot bind UDP " + listenPort + ": " + e.SocketErrorCode);
            lock (gate) stats.lastError = "bind " + e.SocketErrorCode;
            if (socket != null) { socket.Close(); socket = null; }
            return;
        }
        running = true;
        Socket s = socket;
        thread = new Thread(() => ReceiveLoop(s)) { IsBackground = true, Name = "MavRx" };
        thread.Start();
        if (rcLink != null) rcLink.SendRaw = SendRaw;
    }

    // Phase 5: lets RcLink send through this socket to the vehicle's address.
    public void SendRaw(byte[] frame, int n)
    {
        IPEndPoint to;
        lock (gate) to = remote;
        Socket s = socket;
        if (to == null || s == null) return;
        try { s.SendTo(frame, 0, n, SocketFlags.None, to); }
        catch (SocketException) { }
        catch (ObjectDisposedException) { }
    }

    void StopLink()
    {
        running = false;
        if (socket != null) { socket.Close(); socket = null; }
        if (thread != null) { thread.Join(1000); thread = null; }
    }

    void ReceiveLoop(Socket s)
    {
        var buf = new byte[2048];
        var frame = new MavFrame { payload = new byte[255] };
        EndPoint from = new IPEndPoint(IPAddress.Any, 0);
        while (running)
        {
            try
            {
                if (!s.Poll(200000, SelectMode.SelectRead)) continue;   // 200 ms, so 'running' is rechecked
                int n = s.ReceiveFrom(buf, ref from);
                var rl = rcLink; if (rl != null) rl.Parse(buf, n);   // Phase 5
                double now = Now;
                int o = 0;
                while (o < n)
                {
                    MavParse r = MavCodec.TryParse(buf, o, n - o, ref frame, out int used);
                    o += used;
                    lock (gate)
                    {
                        switch (r)
                        {
                            case MavParse.Ok: stats.ok++; stats.lastFrameTime = now; Handle(ref frame, now, (IPEndPoint)from); TrackSeq(ref frame); break;
                            case MavParse.BadCrc: stats.badCrc++; break;
                            case MavParse.Unknown: stats.unknown++; stats.lastFrameTime = now; TrackSeq(ref frame); break;
                            case MavParse.V1: stats.v1++; break;
                            case MavParse.Unsupported: stats.unsupported++; break;
                            case MavParse.Truncated: stats.truncated++; break;
                            default: stats.garbage++; break;
                        }
                    }
                }
            }
            catch (ObjectDisposedException) { break; }
            catch (SocketException e)
            {
                if (!running) break;
                // Windows reports ConnectionReset on a UDP socket after a send to a closed port. Keep going.
                lock (gate) stats.lastError = e.SocketErrorCode.ToString();
                Thread.Sleep(50);
            }
        }
    }

    // Called on the receive thread with 'gate' held.
    void Handle(ref MavFrame f, double now, IPEndPoint from)
    {
        byte[] p = f.payload;
        if (f.msgId == MavCodec.IdHeartbeat)
        {
            if (p[4] == 6 || p[5] == 8) return;   // another ground station, not the vehicle
            state.hasHeartbeat = true;
            state.vehicleSys = f.sysId; state.vehicleComp = f.compId;
            state.customMode = MavCodec.U32(p, 0); state.baseMode = p[6];
            state.systemStatus = p[7]; state.lastHeartbeatTime = now;
            stats.nHeartbeat++;
            if (remote == null || !remote.Equals(from))
            {
                remote = new IPEndPoint(from.Address, from.Port);
                stats.remote = remote.ToString();
            }
        }
        if (!state.hasHeartbeat || f.sysId != state.vehicleSys || f.compId != state.vehicleComp) return;

        switch (f.msgId)
        {
            case MavCodec.IdAttitude:
                var a = new AttitudeSample
                {
                    timeBootMs = MavCodec.U32(p, 0), recvTime = now,
                    roll = MavCodec.F32(p, 4), pitch = MavCodec.F32(p, 8), yaw = MavCodec.F32(p, 12)
                };
                state.attitude = a; state.hasAttitude = true; stats.nAttitude++;
                if (attQueue.Count >= 256) attQueue.Dequeue();
                attQueue.Enqueue(a);
                break;
            case MavCodec.IdGlobalPositionInt:
                var g = new PositionSample
                {
                    timeBootMs = MavCodec.U32(p, 0), recvTime = now,
                    latE7 = MavCodec.I32(p, 4), lonE7 = MavCodec.I32(p, 8), relAltMm = MavCodec.I32(p, 16)
                };
                state.position = g; state.hasPosition = true; stats.nPosition++;
                if (posQueue.Count >= 256) posQueue.Dequeue();
                posQueue.Enqueue(g);
                break;
            case MavCodec.IdVfrHud:
                state.airspeed = MavCodec.F32(p, 0); state.groundspeed = MavCodec.F32(p, 4);
                state.altMsl = MavCodec.F32(p, 8); state.climb = MavCodec.F32(p, 12);
                state.heading = MavCodec.I16(p, 16); state.throttle = MavCodec.U16(p, 18);
                stats.nVfrHud++;
                AircraftSignals.SetAirspeed(state.airspeed);   // Phase 6
                break;
            case MavCodec.IdStatusText:
                int len = 0;
                while (len < 50 && p[1 + len] != 0) len++;
                state.statusSeverity = p[0];
                state.statusText = Encoding.ASCII.GetString(p, 1, len);
                if (textQueue.Count >= 32) textQueue.Dequeue();
                textQueue.Enqueue(state.statusText);
                break;
            case MavCodec.IdCommandAck:
                state.ackCommand = MavCodec.U16(p, 0); state.ackResult = p[2];
                break;
            case MavCodec.IdSysStatus:
                state.batteryMv = MavCodec.U16(p, 14);
                state.batteryCa = MavCodec.I16(p, 16);
                state.batteryPct = (sbyte)p[30];
                state.hasBattery = true;
                break;
            case MavCodec.IdHomePosition:
                state.homeLatE7 = MavCodec.I32(p, 0);
                state.homeLonE7 = MavCodec.I32(p, 4);
                state.homeAltMm = MavCodec.I32(p, 8);
                state.hasHome = true;
                break;
            case MavCodec.IdExtendedSysState:
                state.vtolState = p[0]; state.landedState = p[1];
                state.hasExtState = true; state.lastExtTime = now;
                break;
            case 36:   // SERVO_OUTPUT_RAW (Phase 6)
                AircraftSignals.SetServoFromPayload(p, 0, f.len);
                break;
        }
    }

    // Counts gaps in the vehicle's sequence numbers. Must see every vehicle frame, decoded or not,
    // because SITL interleaves many messages this codec does not decode. Called with 'gate' held.
    void TrackSeq(ref MavFrame f)
    {
        if (!state.hasHeartbeat || f.sysId != state.vehicleSys || f.compId != state.vehicleComp) return;
        if (haveSeq) stats.seqLost += (byte)(f.seq - (byte)(lastSeq + 1));
        lastSeq = f.seq; haveSeq = true;
    }

    void Update()
    {
        IPEndPoint to; bool hasVehicle; byte ts, tc;
        lock (gate) { to = remote; hasVehicle = state.hasHeartbeat; ts = state.vehicleSys; tc = state.vehicleComp; }
        if (to == null || socket == null) return;
        double now = Now;
        if (now - lastHeartbeatSent >= 1.0)
        {
            lastHeartbeatSent = now;
            Send(to, MavCodec.IdHeartbeat, MavCodec.BuildHeartbeat(txPayload));
        }
        if (hasVehicle && now - lastRateRequest >= rateRequestPeriod)
        {
            lastRateRequest = now;
            RequestRate(to, ts, tc, MavCodec.IdAttitude, attitudeHz);
            RequestRate(to, ts, tc, MavCodec.IdGlobalPositionInt, positionHz);
            RequestRate(to, ts, tc, MavCodec.IdVfrHud, vfrHudHz);
            RequestRate(to, ts, tc, MavCodec.IdExtendedSysState, extStateHz);
            RequestRate(to, ts, tc, 36, servoHz);
            RequestRate(to, ts, tc, MavCodec.IdSysStatus, 2f);
            Send(to, MavCodec.IdCommandLong,
                 MavCodec.BuildCommandLong(txPayload, ts, tc, MavCodec.CmdRequestMessage, MavCodec.IdHomePosition, 0f));
        }
    }

    void RequestRate(IPEndPoint to, byte targetSys, byte targetComp, int msgId, float hz)
    {
        float intervalUs = hz > 0f ? 1000000f / hz : -1f;
        Send(to, MavCodec.IdCommandLong,
             MavCodec.BuildCommandLong(txPayload, targetSys, targetComp, MavCodec.CmdSetMessageInterval, msgId, intervalUs));
    }

    void Send(IPEndPoint to, int msgId, int payloadLen)
    {
        int n = MavCodec.Encode(txFrame, msgId, txPayload, payloadLen, txSeq++, systemId, componentId);
        try { socket.SendTo(txFrame, 0, n, SocketFlags.None, to); }
        catch (SocketException e) { lock (gate) stats.lastError = "send " + e.SocketErrorCode; }
        catch (ObjectDisposedException) { }
    }
}
```

## `Assets/Scripts/Mav.cs`

```csharp
using System;

// Minimal MAVLink 2 framing: checksum and frame builder.
public static class Mav
{
    public static ushort Acc(byte d, ushort crc)
    {
        byte t = (byte)(d ^ (byte)(crc & 0xFF));
        t ^= (byte)(t << 4);
        return (ushort)((crc >> 8) ^ (t << 8) ^ (t << 3) ^ (t >> 4));
    }

    public static ushort Crc(byte[] b, int start, int count)
    {
        ushort crc = 0xFFFF;
        for (int i = start; i < start + count; i++) crc = Acc(b[i], crc);
        return crc;
    }

    // Writes one unsigned MAVLink 2 frame into o and returns its length.
    public static int Build(byte[] o, byte seq, byte sys, byte comp, int msgId,
                            byte[] payload, int len, byte crcExtra)
    {
        while (len > 1 && payload[len - 1] == 0) len--;   // MAVLink 2 zero truncation
        o[0] = 0xFD; o[1] = (byte)len; o[2] = 0; o[3] = 0;
        o[4] = seq; o[5] = sys; o[6] = comp;
        o[7] = (byte)msgId; o[8] = (byte)(msgId >> 8); o[9] = (byte)(msgId >> 16);
        Buffer.BlockCopy(payload, 0, o, 10, len);
        ushort c = Acc(crcExtra, Crc(o, 1, 9 + len));
        o[10 + len] = (byte)c; o[11 + len] = (byte)(c >> 8);
        return 12 + len;
    }
}
```

## `Assets/Scripts/RcLink.cs`

```csharp
using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using TMPro;
using UnityEngine;

// Sends RC_CHANNELS_OVERRIDE at 50 Hz; reads HEARTBEAT, STATUSTEXT, RC_CHANNELS.
public class RcLink : MonoBehaviour
{
    public bool ownSocket = true;      // false: Phase 4 bridge owns the socket (step 5.3.4.2)
    public int localPort = 14551;
    public byte mySysId = 255;         // must equal MAV_GCS_SYSID on the autopilot
    public byte myCompId = 190;
    public bool latencyProbe = false;  // step 5.6.1; uses RC channel 6
    public TMP_Text statusText;
    public RcInput input;
    public Action<byte[], int> SendRaw; // used when ownSocket is false

    static readonly System.Diagnostics.Stopwatch clock = System.Diagnostics.Stopwatch.StartNew();
    readonly object gate = new object();
    readonly ushort[] chans = new ushort[8];
    readonly List<string> texts = new List<string>();
    UdpClient udp;
    Thread rx, tx;
    volatile bool running, paused, sending, armed;
    volatile IPEndPoint remote;
    volatile uint customMode;
    volatile byte targetSys = 1;
    volatile int sentCount;
    long lastHbMs = -100000, lastInputMs = -100000;
    // latency probe state (guarded by gate)
    bool probeHigh, probePending;
    long probeSentMs = -100000;
    int probeCount, probeMissed;
    long probeSumMs, probeMaxMs;

    public bool Armed => armed;
    public bool LinkUp => clock.ElapsedMilliseconds - Interlocked.Read(ref lastHbMs) < 1500;

    // Called by RcInput every frame with 8 PWM values (65535 = leave channel alone).
    public void SetChannels(ushort[] src)
    {
        lock (gate) Array.Copy(src, chans, 8);
        Interlocked.Exchange(ref lastInputMs, clock.ElapsedMilliseconds);
    }

    void OnEnable()
    {
        running = true; paused = false;
        if (ownSocket)
        {
            udp = new UdpClient(localPort);
            rx = new Thread(RxLoop) { IsBackground = true }; rx.Start();
        }
        tx = new Thread(TxLoop) { IsBackground = true }; tx.Start();
    }

    void OnDisable()            // also runs on quit and scene unload
    {
        running = false;
        if (udp != null) { udp.Close(); udp = null; }
        if (tx != null) tx.Join(200);
        if (rx != null) rx.Join(200);
    }

    void OnApplicationPause(bool p) { paused = p; }   // headset removed, menu opened

    void TxLoop()
    {
        var rc = new byte[18]; var cmd = new byte[33]; var frame = new byte[64];
        var ch = new ushort[8];
        byte seq = 0;
        long next = clock.ElapsedMilliseconds, lastReq = -100000;
        while (running)
        {
            long now = clock.ElapsedMilliseconds;
            IPEndPoint ep = remote;
            bool ok = !paused && (ep != null || !ownSocket)
                      && now - Interlocked.Read(ref lastHbMs) < 1500
                      && now - Interlocked.Read(ref lastInputMs) < 200;
            sending = ok;
            if (ok)
            {
                lock (gate)
                {
                    Array.Copy(chans, ch, 8);
                    if (latencyProbe)
                    {
                        if (now - probeSentMs >= 2000)
                        {
                            if (probePending) probeMissed++;
                            probeHigh = !probeHigh; probeSentMs = now; probePending = true;
                        }
                        ch[5] = (ushort)(probeHigh ? 1600 : 1400);
                    }
                }
                for (int i = 0; i < 8; i++) { rc[2 * i] = (byte)ch[i]; rc[2 * i + 1] = (byte)(ch[i] >> 8); }
                rc[16] = targetSys; rc[17] = 1;
                Send(frame, Mav.Build(frame, seq++, mySysId, myCompId, 70, rc, 18, 124), ep);
                sentCount++;

                if (latencyProbe && now - lastReq >= 1000)
                {   // COMMAND_LONG: MAV_CMD_SET_MESSAGE_INTERVAL (511), RC_CHANNELS (65) every 20000 us
                    lastReq = now;
                    Array.Clear(cmd, 0, 33);
                    Buffer.BlockCopy(BitConverter.GetBytes(65f), 0, cmd, 0, 4);
                    Buffer.BlockCopy(BitConverter.GetBytes(20000f), 0, cmd, 4, 4);
                    cmd[28] = 0xFF; cmd[29] = 0x01;      // 511 little-endian
                    cmd[30] = targetSys; cmd[31] = 1;
                    Send(frame, Mav.Build(frame, seq++, mySysId, myCompId, 76, cmd, 33, 152), ep);
                }
            }
            next += 20;
            int wait = (int)(next - clock.ElapsedMilliseconds);
            if (wait > 0) Thread.Sleep(wait); else next = clock.ElapsedMilliseconds;
        }
    }

    void Send(byte[] frame, int n, IPEndPoint ep)
    {
        try
        {
            if (ownSocket) { var u = udp; if (u != null && ep != null) u.Send(frame, n, ep); }
            else if (SendRaw != null) SendRaw(frame, n);
        }
        catch (SocketException) { }
        catch (ObjectDisposedException) { }
    }

    void RxLoop()
    {
        var any = new IPEndPoint(IPAddress.Any, 0);
        while (running)
        {
            byte[] d;
            UdpClient u = udp;
            if (u == null) break;
            try { d = u.Receive(ref any); }
            catch (SocketException) { if (!running) break; continue; }   // also Windows ConnectionReset
            catch (ObjectDisposedException) { break; }
            remote = new IPEndPoint(any.Address, any.Port);   // reply to where telemetry came from
            Parse(d, d.Length);
        }
    }

    // Walks one datagram. Public so a Phase 4 bridge can feed it (ownSocket = false).
    public void Parse(byte[] b, int n)
    {
        int i = 0;
        while (i + 12 <= n)
        {
            if (b[i] != 0xFD) { i++; continue; }
            int len = b[i + 1];
            int total = 12 + len + ((b[i + 2] & 1) != 0 ? 13 : 0);
            if (i + total > n) break;
            int msgId = b[i + 7] | (b[i + 8] << 8) | (b[i + 9] << 16);
            int extra = msgId == 0 ? 50 : msgId == 253 ? 83 : msgId == 65 ? 118 : -1;
            if (extra >= 0)
            {
                ushort c = Mav.Acc((byte)extra, Mav.Crc(b, i + 1, 9 + len));
                if (b[i + 10 + len] == (byte)c && b[i + 11 + len] == (byte)(c >> 8))
                    Handle(msgId, b[i + 5], b[i + 6], b, i + 10, len);
            }
            i += total;
        }
    }

    void Handle(int msgId, byte sys, byte comp, byte[] b, int off, int len)
    {
        var p = new byte[64];                       // zero-padded: undoes truncation
        Buffer.BlockCopy(b, off, p, 0, Math.Min(len, 64));
        long now = clock.ElapsedMilliseconds;
        if (msgId == 0)                             // HEARTBEAT
        {
            if (comp != 1 || sys == mySysId || p[5] == 8) return;   // autopilot only
            targetSys = sys;
            customMode = BitConverter.ToUInt32(p, 0);
            armed = (p[6] & 0x80) != 0;             // MAV_MODE_FLAG_SAFETY_ARMED
            Interlocked.Exchange(ref lastHbMs, now);
        }
        else if (msgId == 253)                      // STATUSTEXT
        {
            int k = 0; while (k < 50 && p[1 + k] != 0) k++;
            string s = "[" + p[0] + "] " + Encoding.ASCII.GetString(p, 1, k);
            lock (gate) { texts.Add(s); if (texts.Count > 5) texts.RemoveAt(0); }
        }
        else if (msgId == 65)                       // RC_CHANNELS: chan6 at byte 14
        {
            int c6 = p[14] | (p[15] << 8);
            lock (gate)
            {
                if (probePending && c6 > 1000 && (c6 > 1500) == probeHigh)
                {
                    long dt = now - probeSentMs;
                    probePending = false; probeCount++; probeSumMs += dt;
                    if (dt > probeMaxMs) probeMaxMs = dt;
                }
            }
        }
    }

    static string ModeName(uint m)
    {
        switch (m)
        {
            case 5: return "FBWA";
            case 17: return "QSTABILIZE";
            case 18: return "QHOVER";
            case 19: return "QLOITER";
            case 20: return "QLAND";
            case 21: return "QRTL";
            default: return "MODE " + m;
        }
    }

    void Update()
    {
        if (statusText == null) return;
        var sb = new StringBuilder();
        sb.Append(LinkUp ? (armed ? "ARMED" : "DISARMED") : "NO LINK");
        sb.Append("  ").Append(ModeName(customMode));
        sb.Append(sending ? "  RC ON  " : "  RC OFF  ").Append(sentCount).Append('\n');
        if (input != null) sb.Append(input.Status).Append('\n');
        lock (gate)
        {
            if (latencyProbe && probeCount > 0)
                sb.Append("loop ms mean ").Append(probeSumMs / probeCount).Append(" max ").Append(probeMaxMs)
                  .Append(" n ").Append(probeCount).Append(" missed ").Append(probeMissed).Append('\n');
            foreach (string t in texts) sb.Append(t).Append('\n');
        }
        statusText.text = sb.ToString();
    }
}
```

## `Assets/Scripts/RcInput.cs`

```csharp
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
```

## `Assets/Scripts/Input/VirtualRadioLink.cs`

```csharp
using UnityEngine;

// Game stage 10: sends the Touch-controller radio (VirtualRadio) to SITL through RcLink,
// so SITL can be flown with the controllers before (or instead of) the RadioMaster radio.
// Disable this component when RcInput (the real radio) is used, so only one source feeds RcLink.
public class VirtualRadioLink : MonoBehaviour
{
    public VirtualRadio radio;
    public RcLink link;
    readonly ushort[] pwm = new ushort[8];

    void Update()
    {
        if (radio == null || link == null) return;
        for (int i = 0; i < 8; i++) pwm[i] = radio.Pwm(i);
        link.SetChannels(pwm);
    }
}
```
