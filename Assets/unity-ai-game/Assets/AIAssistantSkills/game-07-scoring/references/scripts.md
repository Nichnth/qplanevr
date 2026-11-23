# Code for game-07-scoring
Every file of this stage, complete. Create each one at exactly the path in its heading, with exactly this content. Do not change, merge or reformat the code.

## `Assets/Scripts/Logging/Session.cs`

```csharp
using System.Globalization;
using UnityEngine;

// Anonymous participant code and session number, kept across app restarts. No names, ever.
public static class Session
{
    public static int Participant
    {
        get { return PlayerPrefs.GetInt("p9_participant", 1); }
        set { PlayerPrefs.SetInt("p9_participant", Mathf.Clamp(value, 1, 999)); PlayerPrefs.Save(); }
    }
    public static int Number
    {
        get { return PlayerPrefs.GetInt("p9_session", 1); }
        set { PlayerPrefs.SetInt("p9_session", Mathf.Clamp(value, 1, 99)); PlayerPrefs.Save(); }
    }
    public static string Code { get { return "P" + Participant.ToString("000", CultureInfo.InvariantCulture); } }

    public static int NextAttempt(string scenarioId)
    {
        string key = "p9_att_" + Code + "_" + Number + "_" + scenarioId;
        int a = PlayerPrefs.GetInt(key, 0) + 1;
        PlayerPrefs.SetInt(key, a); PlayerPrefs.Save();
        return a;
    }
}
```

## `Assets/Scripts/Logging/SessionPanel.cs`

```csharp
using TMPro;
using UnityEngine;

public class SessionPanel : MonoBehaviour
{
    public TMP_Text label;
    void OnEnable() { Refresh(); }
    public void ParticipantUp() { Session.Participant++; Refresh(); }
    public void ParticipantDown() { Session.Participant--; Refresh(); }
    public void SessionUp() { Session.Number++; Refresh(); }
    public void SessionDown() { Session.Number--; Refresh(); }
    void Refresh() { label.text = "Participant " + Session.Code + "   Session " + Session.Number; }
}
```

## `Assets/Scripts/Logging/FlightLogger.cs`

