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
    public bool scored = true;                           // false: preparation step, no metric is taken (Level 4 steps 1-5)
    public string logKind = "hover";                     // takeoff, hover, transition, cruise, landing, none (metric windows)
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

// Flight metrics of the score (report chapter 3.4.5, Table 3.11). Smaller is better for every metric.
public enum ScoreMetric
{
    TimeToAltitude, TakeoffOvershoot, TakeoffDrift,
    HoverAltitudeRms, HoverPositionRms, HoverMaxDrift, HoverHeadingRms,
    TransitionAltitudeLoss, TransitionDuration, CruiseAltitudeRms,
    TouchdownDistance, TouchdownDescent,
    StickSmoothness, LimitViolations
}

[Serializable]
public class ScoreItem
{
    public ScoreMetric metric;
    public float good;       // subscore 1 at or below this value
    public float bad;        // subscore 0 at or above this value
    public float weight;

    public static string Label(ScoreMetric m)
    {
        switch (m)
        {
            case ScoreMetric.TimeToAltitude: return "Time to reach the target height";
            case ScoreMetric.TakeoffOvershoot: return "Height overshoot on take-off";
            case ScoreMetric.TakeoffDrift: return "Sideways drift on take-off";
            case ScoreMetric.HoverAltitudeRms: return "Height error in hover (RMS)";
            case ScoreMetric.HoverPositionRms: return "Position error in hover (RMS)";
            case ScoreMetric.HoverMaxDrift: return "Largest drift in hover";
            case ScoreMetric.HoverHeadingRms: return "Heading error in hover (RMS)";
            case ScoreMetric.TransitionAltitudeLoss: return "Height lost in the transition";
            case ScoreMetric.TransitionDuration: return "Transition time";
            case ScoreMetric.CruiseAltitudeRms: return "Height error in cruise (RMS)";
            case ScoreMetric.TouchdownDistance: return "Touchdown distance from the pad centre";
            case ScoreMetric.TouchdownDescent: return "Descent speed at touchdown";
            case ScoreMetric.StickSmoothness: return "Stick smoothness";
            case ScoreMetric.LimitViolations: return "Flight limit warnings and breaches";
        }
        return m.ToString();
    }

    public static string Unit(ScoreMetric m)
    {
        switch (m)
        {
            case ScoreMetric.TimeToAltitude:
            case ScoreMetric.TransitionDuration: return "s";
            case ScoreMetric.HoverHeadingRms: return "deg";
            case ScoreMetric.TouchdownDescent: return "m/s";
            case ScoreMetric.StickSmoothness: return "full deflections/s";
            case ScoreMetric.LimitViolations: return "";
        }
        return "m";
    }
}

[CreateAssetMenu(menuName = "Training/Scenario", fileName = "Scenario")]
public class ScenarioDefinition : ScriptableObject
{
    public string id = "S0";
    public int level;                        // 1..5, 6 = the mission (pre-test / post-test); 0 = not a numbered level
    public string title = "";
    [TextArea(3, 8)] public string briefing = "";
    public bool helpEnabled = true;          // false for the evaluation mission: no automatic help
    public ScenarioObjective[] objectives = new ScenarioObjective[0];
    public ScenarioLimits limits = new ScenarioLimits();
    public ScoreItem[] rubric = new ScoreItem[0];
}
