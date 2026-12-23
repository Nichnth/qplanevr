using System;
using System.Collections.Generic;
using UnityEngine;

// Changed for the five training levels (report chapter 3.4): mode grace, landing mode check, help switch.
public enum RunState { Idle, Resetting, Running, Passed, Failed, Aborted }
public enum HowToReason { Start, Step, Stuck, Warning, Result }

public class ScenarioRunner : MonoBehaviour
{
    public FlightView view;
    public SitlReset reset;
    public ScenarioDefinition[] scenarios = new ScenarioDefinition[0];
    public float holdGrace = 0.5f;          // s a hold may be broken without restarting it
    public float pauseVoidSeconds = 2f;     // Phase 5 requirement: a longer pause voids the run
    public float linkGraceSeconds = 3f;     // link may be down this long (e.g. after a short pause)
    public float warnRepeatSeconds = 8f;
    public float modeGraceSeconds = 3f;     // a mode outside the lesson's list is allowed this long (switching passes other slots)

    public RunState State { get; private set; } = RunState.Idle;
    public ScenarioDefinition Active { get; private set; }
    public int ObjectiveIndex { get; private set; } = -1;
    public string Reason { get; private set; } = "";
    public string ReasonCode { get; private set; } = "";
    public string Live { get; private set; } = "";
    public ScenarioObjective CurrentObjective
    {
        get { return Active != null && ObjectiveIndex >= 0 && ObjectiveIndex < Active.objectives.Length ? Active.objectives[ObjectiveIndex] : null; }
    }
    public float RunSeconds
    {
        get { return State == RunState.Running ? (armTime < 0 ? 0f : (float)(MavLinkBridge.Now - armTime)) : lastRunSeconds; }
    }

    // Events for the how-to panel and the visuals. Phase 9 is fed through ScenarioEvents.
    public event Action<RunState> StateChanged;
    public event Action<ScenarioDefinition> ScenarioStarted;
    public event Action<int, ScenarioObjective> ObjectiveStarted;
    public event Action<int, ScenarioObjective, float, bool> ObjectiveCompleted;   // index, step, seconds, skipped
    public event Action<FlightSample> Sample;                                    // every frame while running
    public event Action<string> LimitWarning;
    public event Action<RunState, string> Finished;                              // result, reason
    public event Action<HowToReason, string, string> HowTo;                      // reason, title, text

    double objStart, holdStart = -1, lastTrue = -1, armTime = -1, linkDownSince = -1, nextLive;
    double modeBadSince = -1, bankBadSince = -1;
    bool helpGiven, touchedDown, runStarted, wasFixedWing, anySkipped, paused;
    float touchdownDescent, lastRunSeconds;
    DateTime pauseStartUtc;
    readonly Dictionary<string, double> lastWarn = new Dictionary<string, double>();

    void OnEnable() { if (view != null) view.Touchdown += OnTouchdown; }
    void OnDisable() { if (view != null) view.Touchdown -= OnTouchdown; }

    void OnTouchdown(float d)
    {
        if (State == RunState.Running) { touchedDown = true; touchdownDescent = d; }
    }

    public bool Begin(int index)
    {
        if (State == RunState.Resetting || State == RunState.Running) return false;
        if (reset.Busy) return false;                          // the crash recovery is still bringing the aircraft back
        if (index < 0 || index >= scenarios.Length || scenarios[index] == null) return false;
        Active = scenarios[index];
        ObjectiveIndex = -1; Reason = ""; Live = ""; armTime = -1; linkDownSince = -1; lastWarn.Clear();
        runStarted = false; wasFixedWing = false; anySkipped = false;
        SetState(RunState.Resetting);
        Say(HowToReason.Start, Active.title, "Getting the aircraft ready on the pad. Keep the throttle fully down.\n\n" + Active.briefing);
        StartCoroutine(reset.Run(ok =>
        {
            if (State != RunState.Resetting) return;          // aborted meanwhile
            if (!ok) { Finish(RunState.Failed, "Could not reset the simulator: " + reset.Status, "reset"); return; }
            view.CaptureGround();
            SetState(RunState.Running);
            if (ScenarioStarted != null) ScenarioStarted(Active);
            ScenarioEvents.StartRun(MakeRunInfo());           // Phase 9 contract
            runStarted = true;
            StartObjective(0);
        }));
        return true;
    }