```csharp
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Threading;
using UnityEngine;

public struct LogSample
{
    public float t;                    // s since run start (app clock)
    public uint bootMs;                // vehicle time of the position sample
    public int latE7, lonE7;
    public float e, n, alt;            // m East, North, Up from the logger origin
    public float roll, pitch, yaw;     // deg; yaw 0..360
    public float airspeed, groundspeed, climb;
    public int mode;
    public bool armed;
    public ushort rc1, rc2, rc3, rc4;
    public int obj, limits;
    public bool fresh, linkOk;
}

public class RunSummary
{
    public RunInfo run;
    public string runId, participant, file, reason;
    public int session, attempt;
    public bool passed;
    public float duration;
    public Dictionary<string, double> metrics;
    public double score;
    public List<ScoreRubric.Loss> losses;
}

public class FlightLogger : MonoBehaviour
{
    public MavLinkBridge bridge;
    public VirtualRadio rc;                       // optional; leave empty on radio path A2
    public float sampleHz = 25f;
    public string paramFileVersion = "unset"; // Phase 5 parameter file name or git short hash
    public const string Schema = "1";
    public const string Columns = "t_s,boot_ms,lat_e7,lon_e7,e_m,n_m,alt_m,roll_deg,pitch_deg,yaw_deg," +
        "airspeed_ms,groundspeed_ms,climb_ms,mode,armed,rc1,rc2,rc3,rc4,obj,limits,fresh,link_ok,frame_ms";
    const int MaxSamples = 25 * 60 * 30;     // 30 minutes at 25 Hz
    const int ChunkSize = 64 * 1024, ChunkCount = 8, MaxRow = 512;

    public readonly LogSample[] samples = new LogSample[MaxSamples];
    public int Count { get; private set; }
    public bool Recording { get; private set; }
    public string LogDir { get; private set; }
    public string LastError { get { return lastError; } }
    public long DroppedRows { get { return Interlocked.Read(ref droppedRows); } }
    public double MaxWriteMs { get { return maxWriteMs; } }
    public event Action<RunSummary> RunFinished;

    enum Kind { Data, Open, Close, Sync }

    sealed class Chunk
    {
        static readonly long[] Pow10 = { 1, 10, 100, 1000, 10000, 100000, 1000000 };
        public Kind kind;
        public byte[] b;
        public int len;
        public string path, text, path2, text2, header2;
        public ManualResetEventSlim done;

        public void Ch(char c) { b[len++] = (byte)c; }
        public void Int(long v)
        {
            if (v < 0) { Ch('-'); v = -v; }
            int start = len;
            do { b[len++] = (byte)('0' + (int)(v % 10)); v /= 10; } while (v > 0);
            for (int i = start, j = len - 1; i < j; i++, j--) { byte t = b[i]; b[i] = b[j]; b[j] = t; }
        }
        public void Fix(double v, int dec)   // fixed-point, '.' separator, culture-independent
        {
            if (double.IsNaN(v) || double.IsInfinity(v)) return;   // empty field
            if (v > 1e9) v = 1e9; else if (v < -1e9) v = -1e9;
            long scale = Pow10[dec];
            long r = (long)Math.Round(Math.Abs(v) * scale, MidpointRounding.AwayFromZero);
            if (v < 0 && r != 0) Ch('-');
            Int(r / scale);
            if (dec == 0) return;
            Ch('.');
            long frac = r % scale;
            for (long d = scale / 10; d > 0; d /= 10) { Ch((char)('0' + frac / d)); frac %= d; }
        }
    }

    readonly object gate = new object();
    readonly Queue<Chunk> free = new Queue<Chunk>(ChunkCount);
    readonly Queue<Chunk> work = new Queue<Chunk>(64);
    readonly AutoResetEvent wake = new AutoResetEvent(false);
    Thread writer;
    volatile bool running;
    volatile string lastError = "";
    long droppedRows;
    double maxWriteMs;

    Chunk cur;
    double runStart, nextSample, lastHandoff;
    uint lastBoot;
    int rowsWritten;
    long droppedAtStart;
    RunInfo run;
    string runId, runFile, participant;
    int session, attempt;
    DateTime startUtc;
    bool haveOrigin; int lat0, lon0; double mLat, mLon;

    void Awake()
    {
        for (int i = 0; i < ChunkCount; i++) free.Enqueue(new Chunk { kind = Kind.Data, b = new byte[ChunkSize] });
        LogDir = Path.Combine(Application.persistentDataPath, "logs");
        try { Directory.CreateDirectory(LogDir); }
        catch (Exception e) { lastError = "cannot create log folder: " + e.Message; }
        Debug.Log("[FlightLogger] log folder: " + LogDir);
        running = true;
        writer = new Thread(WriterLoop) { IsBackground = true, Name = "FlightLogWriter" };
        writer.Start();
    }

    void OnEnable() { ScenarioEvents.RunStarted += BeginRun; ScenarioEvents.RunEnded += EndRun; }
    void OnDisable() { ScenarioEvents.RunStarted -= BeginRun; ScenarioEvents.RunEnded -= EndRun; }

    // Same WGS84 conversion as AircraftFollower (Phase 4), so the replay lines up with the aircraft.
    void SetOrigin(int latE7, int lonE7)
    {
        lat0 = latE7; lon0 = lonE7; haveOrigin = true;
        const double a = 6378137.0, e2 = 0.00669437999014;
        double lat = lat0 * 1e-7 * Math.PI / 180.0;
        double sin = Math.Sin(lat), w = 1.0 - e2 * sin * sin;
        mLat = a * (1.0 - e2) / (w * Math.Sqrt(w)) * Math.PI / 180.0;
        mLon = a / Math.Sqrt(w) * Math.Cos(lat) * Math.PI / 180.0;
    }

    void BeginRun(RunInfo r)
    {
        if (Recording) EndRun(false, "restarted");
        if (bridge == null) { lastError = "FlightLogger: bridge not assigned"; return; }
        run = r; Count = 0; rowsWritten = 0; lastBoot = 0; droppedAtStart = DroppedRows;
        participant = Session.Code; session = Session.Number; attempt = Session.NextAttempt(r.scenarioId);
        startUtc = DateTime.UtcNow;
        runId = startUtc.ToString("yyyyMMdd'T'HHmmss'Z'", CultureInfo.InvariantCulture);
        runFile = Path.Combine(LogDir, string.Format(CultureInfo.InvariantCulture,
            "{0}_S{1:00}_{2}_A{3:00}_{4}.csv", participant, session, r.scenarioId, attempt, runId));
        MavState s = bridge.GetState();
        if (s.hasHome) SetOrigin(s.homeLatE7, s.homeLonE7);   // pad = home (Phase 8); refreshed every run
        else if (!haveOrigin && s.hasPosition && (s.position.latE7 != 0 || s.position.lonE7 != 0))
            SetOrigin(s.position.latE7, s.position.lonE7);    // no HOME_POSITION yet: first fix
        Post(new Chunk { kind = Kind.Open, path = runFile, text = Header() });
        runStart = Time.realtimeSinceStartupAsDouble;
        nextSample = runStart; lastHandoff = runStart;
        Recording = true;
    }

    static string F(double v) { return v.ToString("0.###", CultureInfo.InvariantCulture); }
    static string Clean(string s) { return string.IsNullOrEmpty(s) ? "none" : s.Replace(',', ' ').Replace('\n', ' ').Replace(' ', '_'); }

    string Header()
    {
        var c = CultureInfo.InvariantCulture;
        var sb = new StringBuilder(1500);
        void L(string k, string v) { sb.Append("# ").Append(k).Append('=').Append(v).Append('\n'); }
        L("schema", Schema); L("app_version", Application.version); L("param_file", Clean(paramFileVersion));
        L("rubric", ScoreRubric.Version); L("participant", participant); L("session", session.ToString(c));
        L("scenario", run.scenarioId); L("scenario_name", Clean(run.scenarioName));
        L("attempt", attempt.ToString(c)); L("run_id", runId); L("start_utc", startUtc.ToString("o", c));
        L("objectives", string.Join("|", run.objectiveKinds));
        L("target_alt_m", F(run.targetAltM));
        L("target_en_m", run.hasTargetEN ? F(run.targetEN.x) + ";" + F(run.targetEN.y) : "none");
        L("target_heading_deg", run.hasTargetHeading ? F(run.targetHeadingDeg) : "none");
        L("cruise_alt_m", F(run.cruiseAltM));
        L("pad_en_m", F(run.padEN.x) + ";" + F(run.padEN.y));
        L("transition_airspeed_ms", F(run.transitionAirspeedMs));
        L("settle_s", F(MetricsCalculator.SettleS)); L("touchdown_alt_m", F(MetricsCalculator.TouchdownAltM));
        L("vz_window_s", F(MetricsCalculator.VzWindowS)); L("reach_frac", F(MetricsCalculator.ReachFrac));
        L("trans_extra_s", F(MetricsCalculator.TransExtraS));
        L("origin_lat_e7", haveOrigin ? lat0.ToString(c) : "none");
        L("origin_lon_e7", haveOrigin ? lon0.ToString(c) : "none");
        L("sample_hz", F(sampleHz)); L("limit_bits", "0:bank_1:min_alt_2:fence_3:low_airspeed_4:hard");
        sb.Append(Columns).Append('\n');
        return sb.ToString();
    }

    void Update()
    {
        if (!Recording) return;
        double now = Time.realtimeSinceStartupAsDouble;
        if (now - lastHandoff >= 1.0) { Handoff(); lastHandoff = now; }
        if (now < nextSample) return;
        nextSample += 1.0 / sampleHz;
        if (nextSample < now) nextSample = now + 1.0 / sampleHz;   // after a hitch, do not burst
        if (Count >= MaxSamples) { lastError = "run longer than 30 min; sampling stopped"; return; }

        MavState st = bridge.GetState();
        LogSample x = default;
        x.t = (float)(now - runStart);
        x.bootMs = st.position.timeBootMs;
        x.latE7 = st.position.latE7; x.lonE7 = st.position.lonE7;
        bool valid = st.hasPosition && (x.latE7 != 0 || x.lonE7 != 0);
        if (valid && !haveOrigin) SetOrigin(x.latE7, x.lonE7);
        if (haveOrigin)
        {
            x.n = (float)((x.latE7 - lat0) * 1e-7 * mLat);
            x.e = (float)((x.lonE7 - lon0) * 1e-7 * mLon);
        }
        x.alt = st.position.relAltMm * 0.001f;
        x.roll = st.attitude.roll * Mathf.Rad2Deg;
        x.pitch = st.attitude.pitch * Mathf.Rad2Deg;
        float yaw = st.attitude.yaw * Mathf.Rad2Deg;
        x.yaw = yaw < 0f ? yaw + 360f : yaw;
        x.airspeed = st.airspeed; x.groundspeed = st.groundspeed; x.climb = st.climb;
        x.mode = (int)st.customMode; x.armed = st.Armed;
        if (rc != null) { x.rc1 = rc.Pwm(0); x.rc2 = rc.Pwm(1); x.rc3 = rc.Pwm(2); x.rc4 = rc.Pwm(3); }
        x.obj = ScenarioEvents.ObjectiveIndex; x.limits = ScenarioEvents.LimitFlags;
        x.fresh = valid && x.bootMs != lastBoot; lastBoot = x.bootMs;
        x.linkOk = MavLinkBridge.Now - st.position.recvTime < 0.5;
        samples[Count++] = x;
        WriteRow(ref x, Time.unscaledDeltaTime * 1000f);
    }

    void WriteRow(ref LogSample x, float frameMs)
    {
        if (cur == null || cur.len + MaxRow > cur.b.Length)
        {
            Handoff();
            if (cur == null) { Interlocked.Increment(ref droppedRows); return; }   // writer behind: drop, never block
        }
        Chunk c = cur;
        c.Fix(x.t, 3); c.Ch(','); c.Int(x.bootMs); c.Ch(','); c.Int(x.latE7); c.Ch(','); c.Int(x.lonE7); c.Ch(',');
        c.Fix(x.e, 3); c.Ch(','); c.Fix(x.n, 3); c.Ch(','); c.Fix(x.alt, 3); c.Ch(',');
        c.Fix(x.roll, 2); c.Ch(','); c.Fix(x.pitch, 2); c.Ch(','); c.Fix(x.yaw, 2); c.Ch(',');
        c.Fix(x.airspeed, 2); c.Ch(','); c.Fix(x.groundspeed, 2); c.Ch(','); c.Fix(x.climb, 2); c.Ch(',');
        c.Int(x.mode); c.Ch(','); c.Ch(x.armed ? '1' : '0'); c.Ch(',');
        c.Int(x.rc1); c.Ch(','); c.Int(x.rc2); c.Ch(','); c.Int(x.rc3); c.Ch(','); c.Int(x.rc4); c.Ch(',');
        c.Int(x.obj); c.Ch(','); c.Int(x.limits); c.Ch(',');
        c.Ch(x.fresh ? '1' : '0'); c.Ch(','); c.Ch(x.linkOk ? '1' : '0'); c.Ch(',');
        c.Fix(frameMs, 1); c.Ch('\n');
        rowsWritten++;
    }

    void Handoff()
    {
        lock (gate)
        {
            if (cur != null && cur.len > 0) { work.Enqueue(cur); cur = null; }
            if (cur == null && free.Count > 0) cur = free.Dequeue();
        }
        wake.Set();
    }

    void Post(Chunk cmd)   // keeps order: pending rows first, then the command
    {
        lock (gate)
        {
            if (cur != null && cur.len > 0) { work.Enqueue(cur); cur = null; }
            work.Enqueue(cmd);
            if (cur == null && free.Count > 0) cur = free.Dequeue();
        }
        wake.Set();
    }

    void EndRun(bool passed, string reason)
    {
        if (!Recording) return;
        Recording = false;
        float duration = (float)(Time.realtimeSinceStartupAsDouble - runStart);
        Dictionary<string, double> m = MetricsCalculator.Compute(samples, Count, run);
        var losses = new List<ScoreRubric.Loss>();
        double score = ScoreRubric.Score(ScoreRubric.For(run.scenarioId), m, losses);
        long dropped = DroppedRows - droppedAtStart;
        var c = CultureInfo.InvariantCulture;
        string footer = string.Format(c, "# end rows={0} dropped={1} passed={2} reason={3}\n",
            rowsWritten, dropped, passed ? 1 : 0, Clean(reason));

        var row = new StringBuilder(600);
        row.Append(Schema).Append(',').Append(runId).Append(',').Append(participant).Append(',')
           .Append(session.ToString(c)).Append(',').Append(run.scenarioId).Append(',').Append(attempt.ToString(c)).Append(',')
           .Append(startUtc.ToString("o", c)).Append(',').Append(F(duration)).Append(',').Append(passed ? '1' : '0').Append(',')
           .Append(Clean(reason)).Append(',').Append(score.ToString("0.#", c));
        foreach (string k in MetricsCalculator.Keys)
        {
            double v = m[k];
            row.Append(',');
            if (!double.IsNaN(v)) row.Append(v.ToString("0.####", c));
        }
        row.Append(',').Append(Clean(Application.version)).Append(',').Append(Clean(paramFileVersion)).Append(',')
           .Append(ScoreRubric.Version).Append(',').Append(F(sampleHz)).Append(',').Append(rowsWritten.ToString(c)).Append(',')
           .Append(dropped.ToString(c)).Append(',').Append(Path.GetFileName(runFile)).Append('\n');
        string head = "schema,run_id,participant,session,scenario,attempt,start_utc,duration_s,passed,end_reason,score," +
            string.Join(",", MetricsCalculator.Keys) + ",app_version,param_file,rubric,sample_hz,rows,dropped_rows,log_file\n";

        Post(new Chunk { kind = Kind.Close, text = footer, path2 = Path.Combine(LogDir, "runs.csv"), text2 = row.ToString(), header2 = head });

        RunFinished?.Invoke(new RunSummary
        {
            run = run, runId = runId, participant = participant, session = session, attempt = attempt,
            passed = passed, reason = reason, duration = duration, metrics = m, score = score, losses = losses,
            file = Path.GetFileName(runFile)
        });
    }

    void WriterLoop()
    {
        FileStream fs = null;
        var sw = new System.Diagnostics.Stopwatch();
        var utf8 = new UTF8Encoding(false);
        while (true)
        {
            wake.WaitOne(250);
            while (true)
            {
                Chunk c;
                lock (gate) { if (work.Count == 0) break; c = work.Dequeue(); }
                try
                {
                    switch (c.kind)
                    {
                        case Kind.Open:
                            CloseFile(ref fs);
                            fs = new FileStream(c.path, FileMode.Create, FileAccess.Write, FileShare.Read);
                            byte[] h = utf8.GetBytes(c.text); fs.Write(h, 0, h.Length); fs.Flush(true);
                            break;
                        case Kind.Data:
                            if (fs == null) { int lines = 0; for (int i = 0; i < c.len; i++) if (c.b[i] == '\n') lines++; Interlocked.Add(ref droppedRows, lines); break; }
                            sw.Reset(); sw.Start();
                            fs.Write(c.b, 0, c.len); fs.Flush(true);
                            sw.Stop();
                            if (sw.Elapsed.TotalMilliseconds > maxWriteMs) maxWriteMs = sw.Elapsed.TotalMilliseconds;
                            break;
                        case Kind.Close:
                            if (fs != null) { byte[] f = utf8.GetBytes(c.text); fs.Write(f, 0, f.Length); }
                            CloseFile(ref fs);
                            bool isNew = !File.Exists(c.path2);
                            File.AppendAllText(c.path2, (isNew ? c.header2 : "") + c.text2, utf8);
                            break;
                        case Kind.Sync:
                            if (fs != null) fs.Flush(true);
                            break;
                    }
                }
                catch (Exception e) { lastError = c.kind + ": " + e.Message; }
                finally
                {
                    if (c.kind == Kind.Data) { c.len = 0; lock (gate) free.Enqueue(c); }
                    if (c.done != null) c.done.Set();
                }
            }
            if (!running) { lock (gate) { if (work.Count == 0) break; } }
        }
        CloseFile(ref fs);
    }

    static void CloseFile(ref FileStream fs)
    {
        if (fs == null) return;
        fs.Flush(true); fs.Dispose(); fs = null;
    }

    void FlushBlocking(int timeoutMs)
    {
        if (writer == null) return;
        var done = new ManualResetEventSlim(false);
        Post(new Chunk { kind = Kind.Sync, done = done });
        if (!done.Wait(timeoutMs)) lastError = "flush timed out";
    }

    void OnApplicationPause(bool paused) { if (paused) FlushBlocking(500); }
    void OnApplicationFocus(bool focus) { if (!focus && writer != null) Post(new Chunk { kind = Kind.Sync }); }   // no wait
    void OnApplicationQuit() { Shutdown(); }
    void OnDestroy() { Shutdown(); }

    void Shutdown()
    {
        if (writer == null) return;
        if (Recording) EndRun(false, "app_quit");
        running = false; wake.Set();
        writer.Join(2000);
        writer = null;
    }
}
```

