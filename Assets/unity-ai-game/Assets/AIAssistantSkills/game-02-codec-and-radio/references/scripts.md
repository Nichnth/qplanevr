# Code for game-02-codec-and-radio
Every file of this stage, complete. Create each one at exactly the path in its heading, with exactly this content. Do not change, merge or reformat the code.

## `Assets/Scripts/Mavlink/MavCodec.cs`

```csharp
using System;

public enum MavParse { Ok, BadCrc, Unknown, V1, Unsupported, Truncated, Garbage }

public struct MavFrame
{
    public int msgId, len;
    public byte seq, sysId, compId;
    public byte[] payload;   // 255 bytes, zero-padded after each parse
}

public static class MavCodec
{
    public const byte Stx2 = 0xFD, Stx1 = 0xFE;
    public const int IdHeartbeat = 0, IdSysStatus = 1, IdAttitude = 30, IdGlobalPositionInt = 33, IdVfrHud = 74,
                     IdCommandLong = 76, IdCommandAck = 77, IdHomePosition = 242, IdStatusText = 253;
    public const int CmdSetMessageInterval = 511, CmdRequestMessage = 512;
    public const int IdExtendedSysState = 245;
    public const ushort CmdPreflightRebootShutdown = 246, CmdComponentArmDisarm = 400;

    public static bool TryGetInfo(int msgId, out byte crcExtra, out int fullLen)
    {
        switch (msgId)
        {
            case IdHeartbeat:         crcExtra = 50;  fullLen = 9;  return true;
            case IdAttitude:          crcExtra = 39;  fullLen = 28; return true;
            case IdGlobalPositionInt: crcExtra = 104; fullLen = 28; return true;
            case IdVfrHud:            crcExtra = 20;  fullLen = 20; return true;
            case IdCommandLong:       crcExtra = 152; fullLen = 33; return true;
            case IdCommandAck:        crcExtra = 143; fullLen = 10; return true;
            case IdStatusText:        crcExtra = 83;  fullLen = 54; return true;
            case IdSysStatus:         crcExtra = 124; fullLen = 43; return true;
            case IdHomePosition:      crcExtra = 104; fullLen = 60; return true;
            case IdExtendedSysState:  crcExtra = 130; fullLen = 2;  return true;
            default:                  crcExtra = 0;   fullLen = 0;  return false;
        }
    }

    public static ushort CrcAccumulate(byte b, ushort crc)
    {
        byte tmp = (byte)(b ^ (byte)(crc & 0xFF));
        tmp ^= (byte)(tmp << 4);
        return (ushort)((crc >> 8) ^ (tmp << 8) ^ (tmp << 3) ^ (tmp >> 4));
    }

    // Parses one frame starting at b[o]. 'count' is the number of bytes left in the datagram.
    // 'used' is how many bytes to skip before the next call.
    public static MavParse TryParse(byte[] b, int o, int count, ref MavFrame f, out int used)
    {
        if (b[o] == Stx1) { used = count >= 2 ? Math.Min(8 + b[o + 1], count) : count; return MavParse.V1; }
        if (b[o] != Stx2) { used = 1; return MavParse.Garbage; }
        if (count < 12) { used = count; return MavParse.Truncated; }
        int len = b[o + 1];
        int incompat = b[o + 2];
        int total = 12 + len + ((incompat & 1) != 0 ? 13 : 0);
        if (total > count) { used = count; return MavParse.Truncated; }
        used = total;
        if ((incompat & ~1) != 0) return MavParse.Unsupported;
        int id = b[o + 7] | (b[o + 8] << 8) | (b[o + 9] << 16);
        // Header fields are filled even for Unknown frames, so the bridge can count sequence gaps.
        f.msgId = id; f.len = len; f.seq = b[o + 4]; f.sysId = b[o + 5]; f.compId = b[o + 6];
        if (!TryGetInfo(id, out byte extra, out _)) return MavParse.Unknown;
        ushort crc = 0xFFFF;
        for (int i = 1; i < 10 + len; i++) crc = CrcAccumulate(b[o + i], crc);
        crc = CrcAccumulate(extra, crc);
        if (b[o + 10 + len] != (byte)crc || b[o + 11 + len] != (byte)(crc >> 8)) return MavParse.BadCrc;
        Array.Clear(f.payload, 0, f.payload.Length);        // undo zero truncation
        Buffer.BlockCopy(b, o + 10, f.payload, 0, len);
        return MavParse.Ok;
    }

    // Writes one unsigned MAVLink 2 frame into 'o' (at least 280 bytes). Returns the frame length.
    public static int Encode(byte[] o, int msgId, byte[] payload, int payloadLen, byte seq, byte sysId, byte compId)
    {
        while (payloadLen > 1 && payload[payloadLen - 1] == 0) payloadLen--;   // zero truncation
        o[0] = Stx2; o[1] = (byte)payloadLen; o[2] = 0; o[3] = 0;
        o[4] = seq; o[5] = sysId; o[6] = compId;
        o[7] = (byte)msgId; o[8] = (byte)(msgId >> 8); o[9] = (byte)(msgId >> 16);
        Buffer.BlockCopy(payload, 0, o, 10, payloadLen);
        TryGetInfo(msgId, out byte extra, out _);
        ushort crc = 0xFFFF;
        for (int i = 1; i < 10 + payloadLen; i++) crc = CrcAccumulate(o[i], crc);
        crc = CrcAccumulate(extra, crc);
        o[10 + payloadLen] = (byte)crc; o[11 + payloadLen] = (byte)(crc >> 8);
        return 12 + payloadLen;
    }

    // Little-endian readers. BitConverter assumes a little-endian CPU (true for x86 and ARM64 Android).
    public static ushort U16(byte[] p, int o) { return (ushort)(p[o] | (p[o + 1] << 8)); }
    public static short I16(byte[] p, int o) { return (short)(p[o] | (p[o + 1] << 8)); }
    public static uint U32(byte[] p, int o) { return (uint)(p[o] | (p[o + 1] << 8) | (p[o + 2] << 16) | (p[o + 3] << 24)); }
    public static int I32(byte[] p, int o) { return p[o] | (p[o + 1] << 8) | (p[o + 2] << 16) | (p[o + 3] << 24); }
    public static float F32(byte[] p, int o) { return BitConverter.ToSingle(p, o); }
    static void PutF32(byte[] p, int o, float v) { Buffer.BlockCopy(BitConverter.GetBytes(v), 0, p, o, 4); }

    // HEARTBEAT as a ground station. Returns the payload length.
    public static int BuildHeartbeat(byte[] p)
    {
        Array.Clear(p, 0, 9);
        p[4] = 6;   // MAV_TYPE_GCS
        p[5] = 8;   // MAV_AUTOPILOT_INVALID
        p[6] = 0;   // base_mode
        p[7] = 4;   // MAV_STATE_ACTIVE
        p[8] = 3;   // mavlink_version
        return 9;
    }

    // COMMAND_LONG with param1 and param2 set, the rest zero. Returns the payload length.
    public static int BuildCommandLong(byte[] p, byte targetSys, byte targetComp, ushort command, float param1, float param2)
    {
        Array.Clear(p, 0, 33);
        PutF32(p, 0, param1);
        PutF32(p, 4, param2);
        p[28] = (byte)command; p[29] = (byte)(command >> 8);
        p[30] = targetSys; p[31] = targetComp; p[32] = 0;
        return 33;
    }

    // Known-answer test: encodes a GCS heartbeat and decodes a zero-truncated COMMAND_ACK.
    public static bool SelfTest()
    {
        byte[] expect = { 0xFD, 0x09, 0, 0, 0, 0xFF, 0xBE, 0, 0, 0, 0, 0, 0, 0, 6, 8, 0, 4, 3, 0x3D, 0x48 };
        var payload = new byte[255];
        var tx = new byte[280];
        int n = Encode(tx, IdHeartbeat, payload, BuildHeartbeat(payload), 0, 255, 190);
        if (n != expect.Length) return false;
        for (int i = 0; i < n; i++) if (tx[i] != expect[i]) return false;

        byte[] ack = { 0xFD, 0x02, 0, 0, 7, 1, 1, 0x4D, 0, 0, 0xFF, 0x01, 0xC8, 0xFE };
        var f = new MavFrame { payload = new byte[255] };
        if (TryParse(ack, 0, ack.Length, ref f, out int used) != MavParse.Ok) return false;
        return used == ack.Length && f.msgId == IdCommandAck && f.seq == 7
            && U16(f.payload, 0) == CmdSetMessageInterval && f.payload[2] == 0;
    }
}
```

