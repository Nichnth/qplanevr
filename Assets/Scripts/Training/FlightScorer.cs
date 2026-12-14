using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEngine;

// Scores one level run from telemetry (report chapter 3.4.5): flight metrics, subscores between a good and a
// bad threshold (Eq. 3.1), a weighted score 0-100 (Eq. 3.2) and the points lost per metric (Eq. 3.3).
// Writes one CSV per attempt (all samples at 10 Hz) plus a score CSV, and keeps an attempt history.
// Metric definitions:
//  TimeToAltitude     liftoff until the height first reaches the take-off box (target minus half height)
//  TakeoffOvershoot   highest point in the take-off step minus the target height (0 if never above)
//  TakeoffDrift       largest horizontal distance from the liftoff point during the take-off step
//  Hover*             scored hover boxes, from the first moment inside the box until the step ends
//  HoverHeadingRms    scored heading steps, from the first moment inside the tolerance until the step ends
//  Transition*        first FBWA selection in flight until the transition is complete
//  CruiseAltitudeRms  fixed-wing flight, against the height of the next gate
//  Touchdown*         the scored landing step's touchdown
//  StickSmoothness    roll + pitch + yaw stick travel per second of flight, in full deflections (centre to end = 1)
//  LimitViolations    flight-limit warnings (80 %) plus breaches of a limit, during scored steps
public class FlightScorer : MonoBehaviour
{
    public ScenarioRunner runner;
    public FlightView view;
    public VirtualRadio radio;            // Touch controllers
    public RcInput rcInput;               // the RadioMaster (stage 11); used when its component is enabled
    public float sampleHz = 10f;

    public ScoreResult Last { get; private set; }
    public event Action<ScoreResult> Scored;

    public static string Folder { get { return Path.Combine(Application.persistentDataPath, "runs"); } }

    ScenarioDefinition def;
    int idx = -1, takeoffIdx = -1, prevFlags;
    bool inBoxSeen, headingSeen;
    double lastT = -1, nextSample, startT;
    // take-off
    bool liftoffSeen, reached; double liftoffT; Vector2 liftoffPos; float timeToAlt, maxUpTakeoff = float.MinValue, takeoffDrift;
    // hover
    double sumAlt2, sumPos2, sumHdg2; int nHover, nHdg; float maxDrift;
    // transition
    bool transStarted, transDone; double transT0; float transAlt0, transMin, transLoss, transDur;
    // cruise
    double sumCruise2; int nCruise;
    // landing
    bool touchdownSeen; float tdDist, tdDescent;
    // sticks
    bool haveStick; float lastRoll, lastPitch, lastYaw; double stickTravel, airTime;
    int violations;
    readonly List<PathPoint> path = new List<PathPoint>();
    readonly StringBuilder csv = new StringBuilder();

    void OnEnable()
    {
        if (runner == null) return;
        runner.ScenarioStarted += OnStart;
        runner.StateChanged += OnState;
        runner.ObjectiveStarted += OnStep;
        runner.Sample += OnSample;
        runner.LimitWarning += OnWarning;
        runner.Finished += OnFinished;
        if (view != null) { view.Touchdown += OnTouchdown; view.Liftoff += OnLiftoff; }
    }

    void OnDisable()
    {
        if (runner == null) return;
        runner.ScenarioStarted -= OnStart;
        runner.StateChanged -= OnState;
        runner.ObjectiveStarted -= OnStep;
        runner.Sample -= OnSample;
        runner.LimitWarning -= OnWarning;
        runner.Finished -= OnFinished;
        if (view != null) { view.Touchdown -= OnTouchdown; view.Liftoff -= OnLiftoff; }
    }