## `Assets/Scripts/Logging/MetricsCalculator.cs`

```csharp
using System;
using System.Collections.Generic;

public static class MetricsCalculator
{
    public const float SettleS = 3f, TouchdownAltM = 0.3f, VzWindowS = 0.5f, ReachFrac = 0.95f, TransExtraS = 3f;
    const float LandArmedAboveM = 2f;
    public static readonly string[] Keys = {
        "takeoff_time_s", "takeoff_overshoot_m", "takeoff_drift_m",
        "hover_alt_rms_m", "hover_horiz_rms_m", "hover_drift_max_m", "hover_heading_rms_deg",
        "trans_alt_loss_m", "trans_time_s", "cruise_alt_rms_m",
        "land_dist_m", "land_vz_ms", "smooth_per_s", "limit_count", "limit_time_s" };

    static double T(LogSample s) { return s.bootMs * 0.001; }
    static bool IsQ(int mode) { return mode >= 17 && mode <= 21; }
    static double Dist(double a, double b) { return Math.Sqrt(a * a + b * b); }
    static double Wrap180(double d) { d = (d + 180.0) % 360.0; if (d < 0) d += 360.0; return d - 180.0; }

    static readonly string[] KindOrder = { "takeoff", "hover", "transition", "cruise", "landing" };

    // Steps that form the window of a kind (9.1.3): hover = first step of that kind; cruise = every step
    // of that kind; takeoff, transition, landing = the first unbroken block of steps of that kind.
    // Any other kind (Phase 8 uses "none" for unscored steps) is in no window.
    public static bool[] Select(string[] kinds, string kind)
    {
        var sel = new bool[kinds.Length];
        int first = Array.IndexOf(kinds, kind);
        if (first < 0) return sel;
        if (kind == "hover") sel[first] = true;
        else if (kind == "cruise") { for (int i = 0; i < kinds.Length; i++) sel[i] = kinds[i] == kind; }
        else for (int i = first; i < kinds.Length && kinds[i] == kind; i++) sel[i] = true;
        return sel;
    }

    public static Dictionary<string, double> Compute(LogSample[] s, int n, RunInfo r)
    {
        var m = new Dictionary<string, double>();
        foreach (string k in Keys) m[k] = double.NaN;
        string[] kinds = r.objectiveKinds ?? new string[0];
        var f = new List<int>(n);
        for (int i = 0; i < n; i++) if (s[i].fresh) f.Add(i);
        foreach (string kind in KindOrder)
        {
            bool[] sel = Select(kinds, kind);
            var w = new List<int>();
            foreach (int i in f) if (s[i].obj >= 0 && s[i].obj < sel.Length && sel[s[i].obj]) w.Add(i);
            if (w.Count < 2) continue;
            switch (kind)
            {
                case "takeoff": Takeoff(s, w, r, m); break;
                case "hover": Hover(s, w, r, m); break;
                case "transition": Transition(s, f, w, r, m); break;
                case "cruise":
                    double se = 0; foreach (int i in w) { double d = s[i].alt - r.cruiseAltM; se += d * d; }
                    m["cruise_alt_rms_m"] = Math.Sqrt(se / w.Count); break;
                case "landing": Landing(s, w, r, m); break;
            }
        }
        Smooth(s, n, m);
        Limits(s, n, m);
        return m;
    }

    static void Takeoff(LogSample[] s, List<int> w, RunInfo r, Dictionary<string, double> m)
    {
        int a = -1;
        foreach (int i in w) if (s[i].armed) { a = i; break; }
        if (a < 0) return;
        double maxD = 0, maxAlt = double.MinValue; int reach = -1;
        foreach (int i in w)
        {
            if (T(s[i]) < T(s[a])) continue;
            maxD = Math.Max(maxD, Dist(s[i].e - s[a].e, s[i].n - s[a].n));
            if (reach < 0 && s[i].alt >= ReachFrac * r.targetAltM) reach = i;
            if (reach >= 0) maxAlt = Math.Max(maxAlt, s[i].alt);
        }
        m["takeoff_drift_m"] = maxD;
        if (reach >= 0)
        {
            m["takeoff_time_s"] = T(s[reach]) - T(s[a]);
            m["takeoff_overshoot_m"] = Math.Max(0, maxAlt - r.targetAltM);
        }
    }

    static void Hover(LogSample[] s, List<int> w, RunInfo r, Dictionary<string, double> m)
    {
        double t0 = T(s[w[0]]) + SettleS;
        int first = -1, c = 0;
        double sa = 0, sh = 0, sy = 0, maxD = 0;
        foreach (int i in w)
        {
            if (T(s[i]) < t0) continue;
            if (first < 0) first = i;
            double re = r.hasTargetEN ? r.targetEN.x : s[first].e;
            double rn = r.hasTargetEN ? r.targetEN.y : s[first].n;
            double ry = s[first].yaw;   // heading hold: reference is the first settled heading
            double da = s[i].alt - r.targetAltM; sa += da * da;
            double dh = Dist(s[i].e - re, s[i].n - rn); sh += dh * dh;
            double dy = Wrap180(s[i].yaw - ry); sy += dy * dy;
            maxD = Math.Max(maxD, Dist(s[i].e - s[first].e, s[i].n - s[first].n));
            c++;
        }
        if (c == 0) return;
        m["hover_alt_rms_m"] = Math.Sqrt(sa / c);
        m["hover_horiz_rms_m"] = Math.Sqrt(sh / c);
        m["hover_heading_rms_deg"] = Math.Sqrt(sy / c);
        m["hover_drift_max_m"] = maxD;
    }

    // f: all fresh rows; w: fresh rows of the window. The loss window may run past the window's end.
    static void Transition(LogSample[] s, List<int> f, List<int> w, RunInfo r, Dictionary<string, double> m)
    {
        int start = -1;
        foreach (int i in w) if (!IsQ(s[i].mode)) { start = i; break; }
        if (start < 0) return;
        int ts = f.IndexOf(start);
        double h0 = s[f[ts]].alt, t0 = T(s[f[ts]]);
        int te = -1;
        for (int j = ts; j < f.Count; j++) if (s[f[j]].airspeed >= r.transitionAirspeedMs) { te = j; break; }
        double tEnd = te >= 0 ? T(s[f[te]]) + TransExtraS : T(s[w[w.Count - 1]]);
        double minH = h0;
        for (int j = ts; j < f.Count && T(s[f[j]]) <= tEnd; j++) minH = Math.Min(minH, s[f[j]].alt);
        m["trans_alt_loss_m"] = Math.Max(0, h0 - minH);
        if (te >= 0) m["trans_time_s"] = T(s[f[te]]) - t0;
    }

    static void Landing(LogSample[] s, List<int> w, RunInfo r, Dictionary<string, double> m)
    {
        int td = -1; bool up = false;
        foreach (int i in w)
        {
            if (s[i].alt > LandArmedAboveM) up = true;
            if (up && (s[i].alt <= TouchdownAltM || !s[i].armed)) { td = i; break; }
        }
        if (td < 0) return;
        m["land_dist_m"] = Dist(s[td].e - r.padEN.x, s[td].n - r.padEN.y);
        int j = -1; double tt = T(s[td]) - VzWindowS;
        foreach (int i in w) { if (T(s[i]) <= tt) j = i; else break; }
        if (j >= 0 && T(s[td]) > T(s[j])) m["land_vz_ms"] = (s[j].alt - s[td].alt) / (T(s[td]) - T(s[j]));
    }

    static void Smooth(LogSample[] s, int n, Dictionary<string, double> m)
    {
        double sum = 0, time = 0;
        for (int i = 1; i < n; i++)
        {
            if (!s[i].armed || !s[i - 1].armed || s[i].rc3 == 0) continue;
            sum += (Math.Abs(s[i].rc1 - s[i - 1].rc1) + Math.Abs(s[i].rc2 - s[i - 1].rc2) +
                    Math.Abs(s[i].rc3 - s[i - 1].rc3) + Math.Abs(s[i].rc4 - s[i - 1].rc4)) / 500.0;
            time += s[i].t - s[i - 1].t;
        }
        if (time > 0) m["smooth_per_s"] = sum / time;
    }

    static void Limits(LogSample[] s, int n, Dictionary<string, double> m)
    {
        int prev = 0, count = 0; double time = 0;
        for (int i = 0; i < n; i++)
        {
            int rising = s[i].limits & ~prev;
            while (rising != 0) { count += rising & 1; rising >>= 1; }
            if (s[i].limits != 0 && i > 0) time += s[i].t - s[i - 1].t;
            prev = s[i].limits;
        }
        m["limit_count"] = count; m["limit_time_s"] = time;
    }

    // Synthetic hover: 60 s at 25 Hz, height 10 + sin, 1 m east of target, heading alternating 355/5 deg
    // (tests the wrap at North). Two hover steps: only the first may count.
    public static string SelfTest()
    {
        var s = new LogSample[1500];
        for (int i = 0; i < s.Length; i++)
        {
            double t = i / 25.0;
            s[i] = new LogSample { t = (float)t, bootMs = (uint)(1000 + i * 40), fresh = true, armed = true,
                obj = i < 1400 ? 0 : 1, e = i < 1400 ? 1f : 50f, n = 0f,
                alt = (float)(10 + Math.Sin(2 * Math.PI * 0.2 * t)), yaw = i % 2 == 0 ? 355f : 5f, mode = 19 };
        }
        var r = new RunInfo { objectiveKinds = new[] { "hover", "hover" }, targetAltM = 10f, hasTargetEN = true };
        var m = Compute(s, s.Length, r);
        bool ok = Math.Abs(m["hover_alt_rms_m"] - 0.7071) < 0.02 && Math.Abs(m["hover_horiz_rms_m"] - 1.0) < 1e-3
                  && Math.Abs(m["hover_heading_rms_deg"] - 7.068) < 0.01 && m["hover_drift_max_m"] < 1e-3;
        return (ok ? "PASS" : "FAIL") + string.Format(System.Globalization.CultureInfo.InvariantCulture,
            " alt_rms={0:0.0000} (0.7071) horiz_rms={1:0.000} (1) heading_rms={2:0.000} (7.068) drift={3:0.000} (0)",
            m["hover_alt_rms_m"], m["hover_horiz_rms_m"], m["hover_heading_rms_deg"], m["hover_drift_max_m"]);
    }
}
```

