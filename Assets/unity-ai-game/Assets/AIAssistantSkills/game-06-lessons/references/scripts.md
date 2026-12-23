# Code for game-06-lessons
Every file of this stage, complete. Create each one at exactly the path in its heading, with exactly this content. Do not change, merge or reformat the code.

## `Assets/Scripts/Logging/ScenarioEvents.cs`

```csharp
using System;
using UnityEngine;

// Contract between the Phase 8 scenario runner and Phase 9. Phase 8 calls StartRun, StartObjective,
// EndRun and sets LimitFlags every frame while a run is active.
[Serializable]
public class RunInfo
{
    public string scenarioId = "S2";             // S1..S5 (Phase 11 adds T1)
    public string scenarioName = "Hover hold";
    public string[] objectiveKinds = { "hover" }; // one per step: takeoff, hover, transition, cruise, landing
    public float targetAltM = 10f;                // takeoff and hover target height above home, m
    public bool hasTargetEN;
    public Vector2 targetEN;                      // hover target, metres East (x) and North (y) of SITL home
    public bool hasTargetHeading;
    public float targetHeadingDeg;                // 0..360, 0 = North; logged only
    public float cruiseAltM = 40f;
    public Vector2 padEN;                         // landing pad centre, metres East, North of home
    public float transitionAirspeedMs = 18f;      // Phase 8 fwAirspeed
}

public static class ScenarioEvents
{
    public static readonly string[] LimitNames = { "bank", "min_alt", "fence", "low_airspeed", "hard" };
    public static event Action<RunInfo> RunStarted;
    public static event Action<int> ObjectiveStarted;
    public static event Action<bool, string> RunEnded;
    public static int ObjectiveIndex { get; private set; } = -1;
    public static int LimitFlags;                 // bit i set while limit i is violated

    public static void StartRun(RunInfo r) { ObjectiveIndex = -1; LimitFlags = 0; RunStarted?.Invoke(r); }
    public static void StartObjective(int i) { ObjectiveIndex = i; ObjectiveStarted?.Invoke(i); }
    public static void EndRun(bool passed, string reason)
    {
        RunEnded?.Invoke(passed, reason);
        ObjectiveIndex = -1; LimitFlags = 0;
    }
}
```

## `Assets/Scripts/Training/FlightView.cs`

```csharp
using System;
using System.Collections.Generic;
using UnityEngine;

// One frame of derived flight state. Positions in metres from the pad.
// along = take-off heading direction, right = 90 degrees clockwise from it, up = above the pad.
public struct FlightSample
{
    public double t;                       // MavLinkBridge.Now
    public bool linkUp, armed, posValid, hasExtState, onGround, fixedWing;
    public uint mode;
    public byte systemStatus, vtolState, landedState;
    public float along, right, up, east, north, distance;
    public float airspeed, groundspeed, climb;
    public float rollDeg, pitchDeg, yawDeg;  // yaw 0..360, 0 = north
}

public class FlightView : MonoBehaviour
{
    public MavLinkBridge bridge;
    [Header("Pad = SITL start location (-L), step 8.2.1")]
    public double padLat = -35.363261;
    public double padLon = 149.165230;
    public float takeoffHeadingDeg = 353f;
    [Header("Heuristics, step 8.2.1")]
    public float fwAirspeed = 18f;          // max(AIRSPEED_MIN, Q_ASSIST_SPEED)
    public float transitionSeconds = 5f;    // Q_TRANSITION_MS / 1000
    public float groundHeight = 0.5f;       // m above the pad that still counts as on the ground

    public FlightSample Current { get; private set; }
    public float LastTouchdownDescent { get; private set; }
    public event Action<float> Touchdown;   // descent speed (m/s) just before ground contact
    public event Action Liftoff;
    public event Action<string> StatusText;

    double mPerDegLat, mPerDegLon;
    float up0;
    bool onGround = true, transitionText;
    double rawGroundSince = -1, fwSince = -1;
    float pendingDescent;
    readonly Queue<KeyValuePair<double, float>> descent = new Queue<KeyValuePair<double, float>>();
    readonly List<string> texts = new List<string>();

    void Awake()
    {
        const double a = 6378137.0, e2 = 0.00669437999014;      // WGS84, as in Phase 4
        double lat = padLat * Math.PI / 180.0;
        double s = Math.Sin(lat), w = 1.0 - e2 * s * s;
        mPerDegLat = a * (1.0 - e2) / (w * Math.Sqrt(w)) * Math.PI / 180.0;
        mPerDegLon = a / Math.Sqrt(w) * Math.Cos(lat) * Math.PI / 180.0;
    }

    // Call while the aircraft sits disarmed on the pad. Removes the small height SITL reports at rest.
    public void CaptureGround()
    {
        MavState s = bridge.GetState();
        if (s.hasPosition) up0 = s.position.relAltMm * 0.001f;
        onGround = true; rawGroundSince = -1; fwSince = -1; transitionText = false; descent.Clear();
    }

    public static string ModeName(uint m)
    {
        switch (m)
        {
            case 5: return "FBWA";
            case 11: return "RTL";
            case 15: return "GUIDED";
            case 17: return "QSTABILIZE";
            case 18: return "QHOVER";
            case 19: return "QLOITER";
            case 20: return "QLAND";
            case 21: return "QRTL";
            default: return "MODE " + m;
        }
    }

    float MaxDescent()
    {
        float m = 0f;
        foreach (var kv in descent) if (kv.Value > m) m = kv.Value;
        return m;
    }

    void Update()
    {
        if (bridge == null) return;
        MavState s = bridge.GetState();
        double now = MavLinkBridge.Now;
        if (!(s.hasHeartbeat && now - s.lastHeartbeatTime < 3.0))
        {
            // Link down (or the bridge restarted after a pause): freeze the last state, so a missing
            // heartbeat never looks like a disarm or a touchdown.
            FlightSample last = Current; last.t = now; last.linkUp = false; Current = last;
            return;
        }
        var f = new FlightSample { t = now, linkUp = true };
        f.armed = s.Armed;
        f.mode = s.customMode;
        f.systemStatus = s.systemStatus;
        f.hasExtState = s.hasExtState && now - s.lastExtTime < 2.0;   // stale values are ignored
        f.vtolState = s.vtolState;
        f.landedState = s.landedState;
        f.posValid = s.hasPosition && s.position.latE7 != 0 && now - s.position.recvTime < 1.0;
        if (s.hasPosition)
        {
            f.north = (float)((s.position.latE7 * 1e-7 - padLat) * mPerDegLat);
            f.east = (float)((s.position.lonE7 * 1e-7 - padLon) * mPerDegLon);
            f.up = s.position.relAltMm * 0.001f - up0;
        }
        float h = takeoffHeadingDeg * Mathf.Deg2Rad;
        f.along = f.east * Mathf.Sin(h) + f.north * Mathf.Cos(h);
        f.right = f.east * Mathf.Cos(h) - f.north * Mathf.Sin(h);
        f.distance = Mathf.Sqrt(f.east * f.east + f.north * f.north);
        f.airspeed = s.airspeed; f.groundspeed = s.groundspeed; f.climb = s.climb;
        f.rollDeg = s.attitude.roll * Mathf.Rad2Deg;
        f.pitchDeg = s.attitude.pitch * Mathf.Rad2Deg;
        f.yawDeg = Mathf.Repeat(s.attitude.yaw * Mathf.Rad2Deg, 360f);

        texts.Clear();
        bridge.DrainStatusText(texts);
        foreach (string t in texts)
        {
            if (t.StartsWith("Transition done", StringComparison.Ordinal)) transitionText = true;
            if (StatusText != null) StatusText(t);
        }
        if (f.mode != 5) transitionText = false;

        // Descent speeds of the last second, for touchdown speed.
        descent.Enqueue(new KeyValuePair<double, float>(now, -f.climb));
        while (descent.Count > 0 && now - descent.Peek().Key > 1.0) descent.Dequeue();

        // On-ground heuristic. EXTENDED_SYS_STATE ON_GROUND is trusted only near the ground.
        bool still = f.up < groundHeight && Mathf.Abs(f.climb) < 0.3f && f.groundspeed < 1.0f;
        bool raw = still || (f.up < 1.0f && (!f.armed || (f.hasExtState && f.landedState == 1)));
        if (onGround)
        {
            if (f.armed && f.up > groundHeight + 0.5f) { onGround = false; rawGroundSince = -1; if (Liftoff != null) Liftoff(); }
        }
        else if (raw)
        {
            if (rawGroundSince < 0) { rawGroundSince = now; pendingDescent = MaxDescent(); }
            if (now - rawGroundSince >= 1.0)
            {
                onGround = true;
                LastTouchdownDescent = pendingDescent;
                if (Touchdown != null) Touchdown(pendingDescent);
            }
        }
        else rawGroundSince = -1;
        f.onGround = onGround;

        // Transition complete: EXTENDED_SYS_STATE FW, or "Transition done",
        // or (heuristic) FBWA above the transition airspeed for the transition time plus 1 s.
        bool fast = f.armed && f.mode == 5 && f.airspeed >= fwAirspeed;
        if (fast) { if (fwSince < 0) fwSince = now; } else fwSince = -1;
        f.fixedWing = f.armed && f.mode == 5 &&
            ((f.hasExtState && f.vtolState == 4) || transitionText ||
             (fwSince >= 0 && now - fwSince >= transitionSeconds + 1.0));

        Current = f;
    }
}
```

