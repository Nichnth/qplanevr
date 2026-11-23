using System;
using System.Collections.Generic;
using System.Diagnostics;
using UnityEngine;

// GAME TRACK STAND-IN. Same public API as the Phase 4 MavLinkBridge with its Phase 7 and Phase 8
// additions, but fed by the simulated autopilot (Assets/Scripts/GameSim) instead of a UDP socket.
// Stage 10 (game-10-mavlink) replaces this whole file with the real UDP bridge and deletes
// Assets/Scripts/GameSim.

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
    public bool Armed { get { return (baseMode & 128) != 0; } }
    // Phase 7 additions
    public bool hasBattery, hasHome;
    public ushort batteryMv;
    public short batteryCa;
    public sbyte batteryPct;
    public int homeLatE7, homeLonE7, homeAltMm;
    // Phase 8 additions
    public byte systemStatus;
    public double lastHeartbeatTime;
    public bool hasExtState;
    public byte vtolState, landedState;
    public double lastExtTime;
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
    public static double Now { get { return Stopwatch.GetTimestamp() / (double)Stopwatch.Frequency; } }

    // The simulated autopilot subscribes here to receive COMMAND_LONG-style commands.
    public event Action<ushort, float, float> SimCommand;

    readonly object gate = new object();
    MavState state;
    MavStats stats;
    double lastHeartbeatCount = -10.0;
    readonly Queue<AttitudeSample> attQueue = new Queue<AttitudeSample>();
    readonly Queue<PositionSample> posQueue = new Queue<PositionSample>();
    readonly Queue<string> textQueue = new Queue<string>();

    void Awake()
    {
        bool ok = MavCodec.SelfTest();
        lock (gate) { stats.selfTestPassed = ok; stats.remote = "game simulator (stand-in, no network)"; }
    }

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

    public void DrainStatusText(List<string> into)
    {
        lock (gate) { while (textQueue.Count > 0) into.Add(textQueue.Dequeue()); }
    }

    // Same signature as the Phase 8 SendCommand. Main thread only.
    public bool SendCommand(ushort command, float param1, float param2)
    {
        Action<ushort, float, float> handler = SimCommand;
        if (handler == null) return false;
        handler(command, param1, param2);
        return true;
    }

    // ---- Called by SimAutopilot on the main thread ----

    // One telemetry sample (attitude, position, VFR_HUD, heartbeat, battery, home, extended state).
    public void SimPublish(MavState s)
    {
        lock (gate)
        {
            s.statusSeverity = state.statusSeverity; s.statusText = state.statusText;   // kept from SimText
            s.ackCommand = state.ackCommand; s.ackResult = state.ackResult;             // kept from SimAck
            state = s;
            if (attQueue.Count >= 256) attQueue.Dequeue();
            attQueue.Enqueue(s.attitude);
            if (posQueue.Count >= 256) posQueue.Dequeue();
            posQueue.Enqueue(s.position);
            stats.ok++; stats.nAttitude++; stats.nPosition++; stats.nVfrHud++;
            stats.lastFrameTime = s.attitude.recvTime;
            if (s.attitude.recvTime - lastHeartbeatCount >= 1.0) { lastHeartbeatCount = s.attitude.recvTime; stats.nHeartbeat++; }
        }
    }

    public void SimText(byte severity, string text)
    {
        lock (gate)
        {
            state.statusSeverity = severity; state.statusText = text;
            if (textQueue.Count >= 32) textQueue.Dequeue();
            textQueue.Enqueue(text);
        }
    }

    public void SimAck(int command, int result)
    {
        lock (gate) { state.ackCommand = command; state.ackResult = result; }
    }
}
