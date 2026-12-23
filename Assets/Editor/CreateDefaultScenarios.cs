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
            "Pull the throttle stick fully down. Then hold the rudder (left stick) fully right for 2 to 3 seconds, until the lift motors start to spin slowly.",
            "Nothing happens? Read the message line on the banner. Usual causes: the throttle is not fully down, the mode is wrong, " +
            "or the simulator is still starting (wait 30 seconds).");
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
            "Hold the throttle fully down and the rudder (left stick) fully left for 2 to 3 seconds, until the motors stop. Well done.",
            "If the motors have already stopped by themselves, this step completes by itself.");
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