## `Assets/Scripts/Mavlink/MavLinkBridge.cs`

```csharp
using System;
using System.Collections.Generic;
using System.Diagnostics;
using UnityEngine;

// GAME TRACK STAND-IN. Same public API as the Phase 4 MavLinkBridge with its Phase 7 and Phase 8
// additions, but fed by the simulated autopilot (Assets/Scripts/GameSim) instead of a UDP socket.
// Game track step G9: replace this whole file with the Phase 4 listing (step 4.3.1), apply the
// Phase 7 (7.1.2) and Phase 8 (8.1.2) edits, and remove Assets/Scripts/GameSim.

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
```

## `Assets/Scripts/AircraftSignals.cs`

```csharp
using System.Diagnostics;

public static class AircraftSignals
{
    static readonly object gate = new object();
    static readonly ushort[] pwm = new ushort[16];
    static float airspeed;
    static long lastServoStamp;

    // Hand-written parser: pass the payload of a message with ID 36.
    // Wire layout: time_usec uint32 at 0, servo1..8 uint16 at 4..19,
    // port uint8 at 20, servo9..16 uint16 at 21..36 (MAVLink 2 extension).
    // MAVLink 2 strips trailing zero bytes, so length can be under 37.
    public static void SetServoFromPayload(byte[] buf, int start, int length)
    {
        lock (gate)
        {
            for (int i = 0; i < 16; i++)
            {
                int off = i < 8 ? 4 + 2 * i : 21 + 2 * (i - 8);
                int lo = off < length ? buf[start + off] : 0;
                int hi = off + 1 < length ? buf[start + off + 1] : 0;
                pwm[i] = (ushort)(lo | (hi << 8));
            }
            lastServoStamp = Stopwatch.GetTimestamp();
        }
    }

    // Library users: call once per message with the eight (or sixteen) values.
    public static void SetServo(ushort[] values)
    {
        lock (gate)
        {
            for (int i = 0; i < 16; i++)
                pwm[i] = i < values.Length ? values[i] : (ushort)0;
            lastServoStamp = Stopwatch.GetTimestamp();
        }
    }

    public static void SetAirspeed(float metresPerSecond)
    {
        lock (gate) { airspeed = metresPerSecond; }
    }

    public static float Airspeed { get { lock (gate) { return airspeed; } } }

    // output is 1-based, as in SERVOn.
    public static int Pwm(int output)
    {
        lock (gate) { return pwm[output - 1]; }
    }

    // 0 at 1000 us, 1 at 2000 us.
    public static float Norm(int output)
    {
        float v = (Pwm(output) - 1000) / 1000f;
        return v < 0f ? 0f : (v > 1f ? 1f : v);
    }

    // True if a servo message arrived within the last second.
    public static bool ServoFresh
    {
        get
        {
            long last;
            lock (gate) { last = lastServoStamp; }
            if (last == 0) return false;
            return (Stopwatch.GetTimestamp() - last) < Stopwatch.Frequency;
        }
    }
}
```