## `Assets/Scripts/Training/SitlReset.cs`

```csharp
using System;
using System.Collections;
using UnityEngine;

// Brings SITL back to "disarmed on the pad": soft reset, else forced disarm + reboot, else wait for a manual restart.
public class SitlReset : MonoBehaviour
{
    public MavLinkBridge bridge;
    public FlightView view;
    public float padRadius = 3f;          // m from the pad centre that counts as "on the pad"
    public int rebootAttempts = 2;        // 0 = never send a reboot, go straight to the manual restart
    public float restartWait = 15f;       // s to see the vehicle clock restart after the reboot command
    public float bootTimeout = 90f;       // s for the rebooted SITL to report a position on the pad
    public float manualTimeout = 600f;    // s to wait for a manual restart of sim_vehicle.py

    public string Status { get; private set; } = "";
    public bool Busy { get; private set; }

    public bool OnPadAndSafe()
    {
        FlightSample f = view.Current;
        return f.linkUp && f.posValid && !f.armed && f.distance < padRadius && f.up < 1.0f && f.groundspeed < 0.5f;
    }

    public void Cancel() { Busy = false; Status = "Cancelled"; }

    public IEnumerator Run(Action<bool> done)
    {
        Busy = true;
        if (OnPadAndSafe()) { Status = "On the pad. No reset needed."; Busy = false; done(true); yield break; }

        for (int i = 0; i < 3 && view.Current.armed; i++)
        {
            Status = "Disarming";
            bridge.SendCommand(MavCodec.CmdComponentArmDisarm, 0f, 21196f);   // 21196 = force, also in flight
            yield return Wait(2f, () => !view.Current.armed);
        }
        if (view.Current.armed)
        {
            Status = "Disarm refused. Hold the throttle fully down and the rudder fully left.";
            yield return Wait(30f, () => !view.Current.armed);
        }

        for (int attempt = 1; attempt <= rebootAttempts && !view.Current.armed; attempt++)
        {
            Status = "Restarting the simulator (attempt " + attempt + ")";
            uint before = bridge.GetState().attitude.timeBootMs;
            bridge.SendCommand(MavCodec.CmdPreflightRebootShutdown, 1f, 0f);
            yield return Wait(restartWait, () => bridge.GetState().attitude.timeBootMs < before);
            if (bridge.GetState().attitude.timeBootMs >= before)
            {
                MavState s = bridge.GetState();
                Status = s.ackCommand == MavCodec.CmdPreflightRebootShutdown
                    ? "Restart refused (result " + s.ackResult + ")" : "No restart seen";
                continue;
            }
            Status = "Waiting for the simulator to be ready on the pad";
            yield return Wait(bootTimeout, OnPadAndSafe);
            if (OnPadAndSafe()) { Status = "Reset done"; Busy = false; done(true); yield break; }
        }

        Status = "Automatic reset failed. On the laptop: stop the simulator with Ctrl+C and start it again. Waiting...";
        yield return Wait(manualTimeout, OnPadAndSafe);
        bool ok = OnPadAndSafe();
        Status = ok ? "Reset done (manual restart)" : "Reset failed";
        Busy = false;
        done(ok);
    }

    static IEnumerator Wait(float seconds, Func<bool> until)
    {
        float end = Time.unscaledTime + seconds;
        while (Time.unscaledTime < end && !until()) yield return null;
    }

    [ContextMenu("Reset now")]
    void ResetNow()
    {
        if (Application.isPlaying && !Busy) StartCoroutine(Run(ok => Debug.Log("Reset " + (ok ? "ok" : "failed") + ": " + Status)));
    }
}
```

