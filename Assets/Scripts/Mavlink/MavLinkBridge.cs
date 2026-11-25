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