    void OnStart(ScenarioDefinition s)
    {
        def = s; idx = -1; takeoffIdx = -1; prevFlags = 0; lastT = -1; nextSample = 0; startT = MavLinkBridge.Now;
        liftoffSeen = reached = false; timeToAlt = 0; maxUpTakeoff = float.MinValue; takeoffDrift = 0;
        sumAlt2 = sumPos2 = sumHdg2 = 0; nHover = nHdg = 0; maxDrift = 0;
        transStarted = transDone = false; transLoss = transDur = 0;
        sumCruise2 = 0; nCruise = 0;
        touchdownSeen = false; tdDist = tdDescent = 0;
        haveStick = false; stickTravel = 0; airTime = 0; violations = 0;
        path.Clear();
        csv.Length = 0;
        csv.Append("t,step,mode,armed,on_ground,fixed_wing,east,north,up,along,right,roll,pitch,yaw,airspeed,groundspeed,climb,")
           .Append("stick_roll,stick_pitch,stick_throttle,stick_yaw,limit_flags\n");
        for (int i = 0; i < s.objectives.Length; i++)
        {
            ScenarioObjective o = s.objectives[i];
            if (o.scored && o.kind == ObjectiveKind.HoldBox && o.logKind == "takeoff") { takeoffIdx = i; break; }
        }
    }

    // A new attempt is being prepared: forget the last one, so a stop during the reset shows no old path.
    void OnState(RunState s) { if (s == RunState.Resetting) { def = null; path.Clear(); } }

    void OnStep(int i, ScenarioObjective o) { idx = i; inBoxSeen = false; headingSeen = false; }

    bool IsScoredStep { get { ScenarioObjective o = runner.CurrentObjective; return o != null && o.scored; } }

    void OnWarning(string text) { if (IsScoredStep) violations++; }

    void OnLiftoff()
    {
        if (liftoffSeen || runner.State != RunState.Running) return;
        FlightSample f = view.Current;
        liftoffSeen = true; liftoffT = f.t; liftoffPos = new Vector2(f.along, f.right);
    }

    void OnTouchdown(float descent)
    {
        ScenarioObjective o = runner.CurrentObjective;
        if (runner.State != RunState.Running || o == null || o.kind != ObjectiveKind.Land || !o.scored || touchdownSeen) return;
        FlightSample f = view.Current;
        float dx = f.along - o.center.x, dy = f.right - o.center.y;
        tdDist = Mathf.Sqrt(dx * dx + dy * dy);
        tdDescent = descent;
        touchdownSeen = true;
    }

    float Stick(int ch)
    {
        ushort p = rcInput != null && rcInput.isActiveAndEnabled && rcInput.Connected ? rcInput.Pwm(ch) : radio != null ? radio.Pwm(ch) : (ushort)1500;
        if (p == 0 || p == 65535) p = 1500;
        return Mathf.Clamp((p - 1500) / 500f, -1f, 1f);
    }