## `Assets/Scripts/Logging/ScoreRubric.cs`

```csharp
using System;
using System.Collections.Generic;

public static class ScoreRubric
{
    public const string Version = "R0-draft";   // set to R1 and freeze before the main study

    public struct Rule { public string key, label, unit; public double good, bad, weight; }
    public struct Loss { public Rule rule; public double value, subScore, lost; }

    static Rule R(string k, string label, string unit, double good, double bad, double w)
    { return new Rule { key = k, label = label, unit = unit, good = good, bad = bad, weight = w }; }

    static readonly Rule Smooth = R("smooth_per_s", "Stick activity", "/s", 0.5, 3, 0.10);
    static readonly Rule Limits = R("limit_count", "Limit violations", "", 0, 3, 0.20);

    static readonly Rule[] S1 = {
        R("takeoff_time_s", "Time to target height", "s", 10, 40, 0.20),
        R("takeoff_overshoot_m", "Height overshoot", "m", 0.5, 5, 0.20),
        R("takeoff_drift_m", "Drift during takeoff", "m", 1, 6, 0.30), Smooth, Limits };
    static readonly Rule[] S2 = {
        R("hover_alt_rms_m", "Height hold (RMS)", "m", 0.5, 3, 0.25),
        R("hover_horiz_rms_m", "Position hold (RMS)", "m", 1, 5, 0.20),
        R("hover_drift_max_m", "Largest drift", "m", 1.5, 8, 0.10),
        R("hover_heading_rms_deg", "Heading hold (RMS)", "deg", 5, 30, 0.15), Smooth, Limits };
    static readonly Rule[] S3 = {
        R("trans_alt_loss_m", "Height lost in transition", "m", 2, 15, 0.30),
        R("trans_time_s", "Transition time", "s", 8, 25, 0.15),
        R("cruise_alt_rms_m", "Cruise height hold (RMS)", "m", 3, 15, 0.25), Smooth, Limits };
    static readonly Rule[] S4 = {
        R("land_dist_m", "Landing distance from pad", "m", 1, 8, 0.35),
        R("land_vz_ms", "Touchdown descent rate", "m/s", 0.5, 2.0, 0.35), Smooth, Limits };
    static readonly Rule[] S5 = {
        R("takeoff_drift_m", "Drift during takeoff", "m", 1, 6, 0.10),
        R("hover_alt_rms_m", "Height hold (RMS)", "m", 0.5, 3, 0.10),
        R("hover_horiz_rms_m", "Position hold (RMS)", "m", 1, 5, 0.10),
        R("trans_alt_loss_m", "Height lost in transition", "m", 2, 15, 0.15),
        R("cruise_alt_rms_m", "Cruise height hold (RMS)", "m", 3, 15, 0.05),
        R("land_dist_m", "Landing distance from pad", "m", 1, 8, 0.15),
        R("land_vz_ms", "Touchdown descent rate", "m/s", 0.5, 2.0, 0.15),
        R("smooth_per_s", "Stick activity", "/s", 0.5, 3, 0.05),
        R("limit_count", "Limit violations", "", 0, 3, 0.15) };

    public static Rule[] For(string scenarioId)
    {
        switch (scenarioId) { case "S1": return S1; case "S2": return S2; case "S3": return S3; case "S4": return S4; default: return S5; }
    }

    // Fills losses (sorted, largest first) and returns the 0..100 score.
    public static double Score(Rule[] rules, Dictionary<string, double> m, List<Loss> losses)
    {
        double sumW = 0, sum = 0;
        foreach (Rule r in rules) sumW += r.weight;
        foreach (Rule r in rules)
        {
            double v;
            if (!m.TryGetValue(r.key, out v)) v = double.NaN;
            double s = double.IsNaN(v) ? 0 : Math.Max(0, Math.Min(1, (r.bad - v) / (r.bad - r.good)));
            sum += r.weight * s;
            losses.Add(new Loss { rule = r, value = v, subScore = s, lost = 100 * r.weight * (1 - s) / sumW });
        }
        losses.Sort((a, b) => b.lost.CompareTo(a.lost));
        return sumW > 0 ? Math.Round(100 * sum / sumW, 1) : 0;
    }
}
```