    // A crash seen by the visuals (CrashEffects: obstacle or hard ground contact) ends the run as failed.
    public void FailFromCrash(string cause)
    {
        if (State == RunState.Running) Fail("Crash: " + cause + ".", "crash");
    }

    public void Abort()
    {
        if (State != RunState.Running && State != RunState.Resetting) return;
        StopAllCoroutines();
        reset.Cancel();
        Finish(RunState.Aborted, "Stopped from the menu.", "abort");
    }

    // Fills the Phase 9 RunInfo. Pad = SITL home = logger origin (assumed), so padEN is (0, 0).
    RunInfo MakeRunInfo()
    {
        var r = new RunInfo { scenarioId = Active.id, scenarioName = Active.title, padEN = Vector2.zero,
                              transitionAirspeedMs = view.fwAirspeed, hasTargetEN = false, hasTargetHeading = false };
        r.objectiveKinds = new string[Active.objectives.Length];
        bool haveAlt = false, haveCruise = false;
        float h = view.takeoffHeadingDeg * Mathf.Deg2Rad;
        for (int i = 0; i < Active.objectives.Length; i++)
        {
            ScenarioObjective o = Active.objectives[i];
            r.objectiveKinds[i] = o.scored ? o.logKind : "none";     // Phase 9 skips kinds it does not know
            if (o.kind == ObjectiveKind.HoldBox && !haveAlt) { r.targetAltM = o.center.z; haveAlt = true; }
            if (o.kind == ObjectiveKind.HoldBox && o.logKind == "hover" && !r.hasTargetEN)
            {
                float a = o.center.x, rt = o.center.y;     // along, right to East, North
                r.targetEN = new Vector2(a * Mathf.Sin(h) + rt * Mathf.Cos(h), a * Mathf.Cos(h) - rt * Mathf.Sin(h));
                r.hasTargetEN = true;
            }
            if (o.kind == ObjectiveKind.Heading && !r.hasTargetHeading)
            {
                r.targetHeadingDeg = Mathf.Repeat(view.takeoffHeadingDeg + o.value, 360f);
                r.hasTargetHeading = true;
            }
            if (o.kind == ObjectiveKind.Gate && !haveCruise) { r.cruiseAltM = o.center.z; haveCruise = true; }
        }
        return r;
    }

    // Phase 9 limit bits: 0 bank, 1 min_alt, 2 fence, 3 low_airspeed, 4 hard.
    void SetLimitFlags(FlightSample f)
    {
        ScenarioLimits L = Active.limits;
        bool fw = f.mode == 5;
        if (f.fixedWing) wasFixedWing = true;
        if (!fw) wasFixedWing = false;
        int bits = 0;
        bool air = f.armed && !f.onGround;
        bool autoMode = f.mode == 20 || f.mode == 21;          // QLAND, QRTL: the autopilot flies, no bank limit
        if (air && !autoMode && Mathf.Abs(f.rollDeg) > (fw ? L.maxBankFixedWing : L.maxBankHover)) bits |= 1;
        if (air && fw && f.up < L.minAltFixedWing) bits |= 2;
        if (f.distance > L.maxDistance || f.up > L.maxAltitude) bits |= 4;
        if (air && wasFixedWing && f.airspeed < view.fwAirspeed) bits |= 8;
        ScenarioObjective o = CurrentObjective;
        float hardLimit = o != null && o.kind == ObjectiveKind.Land ? o.tolerance : L.maxTouchdownSpeed;
        if (touchedDown && touchdownDescent > hardLimit) bits |= 16;
        ScenarioEvents.LimitFlags = bits;
    }