## `Assets/Scripts/Training/ScenarioDefinition.cs`

```csharp
using System;
using UnityEngine;

public enum ObjectiveKind { Arm, Mode, HoldBox, Gate, Heading, Transition, Land, Disarm }

[Serializable]
public class ScenarioObjective
{
    public string title = "";
    public ObjectiveKind kind;
    public int[] modes = new int[0];                     // allowed flight modes for this step; empty = any
    public Vector3 center;                               // x = along, y = right, z = up (m from the pad)
    public Vector3 halfSize = new Vector3(5f, 5f, 2f);   // same axes
    public float holdSeconds;                            // how long the condition must hold
    public float value;                                  // Heading: degrees from take-off heading. Land: pad radius (m)
    public float tolerance = 15f;                        // Heading: +/- degrees. Land: max touchdown descent (m/s)
    public bool scored = true;                           // false: logged with kind "none", Phase 9 computes no metric
    public string logKind = "hover";                     // Phase 9 kind: takeoff, hover, transition, cruise, landing, none
    public bool showVisual = true;
    public float helpAfterSeconds = 45f;                 // open the how-to panel if not done by then (0 = never)
    public float timeoutSeconds;                         // fail if not done by then (0 = no timeout)
    [TextArea(2, 6)] public string howTo = "";
    [TextArea(1, 4)] public string hint = "";
}

[Serializable]
public class ScenarioLimits
{
    public float maxAltitude = 30f;          // m above the pad
    public float maxDistance = 60f;          // m horizontal from the pad (app geofence)
    public float maxBankHover = 35f;         // degrees, any mode except FBWA
    public float maxBankFixedWing = 55f;     // degrees, FBWA
    public float minAltFixedWing = 15f;      // m, in FBWA
    public float maxTouchdownSpeed = 3f;     // m/s; above this a ground contact is a crash
    public float timeLimit = 300f;           // s from arming
    public int[] allowedModes = { 17, 18, 19, 20, 21 };
    public float warnFraction = 0.8f;        // warn at this fraction of a limit
}

[CreateAssetMenu(menuName = "Training/Scenario", fileName = "Scenario")]
public class ScenarioDefinition : ScriptableObject
{
    public string id = "S0";
    public string title = "";
    [TextArea(3, 8)] public string briefing = "";
    public ScenarioObjective[] objectives = new ScenarioObjective[0];
    public ScenarioLimits limits = new ScenarioLimits();
}
```

## `Assets/Scripts/Training/ScenarioRunner.cs`

```csharp
using System;
using System.Collections.Generic;
using UnityEngine;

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
        if (air && Mathf.Abs(f.rollDeg) > (fw ? L.maxBankFixedWing : L.maxBankHover)) bits |= 1;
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
        if (!helpGiven && o.helpAfterSeconds > 0 && now - objStart > o.helpAfterSeconds)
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
            if (now - modeBadSince > 1.5) return Fail("Mode " + FlightView.ModeName(f.mode) + " is not used in this lesson.", "mode");
        }
        else modeBadSince = -1;

        if (f.onGround) return false;
        bool fw = f.mode == 5;
        if (Over("alt", "fence", f.up, L.maxAltitude, "Height {0:F0} m, limit {1:F0} m. Lower the throttle.")) return true;
        if (Over("dist", "fence", f.distance, L.maxDistance,
                 "Distance from the pad {0:F0} m, limit {1:F0} m. Fly back towards the pad. Lost? SD down, SB middle (QRTL).")) return true;

        float bank = Mathf.Abs(f.rollDeg), bankLimit = fw ? L.maxBankFixedWing : L.maxBankHover;
        if (bank > bankLimit)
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
            body = string.Format("Passed in {0}:{1:00}. If the motors are still armed, hold the throttle fully down and the rudder fully left until they stop. Then choose the next lesson in the menu.",
                                 (int)(lastRunSeconds / 60), (int)(lastRunSeconds % 60));
        else if (result == RunState.Failed)
            body = "Not passed. " + reason + "\n\nIf the aircraft is still flying: SD down, SB middle (QRTL) and let it land itself, or land it yourself. Then press Restart in the menu.";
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
```

## `Assets/Editor/CreateDefaultScenarios.cs`

