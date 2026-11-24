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