    // Testing only. A run with a skipped step is logged as not passed, reason "skipped".
    [ContextMenu("Skip current step (testing only)")]
    public void Skip() { if (State == RunState.Running) { anySkipped = true; CompleteObjective(true); } }

    void Update()
    {
        if (State != RunState.Running || paused) return;
        FlightSample f = view.Current;
        double now = f.t;
        if (!f.linkUp)
        {
            if (linkDownSince < 0) linkDownSince = now;
            if (now - linkDownSince > linkGraceSeconds) Finish(RunState.Aborted, "Link to the simulator lost. This run does not count.", "link");
            return;
        }
        linkDownSince = -1;
        if (Sample != null) Sample(f);
        if (f.armed && armTime < 0) armTime = now;
        SetLimitFlags(f);
        if (CheckLimits(f, now)) return;

        ScenarioObjective o = CurrentObjective;
        string fail;
        bool ok = Evaluate(o, f, out fail);
        if (fail != null) { Finish(RunState.Failed, fail, "landing"); return; }
        if (ok) { if (holdStart < 0) holdStart = now; lastTrue = now; }
        else if (holdStart >= 0 && now - lastTrue > holdGrace) holdStart = -1;

        if (holdStart >= 0 && now - holdStart >= o.holdSeconds) { CompleteObjective(false); return; }
        if (!helpGiven && Active.helpEnabled && o.helpAfterSeconds > 0 && now - objStart > o.helpAfterSeconds)
        {
            helpGiven = true;
            Say(HowToReason.Stuck, "Help: " + o.title, o.howTo + (o.hint.Length > 0 ? "\n\nTip: " + o.hint : ""));
        }
        if (o.timeoutSeconds > 0 && now - objStart > o.timeoutSeconds)
            Finish(RunState.Failed, "Step not completed in time: " + o.title, "timeout");
    }

    bool Evaluate(ScenarioObjective o, FlightSample f, out string fail)
    {
        fail = null;
        bool modeOk = o.modes == null || o.modes.Length == 0 || Array.IndexOf(o.modes, (int)f.mode) >= 0;
        bool airborne = f.armed && !f.onGround;
        Vector3 c = o.center, h = o.halfSize;
        bool inBox = Mathf.Abs(f.along - c.x) <= h.x && Mathf.Abs(f.right - c.y) <= h.y && Mathf.Abs(f.up - c.z) <= h.z;
        float err = o.kind == ObjectiveKind.Heading ? Mathf.DeltaAngle(f.yawDeg, view.takeoffHeadingDeg + o.value) : 0f;
        if (f.t >= nextLive)   // menu text 4 times a second, not every frame (no per-frame garbage)
        {
            nextLive = f.t + 0.25;
            Live = string.Format("along {0:F0} right {1:F0} up {2:F1} {3} {4}{5}", f.along, f.right, f.up,
                                 FlightView.ModeName(f.mode), f.onGround ? "ground" : "air",
                                 o.kind == ObjectiveKind.Heading ? " heading error " + err.ToString("F0") : "");
        }
        switch (o.kind)
        {
            case ObjectiveKind.Arm:
            case ObjectiveKind.Mode:
                return f.armed && modeOk;
            case ObjectiveKind.HoldBox:
            case ObjectiveKind.Gate:
                return airborne && modeOk && inBox;
            case ObjectiveKind.Heading:
                return airborne && modeOk && Mathf.Abs(err) <= o.tolerance;
            case ObjectiveKind.Transition:
                return f.fixedWing;
            case ObjectiveKind.Land:
                if (!touchedDown) return false;
                touchedDown = false;
                float dx = f.along - c.x, dy = f.right - c.y;
                float d = Mathf.Sqrt(dx * dx + dy * dy);
                if (!modeOk) { fail = "Landed in " + FlightView.ModeName(f.mode) + ". This landing must be flown in " + ModeList(o.modes) + "."; return false; }
                if (d > o.value) { fail = string.Format("Landed {0:F1} m from the pad centre (limit {1:F1} m).", d, o.value); return false; }
                if (touchdownDescent > o.tolerance) { fail = string.Format("Touchdown too hard: {0:F1} m/s (limit {1:F1} m/s).", touchdownDescent, o.tolerance); return false; }
                return true;
            case ObjectiveKind.Disarm:
                return !f.armed && f.onGround;
        }
        return false;
    }