    void OnSample(FlightSample f)
    {
        ScenarioObjective o = runner.CurrentObjective;
        if (o == null) return;
        double dt = lastT < 0 ? 0 : f.t - lastT;
        lastT = f.t;
        bool scored = o.scored;
        bool air = f.armed && !f.onGround;

        // Sticks
        float sr = Stick(0), sp = Stick(1), st = Stick(2), sy = Stick(3);
        if (haveStick && air && scored && dt > 0 && dt < 0.5)
        {
            stickTravel += Mathf.Abs(sr - lastRoll) + Mathf.Abs(sp - lastPitch) + Mathf.Abs(sy - lastYaw);
            airTime += dt;
        }
        lastRoll = sr; lastPitch = sp; lastYaw = sy; haveStick = true;

        // Limit breaches (rising edges of the runner's limit bits)
        int flags = ScenarioEvents.LimitFlags;
        if (scored && (flags & ~prevFlags) != 0) violations++;
        prevFlags = flags;

        Vector3 c = o.center, h = o.halfSize;
        // Take-off
        if (idx == takeoffIdx && takeoffIdx >= 0)
        {
            if (f.up > maxUpTakeoff) maxUpTakeoff = f.up;
            if (liftoffSeen)
            {
                float d = Vector2.Distance(new Vector2(f.along, f.right), liftoffPos);
                if (d > takeoffDrift) takeoffDrift = d;
                if (!reached && f.up >= c.z - h.z) { reached = true; timeToAlt = (float)(f.t - liftoffT); }
            }
        }
        // Hover boxes
        if (scored && o.kind == ObjectiveKind.HoldBox && o.logKind == "hover" && air)
        {
            float ea = f.along - c.x, er = f.right - c.y, eu = f.up - c.z;
            if (!inBoxSeen && Mathf.Abs(ea) <= h.x && Mathf.Abs(er) <= h.y && Mathf.Abs(eu) <= h.z) inBoxSeen = true;
            if (inBoxSeen)
            {
                float pe = Mathf.Sqrt(ea * ea + er * er);
                sumAlt2 += eu * eu; sumPos2 += pe * pe; nHover++;
                if (pe > maxDrift) maxDrift = pe;
            }
        }
        // Heading steps
        if (scored && o.kind == ObjectiveKind.Heading && air)
        {
            float err = Mathf.DeltaAngle(f.yawDeg, view.takeoffHeadingDeg + o.value);
            if (!headingSeen && Mathf.Abs(err) <= o.tolerance) headingSeen = true;
            if (headingSeen) { sumHdg2 += err * err; nHdg++; }
        }
        // Transition
        if (scored && !transDone)
        {
            if (!transStarted && air && f.mode == 5) { transStarted = true; transT0 = f.t; transAlt0 = f.up; transMin = f.up; }
            else if (transStarted && f.mode != 5) transStarted = false;          // abandoned, start again next time
            if (transStarted)
            {
                if (f.up < transMin) transMin = f.up;
                if (f.fixedWing)
                {
                    transDone = true;
                    transDur = (float)(f.t - transT0);
                    transLoss = Mathf.Max(0f, transAlt0 - transMin);
                }
            }
        }
        // Cruise
        if (scored && f.fixedWing && f.mode == 5)
        {
            float e = f.up - CruiseTarget();
            sumCruise2 += e * e; nCruise++;
        }

        // Path and CSV at sampleHz
        if (f.t >= nextSample)
        {
            nextSample = f.t + 1.0 / Mathf.Max(1f, sampleHz);
            float t = (float)(f.t - startT);
            path.Add(new PathPoint { t = t, east = f.east, north = f.north, up = f.up, airspeed = f.airspeed, mode = f.mode, armed = f.armed, step = idx });
            CultureInfo ci = CultureInfo.InvariantCulture;
            csv.Append(t.ToString("F2", ci)).Append(',').Append(idx + 1).Append(',').Append(FlightView.ModeName(f.mode)).Append(',')
               .Append(f.armed ? 1 : 0).Append(',').Append(f.onGround ? 1 : 0).Append(',').Append(f.fixedWing ? 1 : 0).Append(',')
               .Append(f.east.ToString("F2", ci)).Append(',').Append(f.north.ToString("F2", ci)).Append(',').Append(f.up.ToString("F2", ci)).Append(',')
               .Append(f.along.ToString("F2", ci)).Append(',').Append(f.right.ToString("F2", ci)).Append(',')
               .Append(f.rollDeg.ToString("F1", ci)).Append(',').Append(f.pitchDeg.ToString("F1", ci)).Append(',').Append(f.yawDeg.ToString("F1", ci)).Append(',')
               .Append(f.airspeed.ToString("F2", ci)).Append(',').Append(f.groundspeed.ToString("F2", ci)).Append(',').Append(f.climb.ToString("F2", ci)).Append(',')
               .Append(sr.ToString("F3", ci)).Append(',').Append(sp.ToString("F3", ci)).Append(',').Append(st.ToString("F3", ci)).Append(',').Append(sy.ToString("F3", ci)).Append(',')
               .Append(flags).Append('\n');
        }
    }