## `Assets/Scripts/Logging/DebriefView.cs`

```csharp
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Threading.Tasks;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class DebriefView : MonoBehaviour
{
    public FlightLogger logger;
    public GameObject panel;        // world-space canvas root
    public TMP_Text body, scrubLabel;
    public Slider scrub;
    public LineRenderer path;       // must sit under the same parent as the Phase 4 aircraft, at local origin
    public Transform marker;        // small aircraft model or sphere, same parent as path
    public int maxPoints = 2000;

    readonly List<int> idx = new List<int>();
    Task<string[]> historyTask;
    RunSummary last;

    // Lives on an always-active object, not on the panel: hiding the panel must not unsubscribe it.
    void Awake() { scrub.onValueChanged.AddListener(OnScrub); panel.SetActive(false); logger.RunFinished += Show; }
    void OnDestroy() { if (logger != null) logger.RunFinished -= Show; }
    public void Hide() { panel.SetActive(false); path.positionCount = 0; marker.gameObject.SetActive(false); }

    static Vector3 P(LogSample s) { return new Vector3(s.e, s.alt, s.n); }   // x East, y Up, z North

    void Show(RunSummary s)
    {
        last = s;
        LogSample[] x = logger.samples;
        int fresh = 0;
        for (int i = 0; i < logger.Count; i++) if (x[i].fresh) fresh++;
        int stride = Mathf.Max(1, Mathf.CeilToInt(fresh / (float)maxPoints)), k = 0;
        idx.Clear();
        for (int i = 0; i < logger.Count; i++) if (x[i].fresh && (k++ % stride) == 0) idx.Add(i);

        path.useWorldSpace = false;
        path.positionCount = idx.Count;
        for (int j = 0; j < idx.Count; j++) path.SetPosition(j, P(x[idx[j]]));
        marker.gameObject.SetActive(idx.Count > 0);
        scrub.wholeNumbers = true; scrub.minValue = 0; scrub.maxValue = Mathf.Max(0, idx.Count - 1);
        scrub.SetValueWithoutNotify(scrub.maxValue);
        if (idx.Count > 0) OnScrub(scrub.maxValue);

        body.text = Report(s, null);
        string runs = Path.Combine(logger.LogDir, "runs.csv");
        historyTask = Task.Run(() => ReadShared(runs));   // off the main thread
        panel.SetActive(true);
    }

    // The writer thread may be appending to runs.csv right now, so allow shared write access.
    static string[] ReadShared(string p)
    {
        if (!File.Exists(p)) return new string[0];
        var lines = new List<string>();
        using (var fs = new FileStream(p, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
        using (var rd = new StreamReader(fs))
        { string l; while ((l = rd.ReadLine()) != null) lines.Add(l); }
        return lines.ToArray();
    }

    void Update()
    {
        if (historyTask == null || !historyTask.IsCompleted) return;
        string[] h = historyTask.Status == TaskStatus.RanToCompletion ? historyTask.Result : null;
        historyTask = null;
        if (last != null) body.text = Report(last, h);
    }

    void OnScrub(float v)
    {
        if (idx.Count == 0) return;
        LogSample s = logger.samples[idx[Mathf.Clamp((int)v, 0, idx.Count - 1)]];
        marker.localPosition = P(s);
        marker.localRotation = Quaternion.Euler(-s.pitch, s.yaw, -s.roll);   // Phase 4 convention, degrees
        scrubLabel.text = string.Format(CultureInfo.InvariantCulture, "t {0:0.0} s   height {1:0.0} m   airspeed {2:0.0} m/s   {3}{4}",
            s.t, s.alt, s.airspeed, ModeName(s.mode), s.limits != 0 ? "   LIMIT" : "");
    }

    static string ModeName(int m)
    {
        switch (m)
        {
            case 5: return "FBWA"; case 17: return "QSTABILIZE"; case 18: return "QHOVER";
            case 19: return "QLOITER"; case 20: return "QLAND"; case 21: return "QRTL"; default: return "mode " + m;
        }
    }

    string Report(RunSummary s, string[] history)
    {
        var c = CultureInfo.InvariantCulture;
        var sb = new StringBuilder();
        sb.AppendFormat(c, "<b>Score {0:0} / 100</b>   {1}\n", s.score, s.passed ? "PASS" : "FAIL (" + s.reason + ")");
        sb.AppendFormat(c, "{0} {1}, attempt {2}, {3:0} s\n\n<b>Main errors</b>\n", s.run.scenarioId, s.run.scenarioName, s.attempt, s.duration);
        int shown = 0;
        foreach (ScoreRubric.Loss l in s.losses)
        {
            if (shown == 3 || l.lost < 1) break;
            string v = double.IsNaN(l.value) ? "not achieved" : l.value.ToString("0.00", c) + " " + l.rule.unit;
            sb.AppendFormat(c, "{0}. {1}: {2} (good {3} {5} or less, poor {4} {5} or more), -{6:0} points\n",
                ++shown, l.rule.label, v, l.rule.good, l.rule.bad, l.rule.unit, l.lost);
        }
        if (shown == 0) sb.Append("None\n");
        if (logger.LastError.Length > 0) sb.Append("\n<color=#ff5050>Logging problem: ").Append(logger.LastError).Append("</color>\n");
        if (logger.DroppedRows > 0) sb.AppendFormat(c, "<color=#ff5050>Dropped log rows: {0}</color>\n", logger.DroppedRows);
        if (history != null)
        {
            sb.Append("\n<b>Earlier runs, ").Append(s.participant).Append("</b>\n");
            int n = 0;
            for (int i = history.Length - 1; i >= 1 && n < 5; i--)
            {
                string[] f = history[i].Split(',');
                if (f.Length < 11 || f[2] != s.participant || f[1] == s.runId) continue;
                sb.AppendFormat(c, "session {0}, {1}, attempt {2}: {3} {4}\n", f[3], f[4], f[5], f[10], f[8] == "1" ? "pass" : "fail");
                n++;
            }
        }
        sb.Append("\nLog: ").Append(s.file);
        return sb.ToString();
    }
}
```