    // Returns true if the run failed.
    bool CheckLimits(FlightSample f, double now)
    {
        ScenarioLimits L = Active.limits;
        ScenarioObjective o = CurrentObjective;
        if (touchedDown && touchdownDescent > L.maxTouchdownSpeed)
            return Fail(string.Format("Crash: the aircraft hit the ground at {0:F1} m/s.", touchdownDescent), "crash");
        if (armTime >= 0 && f.onGround && (Mathf.Abs(f.rollDeg) > 60f || Mathf.Abs(f.pitchDeg) > 60f))
            return Fail("Crash: the aircraft tipped over.", "crash");
        if (touchedDown && o.kind != ObjectiveKind.Land && o.kind != ObjectiveKind.Disarm)
            return Fail("Landed before finishing the step: " + o.title, "early_landing");
        if (armTime >= 0 && now - armTime > L.timeLimit)
            return Fail(string.Format("Time limit of {0:F0} s reached.", L.timeLimit), "timeout");
        if (!f.armed) { modeBadSince = -1; bankBadSince = -1; return false; }

        if (Array.IndexOf(L.allowedModes, (int)f.mode) < 0)
        {
            if (modeBadSince < 0) modeBadSince = now;
            if (now - modeBadSince > modeGraceSeconds) return Fail("Mode " + FlightView.ModeName(f.mode) + " is not used in this lesson.", "mode");
        }
        else modeBadSince = -1;

        if (f.onGround) return false;
        bool fw = f.mode == 5;
        if (Over("alt", "fence", f.up, L.maxAltitude, "Height {0:F0} m, limit {1:F0} m. Lower the throttle.")) return true;
        if (Over("dist", "fence", f.distance, L.maxDistance,
                 "Distance from the pad {0:F0} m, limit {1:F0} m. Fly back towards the pad. Lost? SD down, SB middle (QRTL).")) return true;

        float bank = Mathf.Abs(f.rollDeg), bankLimit = fw ? L.maxBankFixedWing : L.maxBankHover;
        if (f.mode == 20 || f.mode == 21) bankBadSince = -1;   // QLAND, QRTL: the autopilot flies, no bank limit
        else if (bank > bankLimit)
        {
            if (bankBadSince < 0) bankBadSince = now;
            if (now - bankBadSince > 1.0) return Fail(string.Format("Bank angle {0:F0} degrees, limit {1:F0}.", bank, bankLimit), "bank");
        }
        else
        {
            bankBadSince = -1;
            if (bank > bankLimit * L.warnFraction && WarnDue("bank"))
                Warn("bank", string.Format("Bank angle {0:F0} degrees, limit {1:F0}. Level the wings.", bank, bankLimit));
        }

        if (fw)
        {
            if (f.up < L.minAltFixedWing) return Fail(string.Format("Too low in fixed-wing flight: {0:F0} m (limit {1:F0} m).", f.up, L.minAltFixedWing), "min_alt");
            if (f.up < L.minAltFixedWing / L.warnFraction && WarnDue("low"))
                Warn("low", string.Format("Height {0:F0} m. In FBWA stay above {1:F0} m: add throttle and raise the nose gently.", f.up, L.minAltFixedWing));
        }
        return false;
    }

    bool Over(string key, string code, float value, float limit, string fmt)
    {
        if (value > limit) return Fail(string.Format(fmt, value, limit), code);
        if (value > limit * Active.limits.warnFraction && WarnDue(key)) Warn(key, string.Format(fmt, value, limit));
        return false;
    }