## `Assets/Scripts/Input/VirtualRadio.cs`

```csharp
using UnityEngine;
using UnityEngine.InputSystem;

// The two Touch controllers (and the keyboard in the Editor) acting as the RadioMaster Pocket:
// sticks in Mode 2, virtual switches SA (arm), SB (3 positions) and SD (2 positions).
// Produces the same 8 PWM channels as Phase 5's RcInput: 1 roll, 2 pitch, 3 throttle, 4 yaw,
// 5 and 6 unused (65535), 7 arm switch (SA), 8 flight-mode slot (SB and SD, Phase 5 step 5.2.3).
public class VirtualRadio : MonoBehaviour
{
    public enum ThrottleStyle { Latched, Sprung }

    [Header("Sticks (Mode 2)")]
    public ThrottleStyle throttleStyle = ThrottleStyle.Latched;
    public float throttleRate = 0.6f;            // latched: throttle change per second at full stick
    [Range(0f, 0.3f)] public float deadband = 0.08f;
    [Range(0f, 1f)] public float expo = 0.3f;
    public bool pitchReversed;                    // tick if pulling back makes the nose go down
    [Header("Switches")]
    public float armHoldSeconds = 0.5f;           // A must be held this long to flip SA
    public ushort[] modePwm = { 1165, 1295, 1425, 1555, 1685, 1815 };   // slot centres, Phase 5
    public bool keyboardInEditor = true;

    [Header("Bindings (change only if the Input Debugger shows other paths)")]
    public InputAction leftStick = new InputAction("LeftStick", InputActionType.Value,
        "<XRController>{LeftHand}/{Primary2DAxis}", expectedControlType: "Vector2");
    public InputAction rightStick = new InputAction("RightStick", InputActionType.Value,
        "<XRController>{RightHand}/{Primary2DAxis}", expectedControlType: "Vector2");
    public InputAction buttonA = new InputAction("A", InputActionType.Button, "<XRController>{RightHand}/{PrimaryButton}");
    public InputAction buttonX = new InputAction("X", InputActionType.Button, "<XRController>{LeftHand}/{PrimaryButton}");
    public InputAction buttonY = new InputAction("Y", InputActionType.Button, "<XRController>{LeftHand}/{SecondaryButton}");
    public InputAction leftGrip = new InputAction("LeftGrip", InputActionType.Button, "<XRController>{LeftHand}/{GripButton}");
    public InputAction leftStickClick = new InputAction("LeftStickClick", InputActionType.Button,
        "<XRController>{LeftHand}/{Primary2DAxisClick}");

    public bool SA { get; private set; }         // true = ARM position
    public int SB { get; private set; }          // 0 up, 1 middle, 2 down
    public bool SD { get; private set; }         // false = up ("fly"), true = down ("recover")
    public float Throttle01 { get; private set; }
    public float LastUpdateTime { get; private set; } = -100f;   // Time.unscaledTime of the last channel update
    public string Status { get; private set; } = "";

    readonly ushort[] pwm = { 1500, 1500, 1000, 1500, 65535, 65535, 1000, 1165 };
    float aHeld, nextStatus;
    bool aDone;
    static readonly string[] SbName = { "up", "middle", "down" };

    // Same accessor Phase 9 step 9.3.2 adds to RcInput: 0 roll, 1 pitch, 2 throttle, 3 yaw, ... 7 mode.
    public ushort Pwm(int i) { return pwm[i]; }

    InputAction[] All() { return new[] { leftStick, rightStick, buttonA, buttonX, buttonY, leftGrip, leftStickClick }; }
    void OnEnable() { foreach (InputAction a in All()) a.Enable(); }
    void OnDisable() { foreach (InputAction a in All()) a.Disable(); }

    float Shape(float v)
    {
        float m = Mathf.Abs(v);
        if (m < deadband) return 0f;
        float n = Mathf.Clamp01((m - deadband) / (1f - deadband));
        n = (1f - expo) * n + expo * n * n * n;
        return Mathf.Sign(v) * n;
    }

    static ushort P(float v) { return (ushort)Mathf.RoundToInt(1500f + 500f * Mathf.Clamp(v, -1f, 1f)); }

    void Update()
    {
        float dt = Time.unscaledDeltaTime;
        Vector2 l = leftStick.ReadValue<Vector2>(), r = rightStick.ReadValue<Vector2>();
        bool a = buttonA.IsPressed();
        bool sbUp = buttonY.WasPressedThisFrame(), sbDown = buttonX.WasPressedThisFrame();
        bool sdFlip = leftGrip.WasPressedThisFrame(), mid = leftStickClick.WasPressedThisFrame();

        Keyboard k = keyboardInEditor && Application.isEditor ? Keyboard.current : null;
        if (k != null)
        {
            if (k.wKey.isPressed) l.y = 1f; else if (k.sKey.isPressed) l.y = -1f;
            if (k.dKey.isPressed) l.x = 1f; else if (k.aKey.isPressed) l.x = -1f;
            if (k.upArrowKey.isPressed) r.y = 1f; else if (k.downArrowKey.isPressed) r.y = -1f;
            if (k.rightArrowKey.isPressed) r.x = 1f; else if (k.leftArrowKey.isPressed) r.x = -1f;
            a |= k.spaceKey.isPressed;
            sbUp |= k.qKey.wasPressedThisFrame; sbDown |= k.eKey.wasPressedThisFrame;
            sdFlip |= k.rKey.wasPressedThisFrame; mid |= k.tKey.wasPressedThisFrame;
        }

        if (sbUp) SB = Mathf.Max(0, SB - 1);
        if (sbDown) SB = Mathf.Min(2, SB + 1);
        if (sdFlip) SD = !SD;
        if (a)
        {
            aHeld += dt;
            if (!aDone && aHeld >= armHoldSeconds) { SA = !SA; aDone = true; }
        }
        else { aHeld = 0f; aDone = false; }

        float ly = Shape(l.y);
        if (throttleStyle == ThrottleStyle.Sprung) Throttle01 = 0.5f + 0.5f * ly;
        else
        {
            Throttle01 = Mathf.Clamp01(Throttle01 + ly * throttleRate * dt);
            if (mid) Throttle01 = 0.5f;
        }

        pwm[0] = P(Shape(r.x));                                   // roll right = high
        pwm[1] = P(pitchReversed ? Shape(r.y) : -Shape(r.y));     // stick back = high = nose up
        pwm[2] = (ushort)Mathf.RoundToInt(1000f + 1000f * Throttle01);
        pwm[3] = P(Shape(l.x));                                   // yaw right = high
        pwm[6] = (ushort)(SA ? 2000 : 1000);
        pwm[7] = modePwm[(SD ? 3 : 0) + SB];
        LastUpdateTime = Time.unscaledTime;

        if (Time.unscaledTime >= nextStatus)                      // 5 Hz, not every frame
        {
            nextStatus = Time.unscaledTime + 0.2f;
            Status = "SA " + (SA ? "ARM" : "DISARM") + "  SB " + SbName[SB] + "  SD " + (SD ? "down (recover)" : "up (fly)") +
                     "\nTHR " + Mathf.RoundToInt(Throttle01 * 100f) + "%  RC " + pwm[0] + " " + pwm[1] + " " + pwm[2] + " " + pwm[3] +
                     "  ch7 " + pwm[6] + "  ch8 " + pwm[7];
        }
    }
}
```

## `Assets/Scripts/Input/VirtualRadioPanel.cs`

```csharp
using TMPro;
using UnityEngine;

// Shows the virtual radio state and the controller layout on a world-space text.
public class VirtualRadioPanel : MonoBehaviour
{
    public VirtualRadio radio;
    public TMP_Text text;
    public bool showHelp = true;
    float next;

    public const string Help =
        "Left stick: throttle (up/down, stays put)  yaw (left/right)\n" +
        "Left stick click: throttle to the middle\n" +
        "Right stick: pitch and roll\n" +
        "A (hold): switch SA  ARM / DISARM\n" +
        "Y / X: switch SB up / down     Left grip: switch SD\n" +
        "B: how-to panel (SE)     Right stick click: recentre\n" +
        "Right grip: FPV panel     Left menu: move FPV panel";

    void Update()
    {
        if (radio == null || text == null || Time.unscaledTime < next) return;
        next = Time.unscaledTime + 0.2f;
        text.text = "RADIO (Touch controllers)\n" + radio.Status + (showHelp ? "\n\n" + Help : "");
    }
}
```
