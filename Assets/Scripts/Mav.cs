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
