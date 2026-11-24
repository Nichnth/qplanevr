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