## `Assets/Scripts/Logging/DebugRunDriver.cs`

```csharp
using UnityEngine;

// Editor-only helper: starts and ends runs from the component's context menu (right-click its header).
public class DebugRunDriver : MonoBehaviour
{
    public MavLinkBridge bridge;
    public RunInfo run = new RunInfo();
    public bool relativeTargets = true;     // target height = current height + offset
    public float altOffsetM = 2f;

    [ContextMenu("Start run")]
    public void StartRun()
    {
        if (relativeTargets)
        {
            run.targetAltM = bridge.GetState().position.relAltMm * 0.001f + altOffsetM;
            Debug.Log("[DebugRunDriver] target height " + run.targetAltM + " m");
        }
        ScenarioEvents.StartRun(run);
        ScenarioEvents.StartObjective(0);
    }

    [ContextMenu("Next objective")]
    public void Next() { ScenarioEvents.StartObjective(ScenarioEvents.ObjectiveIndex + 1); }

    [ContextMenu("End run")]
    public void End() { ScenarioEvents.EndRun(true, "debug"); }

    [ContextMenu("Metrics self-test")]
    public void SelfTest() { Debug.Log("[Metrics] " + MetricsCalculator.SelfTest()); }
}
```

## `tools/check_run.py`

```python
#!/usr/bin/env python3
"""Recompute Phase 9 metrics from one run CSV and compare them with runs.csv.
Usage: python3 check_run.py RUN.csv [runs.csv]"""
import csv, math, sys

R = 6371008.8  # mean Earth radius, m
NAN = float("nan")
KEYS = ["takeoff_time_s", "takeoff_overshoot_m", "takeoff_drift_m", "hover_alt_rms_m", "hover_horiz_rms_m",
        "hover_drift_max_m", "hover_heading_rms_deg", "trans_alt_loss_m", "trans_time_s", "cruise_alt_rms_m",
        "land_dist_m", "land_vz_ms", "smooth_per_s", "limit_count", "limit_time_s"]


def load(path):
    meta, rows, footer, bad, cols = {}, [], None, 0, None
    with open(path, encoding="utf-8", errors="replace") as fh:
        for line in fh:
            line = line.rstrip("\r\n")
            if not line:
                continue
            if line.startswith("# end "):
                footer = dict(p.split("=", 1) for p in line[6:].split() if "=" in p)
            elif line.startswith("#"):
                k, _, v = line[2:].partition("=")
                meta[k] = v
            elif cols is None:
                cols = line.split(",")
            else:
                f = line.split(",")
                try:
                    if len(f) != len(cols):
                        raise ValueError
                    rows.append({c: (float(x) if x else NAN) for c, x in zip(cols, f)})
                except ValueError:
                    bad += 1
    return meta, rows, footer, bad


def num(meta, k):
    v = meta.get(k, "none")
    return None if v == "none" else float(v)


def rms(xs):
    return math.sqrt(sum(x * x for x in xs) / len(xs))


def wrap(d):
    return (d + 180.0) % 360.0 - 180.0


def is_q(mode):
    return 17 <= mode <= 21


def select(kinds, kind):
    """Step indices forming the window of a kind (9.1.3), same rule as MetricsCalculator.Select.
    Kinds other than the five (for example "none") are in no window."""
    if kind not in kinds:
        return set()
    first = kinds.index(kind)
    if kind == "hover":
        return {first}
    if kind == "cruise":
        return {i for i, k in enumerate(kinds) if k == kind}
    sel, i = set(), first
    while i < len(kinds) and kinds[i] == kind:
        sel.add(i)
        i += 1
    return sel


def compute(meta, rows):
    m = {k: NAN for k in KEYS}
    fr = [r for r in rows if r["fresh"] == 1]
    if not fr:
        return m
    lat0, lon0 = num(meta, "origin_lat_e7"), num(meta, "origin_lon_e7")
    if lat0 is None:
        lat0, lon0 = fr[0]["lat_e7"], fr[0]["lon_e7"]
    k = math.pi / 180.0 * 1e-7
    for r in fr:
        r["N"] = (r["lat_e7"] - lat0) * k * R
        r["E"] = (r["lon_e7"] - lon0) * k * R * math.cos(lat0 * k)
        r["T"] = r["boot_ms"] * 0.001
    alt_t, cruise = num(meta, "target_alt_m"), num(meta, "cruise_alt_m")
    settle, tdalt, vzwin = num(meta, "settle_s"), num(meta, "touchdown_alt_m"), num(meta, "vz_window_s")
    reach, extra, vtr = num(meta, "reach_frac"), num(meta, "trans_extra_s"), num(meta, "transition_airspeed_ms")
    ten = meta.get("target_en_m", "none")
    ten = None if ten == "none" else [float(a) for a in ten.split(";")]
    pad = [float(a) for a in meta["pad_en_m"].split(";")]
    kinds = meta["objectives"].split("|")

    for kind in ("takeoff", "hover", "transition", "cruise", "landing"):
        sel = select(kinds, kind)
        w = [r for r in fr if int(r["obj"]) in sel]
        if len(w) < 2:
            continue
        if kind == "takeoff":
            a = next((r for r in w if r["armed"] == 1), None)
            if a is None:
                continue
            md, rr, mx = 0.0, None, -1e18
            for r in w:
                if r["T"] < a["T"]:
                    continue
                md = max(md, math.hypot(r["E"] - a["E"], r["N"] - a["N"]))
                if rr is None and r["alt_m"] >= reach * alt_t:
                    rr = r
                if rr is not None:
                    mx = max(mx, r["alt_m"])
            m["takeoff_drift_m"] = md
            if rr is not None:
                m["takeoff_time_s"] = rr["T"] - a["T"]
                m["takeoff_overshoot_m"] = max(0.0, mx - alt_t)
        elif kind == "hover":
            hs = [r for r in w if r["T"] >= w[0]["T"] + settle]
            if not hs:
                continue
            f0 = hs[0]
            re_, rn = (ten[0], ten[1]) if ten else (f0["E"], f0["N"])
            ry = f0["yaw_deg"]
            m["hover_alt_rms_m"] = rms([r["alt_m"] - alt_t for r in hs])
            m["hover_horiz_rms_m"] = rms([math.hypot(r["E"] - re_, r["N"] - rn) for r in hs])
            m["hover_heading_rms_deg"] = rms([wrap(r["yaw_deg"] - ry) for r in hs])
            m["hover_drift_max_m"] = max(math.hypot(r["E"] - f0["E"], r["N"] - f0["N"]) for r in hs)
        elif kind == "transition":
            ts = next((j for j, r in enumerate(fr) if int(r["obj"]) in sel and not is_q(int(r["mode"]))), None)
            if ts is None:
                continue
            h0, t0 = fr[ts]["alt_m"], fr[ts]["T"]
            te = next((j for j in range(ts, len(fr)) if fr[j]["airspeed_ms"] >= vtr), None)
            t_end = fr[te]["T"] + extra if te is not None else w[-1]["T"]
            min_h = h0
            for j in range(ts, len(fr)):
                if fr[j]["T"] > t_end:
                    break
                min_h = min(min_h, fr[j]["alt_m"])
            m["trans_alt_loss_m"] = max(0.0, h0 - min_h)
            if te is not None:
                m["trans_time_s"] = fr[te]["T"] - t0
        elif kind == "cruise":
            m["cruise_alt_rms_m"] = rms([r["alt_m"] - cruise for r in w])
        elif kind == "landing":
            td, up = None, False
            for r in w:
                if r["alt_m"] > 2.0:
                    up = True
                if up and (r["alt_m"] <= tdalt or r["armed"] == 0):
                    td = r
                    break
            if td is None:
                continue
            m["land_dist_m"] = math.hypot(td["E"] - pad[0], td["N"] - pad[1])
            prev = [r for r in w if r["T"] <= td["T"] - vzwin]
            if prev and td["T"] > prev[-1]["T"]:
                m["land_vz_ms"] = (prev[-1]["alt_m"] - td["alt_m"]) / (td["T"] - prev[-1]["T"])

    s = t = 0.0
    for a, b in zip(rows, rows[1:]):
        if a["armed"] != 1 or b["armed"] != 1 or b["rc3"] == 0:
            continue
        s += sum(abs(b["rc%d" % c] - a["rc%d" % c]) for c in (1, 2, 3, 4)) / 500.0
        t += b["t_s"] - a["t_s"]
    if t > 0:
        m["smooth_per_s"] = s / t
    prev, cnt, tl = 0, 0, 0.0
    for j, r in enumerate(rows):
        cur = int(r["limits"])
        cnt += bin(cur & ~prev).count("1")
        if cur and j > 0:
            tl += r["t_s"] - rows[j - 1]["t_s"]
        prev = cur
    m["limit_count"], m["limit_time_s"] = float(cnt), tl
    return m


def main():
    meta, rows, footer, bad = load(sys.argv[1])
    ok = True
    print("run", meta.get("run_id"), meta.get("participant"), meta.get("scenario"), "rows", len(rows))
    if footer is None:
        print("WARNING: no '# end' footer: the run did not close cleanly")
    elif int(footer["rows"]) != len(rows):
        print("WARNING: footer says", footer["rows"], "rows, file has", len(rows))
    if footer and footer.get("dropped", "0") != "0":
        print("WARNING: rows dropped by the logger:", footer["dropped"], "(in-app metrics used rows the CSV lacks)")
    if bad:
        print("WARNING: malformed lines skipped:", bad)
    fr = [r for r in rows if r["fresh"] == 1]
    if rows:
        gaps = [b["boot_ms"] - a["boot_ms"] for a, b in zip(fr, fr[1:])]
        print("fresh rows %.0f%%, largest telemetry gap %.0f ms, max frame %.1f ms, frames over 20 ms: %d" % (
            100.0 * len(fr) / len(rows), max(gaps) if gaps else 0, max(r["frame_ms"] for r in rows),
            sum(1 for r in rows if r["frame_ms"] > 20)))
    mine = compute(meta, rows)
    app = None
    if len(sys.argv) > 2:
        with open(sys.argv[2], encoding="utf-8") as fh:
            for r in csv.DictReader(fh):
                if r["run_id"] == meta.get("run_id") and r["participant"] == meta.get("participant"):
                    app = r
        if app is None:
            print("WARNING: run not found in", sys.argv[2])
    print("%-24s %12s %12s  %s" % ("metric", "independent", "app", "result"))
    for k in KEYS:
        a = NAN if app is None or app[k] == "" else float(app[k])
        b = mine[k]
        if app is None:
            res = ""
        elif math.isnan(a) and math.isnan(b):
            res = "ok (both empty)"
        elif math.isnan(a) or math.isnan(b) or abs(a - b) > 0.06 + 0.01 * abs(b):
            res = "MISMATCH"
            ok = False
        else:
            res = "ok"
        print("%-24s %12.4f %12.4f  %s" % (k, b, a, res))
    sys.exit(0 if ok else 1)


if __name__ == "__main__":
    main()
```