```csharp
using UnityEditor;
using UnityEngine;

public static class CreateDefaultScenarios
{
    const int FBWA = 5, QSTABILIZE = 17, QHOVER = 18, QLOITER = 19, QLAND = 20, QRTL = 21;
    static readonly int[] QModes = { QSTABILIZE, QHOVER, QLOITER, QLAND, QRTL };
    static readonly int[] AllModes = { FBWA, QSTABILIZE, QHOVER, QLOITER, QLAND, QRTL };
    const string Folder = "Assets/Scenarios";

    [MenuItem("Tools/Training/Create default scenarios")]
    public static void CreateAll()
    {
        if (!AssetDatabase.IsValidFolder(Folder)) AssetDatabase.CreateFolder("Assets", "Scenarios");
        Save(S1()); Save(S2()); Save(S3()); Save(S4()); Save(S5());
        AssetDatabase.SaveAssets();
        Debug.Log("Scenarios written to " + Folder);
    }

    static void Save(ScenarioDefinition s)
    {
        string path = Folder + "/" + s.id + ".asset";
        if (AssetDatabase.LoadAssetAtPath<ScenarioDefinition>(path) != null)
        {
            Debug.LogWarning(path + " exists and was not changed. Delete it to regenerate.");
            Object.DestroyImmediate(s);          // the unsaved copy is not needed
            return;
        }
        AssetDatabase.CreateAsset(s, path);
    }

    static ScenarioDefinition New(string id, string title, string briefing, ScenarioLimits limits, params ScenarioObjective[] steps)
    {
        var s = ScriptableObject.CreateInstance<ScenarioDefinition>();
        s.id = id; s.title = title; s.briefing = briefing; s.limits = limits; s.objectives = steps;
        return s;
    }

    static ScenarioLimits HoverLimits(float alt, float time)
    {
        return new ScenarioLimits { maxAltitude = alt, maxDistance = 30f, maxBankHover = 30f, timeLimit = time, allowedModes = QModes };
    }

    static ScenarioLimits CircuitLimits(float time)
    {
        return new ScenarioLimits { maxAltitude = 80f, maxDistance = 300f, maxBankHover = 35f, maxBankFixedWing = 50f,
                                    minAltFixedWing = 15f, timeLimit = time, allowedModes = AllModes };
    }

    static ScenarioObjective Step(string title, ObjectiveKind kind, float help, float timeout, string howTo, string hint)
    {
        // Default Phase 9 kind per step type; steps below override it where the skill differs.
        string k = kind == ObjectiveKind.Arm ? "takeoff" : kind == ObjectiveKind.Transition ? "transition"
                 : kind == ObjectiveKind.Gate ? "cruise" : kind == ObjectiveKind.Land || kind == ObjectiveKind.Disarm ? "landing" : "hover";
        return new ScenarioObjective { title = title, kind = kind, helpAfterSeconds = help, timeoutSeconds = timeout, howTo = howTo, hint = hint, logKind = k };
    }

    static ScenarioObjective Box(string title, Vector3 c, Vector3 half, float hold, int[] modes, string howTo, string hint)
    {
        var o = Step(title, ObjectiveKind.HoldBox, 45f, 180f, howTo, hint);
        o.center = c; o.halfSize = half; o.holdSeconds = hold; o.modes = modes;
        return o;
    }

    static ScenarioObjective Arm(int mode, string switches)
    {
        var o = Step("Arm the motors", ObjectiveKind.Arm, 30f, 0f,
            "Select " + FlightView.ModeName((uint)mode) + ": " + switches + ". The mode name shows on the banner below the panel. " +
            "Pull the throttle stick fully down and hold the rudder fully right for 2 seconds. The lift motors start to spin slowly.",
            "Nothing happens? Read the message line on the banner. Usual causes: the throttle is not fully down, the mode is wrong, " +
            "or the simulator is still starting (wait 30 seconds). Then centre the rudder and hold it right again.");
        o.modes = new[] { mode };
        o.showVisual = false;
        return o;
    }

    static ScenarioObjective ModeStep(string title, int mode, string howTo, string hint)
    {
        var o = Step(title, ObjectiveKind.Mode, 20f, 90f, howTo, hint);
        o.modes = new[] { mode }; o.holdSeconds = 1f; o.showVisual = false;
        o.logKind = mode == FBWA ? "transition" : "landing";      // FBWA starts a transition; QLAND and QRTL end the flight
        return o;
    }

    static ScenarioObjective Land(float radius, float maxDescent, string howTo, string hint)
    {
        var o = Step("Land on the pad", ObjectiveKind.Land, 60f, 180f, howTo, hint);
        o.value = radius; o.tolerance = maxDescent;
        return o;
    }

    static ScenarioObjective Disarm()
    {
        var o = Step("Disarm", ObjectiveKind.Disarm, 20f, 120f,
            "Hold the throttle fully down and the rudder fully left until the motors stop. Well done.",
            "If the motors have already stopped by themselves, there is nothing more to do.");
        o.showVisual = false;
        return o;
    }

    static ScenarioObjective Gate(string title, Vector3 c, Vector3 half, string howTo, string hint)
    {
        var o = Step(title, ObjectiveKind.Gate, 40f, 120f, howTo, hint);
        o.center = c; o.halfSize = half; o.modes = new[] { FBWA };
        return o;
    }

    static ScenarioObjective Transition()
    {
        var o = Step("Fixed-wing flight", ObjectiveKind.Transition, 15f, 60f,
            "The wing now carries the aircraft and the lift motors stop helping once it is fast enough. " +
            "Keep the wings level and the throttle at about three quarters. This step completes by itself.",
            "Still not complete? The aircraft is too slow. Add throttle and keep the nose level; do not climb steeply.");
        o.modes = new[] { FBWA }; o.showVisual = false;
        o.logKind = "none";   // Phase 9 measures the transition from the "Select FBWA" step, which starts at the mode change
        return o;
    }

    const string LandText =
        "Lower the throttle a little below the middle. The aircraft descends slowly. Keep it over the pad with small " +
        "right-stick corrections. When it touches down, pull the throttle fully down.";
    const string LandHint =
        "Coming down too fast? Move the throttle back towards the middle. The ring on the pad shows the landing area.";

    static ScenarioObjective Climb30()
    {
        return Takeoff(Box("Climb to 30 m", new Vector3(0, 0, 30), new Vector3(10, 10, 5), 3f, new[] { QLOITER, QHOVER },
            "Push the throttle above the middle and climb straight up into the yellow box at 30 m. " +
            "Centre the throttle to stop climbing. Hold for 3 seconds.",
            "Climbing is slow? Push the throttle further up. The aircraft holds its position while the right stick is centred."));
    }

    static ScenarioObjective Takeoff(ScenarioObjective o) { o.logKind = "takeoff"; return o; }

    static ScenarioObjective Fbwa()
    {
        return ModeStep("Select FBWA", FBWA,
            "Select FBWA: SD up, SB down. Straight away push the throttle to about three quarters. The pusher starts and " +
            "the aircraft speeds up. Keep the wings level with the right stick. Do not pull back on the stick; let the speed build.",
            "If the aircraft sinks, add throttle. If you selected FBWA by mistake, go back to QLOITER with SB up.");
    }

    static ScenarioObjective GateA()
    {
        return Gate("Fly through Gate A", new Vector3(200, 0, 40), new Vector3(15, 25, 15),
            "Keep the wings level and fly straight through the yellow Gate A, 200 m ahead, at about 40 m. " +
            "Use a little back stick to climb gently.",
            "Missed it? Turn around with a gentle bank and fly through it from either side.");
    }

    static ScenarioObjective ApproachGate()
    {
        return Gate("Approach gate", new Vector3(140, 0, 35), new Vector3(15, 60, 15),
            "Turn around and fly back towards the pad. Line up with the runway and fly through the wide yellow approach gate, " +
            "about 140 m from the pad, at about 35 m. Bank gently in the turn, then level the wings.",
            "This gate needs FBWA. If you already switched to a hover mode, select FBWA again (SB down), fly away and come back. " +
            "When the aircraft flies towards you, its left and right are reversed from your point of view.");
    }

    static ScenarioObjective BackTransition()
    {
        var o = Box("Back-transition", new Vector3(90, 0, 30), new Vector3(60, 70, 25), 0.5f, new[] { QLOITER, QHOVER },
            "Inside the yellow zone, select QLOITER: SB up (SD stays up). The lift motors start, the pusher stops, and the aircraft " +
            "slows down and stops by itself. Put the throttle in the middle and keep the wings level.",
            "Switched too late and the aircraft has passed the pad? Fly it back into the yellow zone in QLOITER.");
        o.helpAfterSeconds = 30f; o.timeoutSeconds = 120f; o.logKind = "landing";
        return o;
    }

    static ScenarioObjective OverPad()
    {
        var o = Box("Over the pad", new Vector3(0, 0, 12), new Vector3(5, 5, 8), 3f, new[] { QLOITER, QHOVER },
            "Steer the aircraft over the pad with the right stick and hold it there for 3 seconds, between 4 and 20 m high. " +
            "In QLOITER it stops when you centre the stick.",
            "Point the right stick towards the pad as seen from the aircraft's nose. Small inputs, then centre and wait.");
        o.helpAfterSeconds = 60f; o.logKind = "landing";
        return o;
    }

    static ScenarioDefinition S1()
    {
        var climb = Box("Climb to 10 m", new Vector3(0, 0, 10), new Vector3(5, 5, 2), 5f, new[] { QLOITER, QHOVER },
            "Push the throttle stick slowly above the middle. The aircraft lifts off and climbs. When it is inside the yellow box " +
            "at 10 m, bring the throttle back to the middle. Keep it inside the box for 5 seconds.",
            "Middle throttle holds the height in QLOITER. Centre the right stick and the aircraft stops drifting.");
        var qland = ModeStep("Select QLAND", QLAND,
            "Select QLAND: SD down, SB up. The aircraft starts to descend by itself. Leave the sticks centred.",
            "SD down selects the recovery modes. The banner shows QLAND when the switches are right.");
        var land = Land(8f, 2.0f, "Let the aircraft land by itself. Use the right stick only if it drifts away from the pad.",
                        "QLAND slows down for the last few metres. Be patient.");
        return New("S1", "1. VTOL take-off",
            "Lesson 1: VTOL take-off. You lift the aircraft straight up off the pad, hold it inside a box at 10 m, then let it land " +
            "by itself. You fly in QLOITER: the aircraft holds its position and height when the sticks are centred. Keep your eyes " +
            "on the aircraft; this panel closes by itself once you are flying. Press B on the right controller, or the how-to button " +
            "SE on the radio, to open or close it.",
            HoverLimits(25f, 240f),
            Arm(QLOITER, "SD up, SB up"), Takeoff(climb), qland, land, Disarm());
    }

    static ScenarioDefinition S2()
    {
        var q = new[] { QHOVER };
        var hover = Box("Hover in the box", new Vector3(0, 0, 6), new Vector3(3, 3, 1.5f), 10f, q,
            "Raise the throttle above the middle. When the aircraft reaches the yellow box at 6 m, bring the throttle back to the " +
            "middle. QHOVER does not hold position: watch for drift and correct it early with small right-stick inputs. " +
            "Stay in the box for 10 seconds.",
            "Correct drift before it builds up. Short, small stick inputs, then centre.");
        var right = Box("Slide right", new Vector3(0, 10, 6), new Vector3(3, 3, 1.5f), 5f, q,
            "Slide the aircraft 10 m to the right: hold a little right stick until it moves, then centre the stick and stop it " +
            "inside the yellow box with a little left stick. Hold for 5 seconds.",
            "The nose points away from you, so the aircraft's right is your right.");
        var back = Box("Slide back", new Vector3(0, 0, 6), new Vector3(3, 3, 1.5f), 5f, q,
            "Slide back to the left into the yellow box above the pad and hold for 5 seconds.",
            "Start stopping early: the aircraft keeps moving after you centre the stick.");
        var turnLeft = Step("Turn left 90 degrees", ObjectiveKind.Heading, 40f, 150f,
            "Turn the nose to the left with the left stick (yaw) until it points at the yellow pole on your left. Hold it there " +
            "for 3 seconds. Keep the height with the throttle in the middle.",
            "With the nose pointing left, the aircraft's right is now towards you. Small inputs.");
        turnLeft.value = -90f; turnLeft.tolerance = 15f; turnLeft.holdSeconds = 3f; turnLeft.modes = q;
        var turnBack = Step("Turn back", ObjectiveKind.Heading, 40f, 150f,
            "Turn the nose back to the right until it points away from you, at the yellow pole beyond the pad. Hold for 3 seconds.",
            "Yaw right with the left stick. Stop the turn a little early; it keeps turning briefly.");
        turnBack.value = 0f; turnBack.tolerance = 15f; turnBack.holdSeconds = 3f; turnBack.modes = q;
        var low = Box("Over the pad, low", new Vector3(0, 0, 3), new Vector3(2, 2, 1.5f), 3f, q,
            "Bring the aircraft over the pad at about 3 m: lower the throttle a little to descend, then centre it. " +
            "Hold for 3 seconds inside the yellow box.",
            "Near the ground, make only small corrections.");
        return New("S2", "2. Hover and hover manoeuvres",
            "Lesson 2: hover. You fly in QHOVER. It keeps the aircraft level and holds the height with the throttle in the middle, " +
            "but it does not hold the position: the aircraft drifts and you correct the drift with the right stick. You will hold " +
            "a hover, slide sideways, turn, and land on the pad.",
            HoverLimits(15f, 420f),
            Arm(QHOVER, "SD up, SB middle"), hover, right, back, turnLeft, turnBack, low,
            Land(2.5f, 1.5f, LandText, LandHint), Disarm());
    }

    static ScenarioDefinition S3()
    {
        var face = Step("Face along the runway", ObjectiveKind.Heading, 30f, 120f,
            "Check that the nose points away from you, along the runway, at the yellow pole. If not, turn with the left stick. " +
            "Hold for 2 seconds.",
            "Yaw with the left stick. The aircraft holds its position while you turn.");
        face.value = 0f; face.tolerance = 20f; face.holdSeconds = 2f;
        var gateB = Gate("Fly through Gate B", new Vector3(100, 120, 40), new Vector3(15, 30, 15),
            "Turn right: a little right stick to bank, about 30 degrees, and a little back stick to hold the height. " +
            "Level the wings when the aircraft points back towards you. Fly through the yellow Gate B, about 120 m to the right " +
            "of the runway, at about 40 m.",
            "To stop a turn, level the wings with the right stick. When the aircraft flies towards you, its left and right look " +
            "reversed from your point of view.");
        gateB.helpAfterSeconds = 60f; gateB.timeoutSeconds = 180f;
        var qrtl = ModeStep("Select QRTL", QRTL,
            "Select QRTL: SD down, SB middle. The aircraft flies back to the pad, changes to hover flight and lands by itself. " +
            "Watch it all the way down.",
            "QRTL is also the recovery switch: use it whenever you lose sight of the aircraft or its orientation.");
        var autoLand = Land(15f, 2.5f, "Watch the aircraft. It slows down, hovers over the pad and descends by itself. Leave the sticks centred.",
                            "This can take a minute. Do not change the mode.");
        autoLand.helpAfterSeconds = 90f; autoLand.timeoutSeconds = 300f;
        var disarm = Disarm(); disarm.helpAfterSeconds = 30f;
        return New("S3", "3. Transition to fixed-wing flight",
            "Lesson 3: transition to fixed-wing flight. You take off in QLOITER and climb to 30 m. Then you select FBWA: the pusher " +
            "motor speeds the aircraft up and the lift motors hold it up until the wing flies. In FBWA the right stick sets the bank " +
            "and pitch angle, and the throttle sets the pusher power. You fly out through Gate A, turn right, come back through " +
            "Gate B, and QRTL brings the aircraft home. If you lose sight or orientation at any time: SD down, SB middle (QRTL).",
            CircuitLimits(600f),
            Arm(QLOITER, "SD up, SB up"), Climb30(), face, Fbwa(), GateA(), Transition(), gateB, qrtl, autoLand, disarm);
    }

    static ScenarioDefinition S4()
    {
        var arm = Arm(QLOITER, "SD up, SB up"); arm.scored = false;
        var climb = Climb30(); climb.scored = false;
        var fbwa = Fbwa(); fbwa.scored = false;
        var gateA = GateA(); gateA.scored = false;
        var tr = Transition(); tr.scored = false;
        return New("S4", "4. Back-transition and VTOL landing",
            "Lesson 4: back-transition and VTOL landing. The first part repeats Lesson 3 to get the aircraft into fixed-wing flight; " +
            "it is not scored. Then you fly back towards the pad through the wide approach gate, select QLOITER to change back to " +
            "hover flight, move over the pad and land on it. If you lose orientation at any time: SD down, SB middle (QRTL).",
            CircuitLimits(600f),
            arm, climb, fbwa, gateA, tr, ApproachGate(), BackTransition(), OverPad(),
            Land(3f, 1.5f, LandText, LandHint), Disarm());
    }

    static ScenarioDefinition S5()
    {
        var takeoff = Box("Take off to 10 m", new Vector3(0, 0, 10), new Vector3(4, 4, 2), 5f, new[] { QLOITER, QHOVER },
            "Push the throttle slowly above the middle and climb into the yellow box at 10 m. Centre the throttle and hold for 5 seconds.",
            "Middle throttle holds the height.");
        var hover = Box("Hover in QHOVER", new Vector3(0, 0, 10), new Vector3(3, 3, 1.5f), 8f, new[] { QHOVER },
            "Select QHOVER: SB middle. The aircraft no longer holds its position. Keep it inside the smaller box for 8 seconds " +
            "with small right-stick corrections.",
            "Correct drift early, with short inputs.");
        return New("S5", "5. Complete flight",
            "Lesson 5: a complete flight. Take off, hover, transition, fly the circuit, back-transition and land on the pad, all in " +
            "one run. The steps are the same as in Lessons 1 to 4. The panel opens at each step and closes once you are flying. " +
            "If you lose orientation at any time: SD down, SB middle (QRTL).",
            CircuitLimits(720f),
            Arm(QLOITER, "SD up, SB up"), Takeoff(takeoff), hover, Climb30(), Fbwa(), GateA(), Transition(), ApproachGate(),
            BackTransition(), OverPad(), Land(3f, 1.5f, LandText, LandHint), Disarm());
    }
}
```

