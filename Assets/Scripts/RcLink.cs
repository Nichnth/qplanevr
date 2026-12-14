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

    float nextText;

    void Update()
    {
        if (statusText == null || Time.unscaledTime < nextText) return;
        nextText = Time.unscaledTime + 0.2f;      // 5 Hz: rebuilding the text every frame cost several ms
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