    float CruiseTarget()
    {
        ScenarioObjective[] obs = def.objectives;
        for (int i = Mathf.Max(0, idx); i < obs.Length; i++) if (obs[i].kind == ObjectiveKind.Gate) return obs[i].center.z;
        for (int i = Mathf.Min(idx, obs.Length - 1); i >= 0; i--) if (obs[i].kind == ObjectiveKind.Gate) return obs[i].center.z;
        return 40f;
    }

    bool Value(ScoreMetric m, out float v)
    {
        v = 0f;
        switch (m)
        {
            case ScoreMetric.TimeToAltitude: v = timeToAlt; return reached;
            case ScoreMetric.TakeoffOvershoot:
                v = takeoffIdx >= 0 ? Mathf.Max(0f, maxUpTakeoff - def.objectives[takeoffIdx].center.z) : 0f; return reached;
            case ScoreMetric.TakeoffDrift: v = takeoffDrift; return liftoffSeen && takeoffIdx >= 0;
            case ScoreMetric.HoverAltitudeRms: v = Rms(sumAlt2, nHover); return nHover > 0;
            case ScoreMetric.HoverPositionRms: v = Rms(sumPos2, nHover); return nHover > 0;
            case ScoreMetric.HoverMaxDrift: v = maxDrift; return nHover > 0;
            case ScoreMetric.HoverHeadingRms: v = Rms(sumHdg2, nHdg); return nHdg > 0;
            case ScoreMetric.TransitionAltitudeLoss: v = transLoss; return transDone;
            case ScoreMetric.TransitionDuration: v = transDur; return transDone;
            case ScoreMetric.CruiseAltitudeRms: v = Rms(sumCruise2, nCruise); return nCruise > 0;
            case ScoreMetric.TouchdownDistance: v = tdDist; return touchdownSeen;
            case ScoreMetric.TouchdownDescent: v = tdDescent; return touchdownSeen;
            case ScoreMetric.StickSmoothness: v = airTime > 1.0 ? (float)(stickTravel / airTime) : 0f; return airTime > 1.0;
            case ScoreMetric.LimitViolations: v = violations; return true;
        }
        return false;
    }

    static float Rms(double sum2, int n) { return n > 0 ? (float)Math.Sqrt(sum2 / n) : 0f; }