## `Assets/Scripts/Training/HowToPanel.cs`

```csharp
using TMPro;
using UnityEngine;

public class HowToPanel : MonoBehaviour
{
    public ScenarioRunner runner;
    public FlightView view;
    public Transform head;            // Main Camera under the XR Origin
    public Transform anchor;          // PilotStation (Phase 6); forward points at the pad
    public Transform aircraft;        // rendered aircraft (Phase 4 follower object)
    public GameObject panel;          // the full panel, a child of this canvas
    public Transform banner;          // a separate small world-space canvas
    public TMP_Text titleText, bodyText, bannerText;
    public float distance = 1.4f, sideDeg = 32f, downDeg = 10f;
    public float bannerDistance = 1.6f, bannerDownDeg = 28f;
    public float autoCloseSeconds = 10f;   // flying time before an automatic close
    public float clearDeg = 25f;           // keep this angle between panel and aircraft, seen from the head

    public bool IsOpen { get; private set; }
    bool manual;
    float flyingOpenTime, nextBanner, msgUntil;
    int side = -1;                          // -1 left of the pad direction, +1 right
    HowToReason lastReason;
    string lastMsg = "";

    void OnEnable()
    {
        if (runner != null) runner.HowTo += OnHowTo;
        if (view != null) view.StatusText += OnStatus;
        if (panel != null) panel.SetActive(IsOpen);
    }

    void OnDisable()
    {
        if (runner != null) runner.HowTo -= OnHowTo;
        if (view != null) view.StatusText -= OnStatus;
    }

    void OnHowTo(HowToReason reason, string title, string body)
    {
        titleText.text = title;
        bodyText.text = body;
        lastReason = reason;
        manual = false;
        Open();
    }

    void OnStatus(string s) { lastMsg = s; msgUntil = Time.unscaledTime + 8f; }

    public void Toggle()
    {
        if (IsOpen) Close();
        else { Open(); manual = true; }
    }

    void Open() { IsOpen = true; flyingOpenTime = 0f; panel.SetActive(true); }
    void Close() { IsOpen = false; manual = false; panel.SetActive(false); }

    void LateUpdate()
    {
        FlightSample f = view.Current;
        bool flying = f.armed && !f.onGround;
        if (IsOpen && !manual && lastReason != HowToReason.Result && runner.State == RunState.Running && flying)
        {
            flyingOpenTime += Time.unscaledDeltaTime;
            if (flyingOpenTime > autoCloseSeconds) Close();
        }
        if (bannerText != null && Time.unscaledTime >= nextBanner)
        {
            nextBanner = Time.unscaledTime + 0.2f;     // 5 Hz text update, not every frame
            string b;
            ScenarioObjective o = runner.CurrentObjective;
            if (runner.State == RunState.Running && o != null)
                b = string.Format("Step {0}/{1}: {2}\n{3}  {4}  height {5:F1} m  speed {6:F0} m/s",
                    runner.ObjectiveIndex + 1, runner.Active.objectives.Length, o.title,
                    f.armed ? "ARMED" : "DISARMED", FlightView.ModeName(f.mode), f.up, f.airspeed);
            else if (runner.State == RunState.Resetting) b = "Preparing the aircraft...";
            else b = "Choose a lesson in the menu.";
            if (Time.unscaledTime < msgUntil) b += "\n" + lastMsg;
            bannerText.text = b;
        }
        Place();
    }

    Vector3 Dir(float yawOffset, float down)
    {
        float baseYaw = anchor != null ? anchor.eulerAngles.y : head.eulerAngles.y;
        return Quaternion.Euler(down, baseYaw + yawOffset, 0f) * Vector3.forward;
    }

    void Place()
    {
        if (head == null) return;
        if (aircraft != null && IsOpen)
        {
            Vector3 toAc = aircraft.position - head.position;
            if (toAc.sqrMagnitude > 1f &&
                Vector3.Angle(Dir(side * sideDeg, downDeg), toAc) < clearDeg &&
                Vector3.Angle(Dir(-side * sideDeg, downDeg), toAc) >= clearDeg)
                side = -side;
        }
        float k = 1f - Mathf.Exp(-5f * Time.unscaledDeltaTime);
        Vector3 target = head.position + Dir(side * sideDeg, downDeg) * distance;
        transform.position = Vector3.Lerp(transform.position, target, k);
        transform.rotation = Quaternion.LookRotation(transform.position - head.position, Vector3.up);
        if (banner != null)
        {
            Vector3 bt = head.position + Dir(0f, bannerDownDeg) * bannerDistance;
            banner.position = Vector3.Lerp(banner.position, bt, k);
            banner.rotation = Quaternion.LookRotation(banner.position - head.position, Vector3.up);
        }
    }
}
```

