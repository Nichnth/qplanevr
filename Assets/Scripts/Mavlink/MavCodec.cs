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
            case 36:                  crcExtra = 222; fullLen = 37; return true;   // SERVO_OUTPUT_RAW, stage 10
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
