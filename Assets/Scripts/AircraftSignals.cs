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