    // Checked before formatting a warning, so no string is built while the warning is muted.
    bool WarnDue(string key)
    {
        double last;
        return !lastWarn.TryGetValue(key, out last) || MavLinkBridge.Now - last >= warnRepeatSeconds;
    }

    void Warn(string key, string text)
    {
        lastWarn[key] = MavLinkBridge.Now;
        if (LimitWarning != null) LimitWarning(text);
        Say(HowToReason.Warning, "Warning", text);
    }

    static string ModeList(int[] modes)
    {
        var names = new string[modes.Length];
        for (int i = 0; i < modes.Length; i++) names[i] = FlightView.ModeName((uint)modes[i]);
        return string.Join(" or ", names);
    }

    bool Fail(string reason, string code) { Finish(RunState.Failed, reason, code); return true; }

    void StartObjective(int i)
    {
        ObjectiveIndex = i; objStart = MavLinkBridge.Now; holdStart = -1; lastTrue = -1;
        helpGiven = false; touchedDown = false;
        ScenarioObjective o = Active.objectives[i];
        ScenarioEvents.StartObjective(i);                    // Phase 9 contract
        if (ObjectiveStarted != null) ObjectiveStarted(i, o);
        string title = "Step " + (i + 1) + " of " + Active.objectives.Length + ": " + o.title;
        Say(i == 0 ? HowToReason.Start : HowToReason.Step, title, i == 0 ? Active.briefing + "\n\n" + o.howTo : o.howTo);
    }

    void CompleteObjective(bool skipped)
    {
        int i = ObjectiveIndex;
        if (ObjectiveCompleted != null) ObjectiveCompleted(i, Active.objectives[i], (float)(MavLinkBridge.Now - objStart), skipped);
        if (i + 1 < Active.objectives.Length) StartObjective(i + 1);
        else Finish(RunState.Passed, "All steps completed.", "pass");
    }

    // reason: text for the trainee. code: short comma-free end reason for the Phase 9 log.
    void Finish(RunState result, string reason, string code)
    {
        lastRunSeconds = RunSeconds;
        Reason = reason;
        ReasonCode = code;
        SetState(result);
        if (runStarted)
        {
            ScenarioEvents.EndRun(result == RunState.Passed && !anySkipped, anySkipped ? "skipped" : code);
            runStarted = false;
        }
        if (Finished != null) Finished(result, reason);
        string body;
        if (result == RunState.Passed)
            body = string.Format("Passed in {0}:{1:00}. If the motors are still armed, hold the throttle fully down and the rudder fully left until they stop. Your score and the debrief are on the menu board.",
                                 (int)(lastRunSeconds / 60), (int)(lastRunSeconds % 60));
        else if (result == RunState.Failed && code == "crash")
            body = "Not passed. " + reason + "\n\nThe aircraft is put back on the pad by itself (the simulator restarts). Then press Restart level on the menu board.";
        else if (result == RunState.Failed)
            body = "Not passed. " + reason + "\n\nIf the aircraft is still flying: SD down, SB middle (QRTL) and let it land itself, or land it yourself. Then press Restart level on the menu board.";
        else
            body = "Stopped. " + reason;
        Say(HowToReason.Result, Active != null ? Active.title : "Result", body);
    }

    void SetState(RunState s) { State = s; if (StateChanged != null) StateChanged(s); }
    void Say(HowToReason r, string title, string text) { if (HowTo != null) HowTo(r, title, text); }

    // Wall clock, because the Stopwatch may not advance while the headset sleeps.
    void OnApplicationPause(bool p)
    {
        if (p) { paused = true; pauseStartUtc = DateTime.UtcNow; return; }
        paused = false;
        double off = (DateTime.UtcNow - pauseStartUtc).TotalSeconds;
        if (State == RunState.Running && off > pauseVoidSeconds)
            Finish(RunState.Aborted, string.Format("The headset was off for {0:F0} s. This run does not count.", off), "pause");
    }
}