## `Assets/Scripts/Training/HowToToggle.cs`

```csharp
using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;

// Toggles the how-to panel from radio button SE, a Touch controller button, or the H key (Editor).
public class HowToToggle : MonoBehaviour
{
    public HowToPanel panel;
    public string radioNameContains = "";    // same text as RcInput's Device Name Contains
    public string radioControl = "";         // control path of SE found in step 8.6.4; empty = no radio toggle
    public float threshold = 0.5f;
    public string touchBinding = "<XRController>{RightHand}/secondaryButton";   // B on the right Touch controller

    InputAction touch;
    InputDevice dev;
    AxisControl ctl;                          // ButtonControl derives from AxisControl, so buttons work too
    bool high, primed;

    void OnEnable()
    {
        touch = new InputAction("HowToToggle", InputActionType.Button, touchBinding);
        touch.performed += OnTouch;
        touch.Enable();
    }

    void OnDisable()
    {
        touch.performed -= OnTouch;
        touch.Disable();
        touch.Dispose();
    }

    void OnTouch(InputAction.CallbackContext c) { panel.Toggle(); }

    void Update()
    {
        if (Keyboard.current != null && Keyboard.current.hKey.wasPressedThisFrame) panel.Toggle();
        if (radioControl.Length == 0) return;
        if (dev == null || !dev.added)
        {
            dev = null; ctl = null; primed = false;
            foreach (InputDevice d in InputSystem.devices)
            {
                if (!(d is Joystick) && !(d is Gamepad)) continue;
                string n = d.displayName ?? d.name;
                if (radioNameContains.Length > 0 && n.IndexOf(radioNameContains, StringComparison.OrdinalIgnoreCase) < 0) continue;
                dev = d; break;
            }
            if (dev == null) return;
            ctl = dev.TryGetChildControl<AxisControl>(radioControl);
        }
        if (ctl == null) return;
        bool now = ctl.ReadValue() > threshold;
        if (primed && now && !high) panel.Toggle();      // rising edge only
        high = now; primed = true;                        // the first reading only records the position
    }
}
```