    void OnFinished(RunState state, string reason)
    {
        if (def == null) return;
        var r = new ScoreResult
        {
            level = def.level, scenarioId = def.id, title = def.title, state = state, reason = reason,
            seconds = runner.RunSeconds, when = DateTime.Now.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture),
            path = new List<PathPoint>(path)
        };
        r.counts = state == RunState.Passed || state == RunState.Failed;
        if (r.counts)
        {
            float wsum = 0f, acc = 0f;
            foreach (ScoreItem it in def.rubric) wsum += it.weight;
            foreach (ScoreItem it in def.rubric)
            {
                float v; bool ok = Value(it.metric, out v);
                float span = it.bad - it.good;
                float sub = !ok ? 0f : Mathf.Abs(span) < 1e-6f ? (v <= it.good ? 1f : 0f) : Mathf.Clamp01((it.bad - v) / span);
                var line = new ScoreLine { metric = it.metric, value = v, valid = ok, good = it.good, bad = it.bad, weight = it.weight, sub = sub };
                line.lost = wsum > 0f ? 100f * it.weight * (1f - sub) / wsum : 0f;
                acc += it.weight * sub;
                r.lines.Add(line);
            }
            r.score = wsum > 0f ? 100f * acc / wsum : 0f;
            Save(r);
        }
        Last = r;
        if (Scored != null) Scored(r);
    }

    void Save(ScoreResult r)
    {
        try
        {
            Directory.CreateDirectory(Folder);
            string stamp = DateTime.Now.ToString("yyyyMMdd_HHmmss", CultureInfo.InvariantCulture);
            string baseName = "L" + r.level + "_" + stamp;
            r.csvPath = Path.Combine(Folder, baseName + ".csv");
            File.WriteAllText(r.csvPath, csv.ToString());
            CultureInfo ci = CultureInfo.InvariantCulture;
            var s = new StringBuilder();
            s.Append("level,result,reason,seconds,score\n")
             .Append(r.level).Append(',').Append(r.state).Append(',').Append(r.reason.Replace(',', ';').Replace('\n', ' ')).Append(',')
             .Append(r.seconds.ToString("F1", ci)).Append(',').Append(r.score.ToString("F1", ci)).Append("\n\n");
            s.Append("metric,value,valid,good,bad,weight,subscore,points_lost\n");
            foreach (ScoreLine l in r.lines)
                s.Append(l.metric).Append(',').Append(l.value.ToString("F3", ci)).Append(',').Append(l.valid ? 1 : 0).Append(',')
                 .Append(l.good.ToString(ci)).Append(',').Append(l.bad.ToString(ci)).Append(',').Append(l.weight.ToString(ci)).Append(',')
                 .Append(l.sub.ToString("F3", ci)).Append(',').Append(l.lost.ToString("F2", ci)).Append('\n');
            File.WriteAllText(Path.Combine(Folder, baseName + "_score.csv"), s.ToString());

            string who = UserTest.Participant;
            try { UserTest.Append(r, who); }
            catch (Exception e) { Debug.LogError("UserTest: flights.csv was not updated (is it open in Excel?): " + e.Message + " Run: " + baseName); }

            AttemptHistory h = LoadHistory();
            h.attempts.Add(new AttemptRecord { when = r.when, level = r.level, passed = r.state == RunState.Passed, score = r.score, seconds = r.seconds, reason = r.reason, participant = who });
            File.WriteAllText(Path.Combine(Folder, "history.json"), JsonUtility.ToJson(h, true));
        }
        catch (Exception e) { Debug.LogWarning("FlightScorer: could not save the run: " + e.Message); }
    }

    public static AttemptHistory LoadHistory()
    {
        try
        {
            string p = Path.Combine(Folder, "history.json");
            if (File.Exists(p)) return JsonUtility.FromJson<AttemptHistory>(File.ReadAllText(p)) ?? new AttemptHistory();
        }
        catch (Exception e) { Debug.LogWarning("FlightScorer: could not read the history: " + e.Message); }
        return new AttemptHistory();
    }

    // The newest attempts of one level by the current participant, newest first.
    public static List<AttemptRecord> Recent(int level, int count)
    {
        var all = LoadHistory().attempts;
        var list = new List<AttemptRecord>();
        string who = UserTest.Participant;
        for (int i = all.Count - 1; i >= 0 && list.Count < count; i--) if (all[i].level == level && (who.Length == 0 || all[i].participant == who)) list.Add(all[i]);
        return list;
    }
}

public struct PathPoint
{
    public float t, east, north, up, airspeed;
    public uint mode;
    public bool armed;
    public int step;
}

public class ScoreLine
{
    public ScoreMetric metric;
    public float value, good, bad, weight, sub, lost;
    public bool valid;
}

public class ScoreResult
{
    public int level;
    public string scenarioId = "", title = "", reason = "", when = "", csvPath = "";
    public RunState state;
    public bool counts;                        // false for runs that were stopped or lost the link
    public float score, seconds;
    public List<ScoreLine> lines = new List<ScoreLine>();
    public List<PathPoint> path = new List<PathPoint>();
}

[Serializable]
public class AttemptRecord
{
    public string when;
    public int level;
    public bool passed;
    public float score, seconds;
    public string reason;
    public string participant = "";            // user-test code (UserTest), empty outside a user test
}

[Serializable]
public class AttemptHistory
{
    public List<AttemptRecord> attempts = new List<AttemptRecord>();
}