## `Assets/Scripts/Training/ScenarioVisuals.cs`

```csharp
using System.Collections.Generic;
using UnityEngine;

// Builds gates, hover boxes, the pad ring and heading poles for the active scenario.
public class ScenarioVisuals : MonoBehaviour
{
    public ScenarioRunner runner;
    public FlightView view;
    public Material material;                                  // TrainingUnlit
    public Color current = new Color(1f, 0.85f, 0.1f);        // yellow: the step in progress
    public Color done = new Color(0.2f, 0.9f, 0.3f);
    public Color later = new Color(0.55f, 0.55f, 0.55f);
    public float barWidth = 1.0f;                              // gate bars, m; must stay visible at 200 m
    public float lineWidth = 0.12f;                            // box and ring lines, m
    public float poleDistance = 40f;

    static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
    Transform root;
    readonly List<GameObject> items = new List<GameObject>();

    void OnEnable()
    {
        runner.ScenarioStarted += Build;
        runner.ObjectiveStarted += OnStep;
    }

    void OnDisable()
    {
        runner.ScenarioStarted -= Build;
        runner.ObjectiveStarted -= OnStep;
    }

    void Build(ScenarioDefinition s)
    {
        if (root != null) Destroy(root.gameObject);
        items.Clear();
        root = new GameObject("ScenarioVisuals").transform;
        // Root at the pad, turned to the take-off heading: local x = right, y = up, z = along.
        root.SetPositionAndRotation(Vector3.zero, Quaternion.Euler(0f, view.takeoffHeadingDeg, 0f));
        foreach (ScenarioObjective o in s.objectives) items.Add(o.showVisual ? Make(o) : null);
    }

    void OnStep(int index, ScenarioObjective o)
    {
        for (int i = 0; i < items.Count; i++)
            Paint(items[i], i < index ? done : i == index ? current : later);
    }

    GameObject Make(ScenarioObjective o)
    {
        Vector3 c = new Vector3(o.center.y, o.center.z, o.center.x);      // (right, up, along)
        Vector3 h = new Vector3(o.halfSize.y, o.halfSize.z, o.halfSize.x);
        var go = new GameObject(o.kind + " " + o.title);
        go.transform.SetParent(root, false);
        switch (o.kind)
        {
            case ObjectiveKind.HoldBox:
                go.transform.localPosition = c;
                Line(go, false,
                    new Vector3(-h.x, -h.y, -h.z), new Vector3(h.x, -h.y, -h.z), new Vector3(h.x, -h.y, h.z), new Vector3(-h.x, -h.y, h.z),
                    new Vector3(-h.x, -h.y, -h.z), new Vector3(-h.x, h.y, -h.z), new Vector3(h.x, h.y, -h.z), new Vector3(h.x, h.y, h.z),
                    new Vector3(-h.x, h.y, h.z), new Vector3(-h.x, h.y, -h.z), new Vector3(h.x, h.y, -h.z), new Vector3(h.x, -h.y, -h.z),
                    new Vector3(h.x, -h.y, h.z), new Vector3(h.x, h.y, h.z), new Vector3(-h.x, h.y, h.z), new Vector3(-h.x, -h.y, h.z));
                break;
            case ObjectiveKind.Gate:
                go.transform.localPosition = c;
                Bar(go, new Vector3(-h.x, 0f, 0f), new Vector3(barWidth, 2f * h.y + barWidth, barWidth));
                Bar(go, new Vector3(h.x, 0f, 0f), new Vector3(barWidth, 2f * h.y + barWidth, barWidth));
                Bar(go, new Vector3(0f, h.y, 0f), new Vector3(2f * h.x + barWidth, barWidth, barWidth));
                Bar(go, new Vector3(0f, -h.y, 0f), new Vector3(2f * h.x + barWidth, barWidth, barWidth));
                break;
            case ObjectiveKind.Land:
                go.transform.localPosition = new Vector3(c.x, 0.05f, c.z);
                var pts = new Vector3[48];
                for (int i = 0; i < pts.Length; i++)
                {
                    float a = i * Mathf.PI * 2f / pts.Length;
                    pts[i] = new Vector3(Mathf.Cos(a) * o.value, 0f, Mathf.Sin(a) * o.value);
                }
                Line(go, true, pts);
                break;
            case ObjectiveKind.Heading:
                go.transform.localPosition = Quaternion.Euler(0f, o.value, 0f) * Vector3.forward * poleDistance;
                Bar(go, new Vector3(0f, 7.5f, 0f), new Vector3(0.6f, 15f, 0.6f));
                break;
            default:
                Destroy(go);
                return null;
        }
        return go;
    }

    void Bar(GameObject parent, Vector3 localPos, Vector3 size)
    {
        GameObject b = GameObject.CreatePrimitive(PrimitiveType.Cube);
        Destroy(b.GetComponent<Collider>());              // keep XR rays and physics unaffected
        b.transform.SetParent(parent.transform, false);
        b.transform.localPosition = localPos;
        b.transform.localScale = size;
        b.GetComponent<Renderer>().sharedMaterial = material;
    }

    void Line(GameObject go, bool loop, params Vector3[] pts)
    {
        var lr = go.AddComponent<LineRenderer>();
        lr.useWorldSpace = false;
        lr.loop = loop;
        lr.positionCount = pts.Length;
        lr.SetPositions(pts);
        lr.widthMultiplier = lineWidth;
        lr.sharedMaterial = material;
    }

    void Paint(GameObject go, Color colour)
    {
        if (go == null) return;
        var mpb = new MaterialPropertyBlock();
        mpb.SetColor(BaseColor, colour);
        foreach (Renderer r in go.GetComponentsInChildren<Renderer>()) r.SetPropertyBlock(mpb);
    }
}
```

## `Assets/Scripts/Training/MainMenu.cs`

```csharp
using System.Collections.Generic;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class MainMenu : MonoBehaviour
{
    public ScenarioRunner runner;
    public MavLinkBridge bridge;
    public FlightView view;
    public SitlReset reset;
    public VirtualRadio rcInput;                // optional, shows the radio status
    public GameObject menuPanel;           // scenario list; hidden during a run
    public Transform listParent;           // has a Vertical Layout Group
    public Button buttonPrefab;            // a Button with a TMP_Text child, placed inside listParent
    public Button restartButton, abortButton;
    public TMP_Text statusText;            // keep outside menuPanel so it stays visible
    public bool requireLink = true;

    readonly List<Button> buttons = new List<Button>();
    readonly StringBuilder sb = new StringBuilder();
    int lastIndex = -1;
    float nextText;

    void Start()
    {
        for (int i = 0; i < runner.scenarios.Length; i++)
        {
            int index = i;
            Button b = Instantiate(buttonPrefab, listParent);
            b.gameObject.SetActive(true);
            b.GetComponentInChildren<TMP_Text>().text = runner.scenarios[i].title;
            b.onClick.AddListener(() => { lastIndex = index; runner.Begin(index); });
            buttons.Add(b);
        }
        buttonPrefab.gameObject.SetActive(false);
        restartButton.onClick.AddListener(() => { if (lastIndex >= 0) runner.Begin(lastIndex); });
        abortButton.onClick.AddListener(runner.Abort);
    }

    void Update()
    {
        bool busy = runner.State == RunState.Running || runner.State == RunState.Resetting;
        FlightSample f = view.Current;
        bool ready = !requireLink || f.linkUp;
        menuPanel.SetActive(!busy);
        abortButton.gameObject.SetActive(busy);
        restartButton.gameObject.SetActive(!busy && lastIndex >= 0);
        restartButton.interactable = ready;
        foreach (Button b in buttons) b.interactable = ready;

        if (Time.unscaledTime < nextText) return;
        nextText = Time.unscaledTime + 0.25f;
        MavStats st = bridge.GetStats();
        sb.Length = 0;
        if (f.linkUp) sb.Append("SIMULATOR: connected");
        else if (st.ok == 0) sb.Append("SIMULATOR: no data yet. Is SITL running?");
        else sb.Append("SIMULATOR: lost ").Append((MavLinkBridge.Now - st.lastFrameTime).ToString("F0")).Append(" s ago");
        sb.Append('\n');
        if (f.linkUp)
        {
            sb.Append(f.armed ? "ARMED  " : "DISARMED  ").Append(FlightView.ModeName(f.mode))
              .Append("  status ").Append(f.systemStatus).Append("  ext ").Append(f.hasExtState ? "yes" : "no").Append('\n');
            if (!f.posValid) sb.Append("No position yet\n");
            else if (f.distance > 1000f) sb.Append("Aircraft ").Append((f.distance / 1000f).ToString("F1"))
                                           .Append(" km from the pad: check Pad Lat/Lon in FlightView and -L in the start command\n");
            else sb.Append("Distance from the pad ").Append(f.distance.ToString("F0")).Append(" m\n");
        }
        if (rcInput != null) sb.Append(rcInput.Status).Append('\n');
        if (runner.State == RunState.Resetting) sb.Append("Reset: ").Append(reset.Status).Append('\n');
        if (runner.State == RunState.Running) sb.Append(runner.Live).Append('\n');
        if (!busy && runner.Reason.Length > 0) sb.Append("Last result: ").Append(runner.State).Append(". ").Append(runner.Reason);
        statusText.text = sb.ToString();
    }
}
```
