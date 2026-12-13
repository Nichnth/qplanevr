using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Tools > Training: builds the five training levels of the report (chapter 3.4) and the mission (pre-test and post-test).
//  - Write level definitions: fills Assets/Scenarios/S1..S5 with the steps, limits and score rubric of
//    Tables 3.4 to 3.11. Overwrites hand edits in those five assets.
//  - Build level scenes: adds the level components to the free-flight scene (Game.unity), then copies it to
//    Assets/Scenes/Levels/Level1..5.unity, one level each, and puts all six scenes in the build's scene list.
//    Run it again after changing the environment in Game.unity, so the levels get the change.
public static class TrainingLevelsBuilder
{
    const string GameScene = "Assets/Scenes/Game.unity";
    const string LevelFolder = "Assets/Scenes/Levels";
    const string ScenarioFolder = "Assets/Scenarios";

    // Flight modes
    const int FBWA = 5, QHOVER = 18, QLOITER = 19, QLAND = 20, QRTL = 21;

    [MenuItem("Tools/Training/Build levels (definitions and scenes)")]
    static void BuildAll()
    {
        if (!EditorUtility.DisplayDialog("Build training levels",
            "This overwrites S1 to S6 in Assets/Scenarios, adds the level components to Game.unity and (re)creates " +
            "Assets/Scenes/Levels/Level1 to Level5 and Mission. Commit to Git first.", "Build", "Cancel")) return;
        WriteDefinitions();
        BuildScenes();
    }

    [MenuItem("Tools/Training/Write level definitions (S1 to S6)")]
    static void WriteDefinitionsMenu() { WriteDefinitions(); }

    [MenuItem("Tools/Training/Write mission definition (S6 only)")]
    static void WriteMissionMenu() { WriteMission(); AssetDatabase.SaveAssets(); Debug.Log("Mission written to " + ScenarioFolder + "/S6.asset."); }

    [MenuItem("Tools/Training/Build level scenes")]
    static void BuildScenesMenu() { BuildScenes(); }

    // ---------------------------------------------------------------- scenes

    internal static void BuildScenes()
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        var defs = new ScenarioDefinition[LevelSession.TotalLevels];
        for (int i = 0; i < defs.Length; i++)
        {
            defs[i] = AssetDatabase.LoadAssetAtPath<ScenarioDefinition>(ScenarioFolder + "/S" + (i + 1) + ".asset");
            if (defs[i] == null) { Debug.LogError("Missing " + ScenarioFolder + "/S" + (i + 1) + ".asset. Run Write level definitions first (S6 is the mission)."); return; }
        }

        // 1. The free-flight scene gets the level components; the levels are copies of it.
        EditorSceneManager.OpenScene(GameScene, OpenSceneMode.Single);
        if (!Wire(0, defs)) return;
        EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene());

        // 2. One copy per level.
        if (!AssetDatabase.IsValidFolder(LevelFolder)) AssetDatabase.CreateFolder("Assets/Scenes", "Levels");
        var paths = new List<string> { GameScene };
        for (int lvl = 1; lvl <= LevelSession.TotalLevels; lvl++)
        {
            string path = LevelFolder + "/" + LevelSession.SceneName(lvl) + ".unity";
            if (File.Exists(path))
            {
                // Overwrite the contents only, so the scene keeps its GUID (.meta) and nothing that refers to it breaks.
                File.Copy(GameScene, path, true);
                AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            }
            else if (!AssetDatabase.CopyAsset(GameScene, path)) { Debug.LogError("Could not copy the scene to " + path); return; }
            EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
            if (!Wire(lvl, defs)) return;
            EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene());
            paths.Add(path);
        }

        // 3. Scene list: the six training scenes first, other scenes kept after them.
        var list = new List<EditorBuildSettingsScene>();
        foreach (string p in paths) list.Add(new EditorBuildSettingsScene(p, true));
        foreach (EditorBuildSettingsScene s in EditorBuildSettings.scenes)
            if (!paths.Contains(s.path)) list.Add(s);
        EditorBuildSettings.scenes = list.ToArray();

        EditorSceneManager.OpenScene(GameScene, OpenSceneMode.Single);
        Debug.Log("Training levels built: Game.unity (free flight) and " + LevelFolder + "/Level1..5.unity and Mission.unity. Scene list updated.");
    }

    static T Find<T>() where T : Object { return Object.FindFirstObjectByType<T>(FindObjectsInactive.Include); }

    static T Ensure<T>(GameObject go) where T : Component
    {
        T c = go.GetComponent<T>();
        return c != null ? c : go.AddComponent<T>();
    }

    // Adds and wires LevelSession, FlightScorer and DebriefPanel, and gives the runner this scene's scenarios.
    static bool Wire(int level, ScenarioDefinition[] defs)
    {
        var runner = Find<ScenarioRunner>();
        var menu = Find<MainMenu>();
        var view = Find<FlightView>();
        if (runner == null || menu == null || view == null)
        {
            Debug.LogError("The scene needs Training (ScenarioRunner, FlightView) and MenuCanvas (MainMenu) from stage 6.");
            return false;
        }
        var bridge = Find<MavLinkBridge>();
        var rcLink = Find<RcLink>();
        var visuals = Find<ScenarioVisuals>();
        var follower = Find<AircraftFollower>();

        var session = Ensure<LevelSession>(runner.gameObject);
        session.level = level;
        session.runner = runner; session.view = view; session.bridge = bridge; session.rcLink = rcLink;

        var scorer = Ensure<FlightScorer>(runner.gameObject);
        scorer.runner = runner; scorer.view = view;
        scorer.radio = Find<VirtualRadio>();
        scorer.rcInput = Find<RcInput>();

        var debrief = Ensure<DebriefPanel>(menu.gameObject);
        debrief.scorer = scorer; debrief.runner = runner;
        debrief.canvasRoot = menu.GetComponent<RectTransform>();
        debrief.styleFrom = menu.statusText;
        debrief.material = visuals != null ? visuals.material : null;
        debrief.worldOrigin = follower != null ? follower.transform.parent : null;

        menu.session = session;
        // Free flight lists every level (for the titles); a level scene runs only its own.
        runner.scenarios = level == 0 ? (ScenarioDefinition[])defs.Clone() : new[] { defs[level - 1] };

        foreach (Object o in new Object[] { session, scorer, debrief, menu, runner }) EditorUtility.SetDirty(o);
        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        return true;
    }

    // ---------------------------------------------------------------- definitions

    static ScenarioObjective O(string title, ObjectiveKind kind, int[] modes, string logKind, string howTo, string hint = "")
    {
        return new ScenarioObjective
        {
            title = title, kind = kind, modes = modes ?? new int[0], logKind = logKind, howTo = howTo, hint = hint,
            showVisual = kind == ObjectiveKind.HoldBox || kind == ObjectiveKind.Gate || kind == ObjectiveKind.Heading || kind == ObjectiveKind.Land,
            helpAfterSeconds = 45f, scored = true
        };
    }

    static ScenarioObjective Box(ScenarioObjective o, Vector3 center, Vector3 half, float hold)
    { o.center = center; o.halfSize = half; o.holdSeconds = hold; return o; }

    static ScenarioObjective Hold(ScenarioObjective o, float hold) { o.holdSeconds = hold; return o; }

    static ScenarioObjective Heading(ScenarioObjective o, float deg, float tol, float hold)
    { o.value = deg; o.tolerance = tol; o.holdSeconds = hold; return o; }

    static ScenarioObjective Land(ScenarioObjective o, float radius, float maxDescent)
    { o.value = radius; o.tolerance = maxDescent; return o; }

    static ScenarioObjective Prep(ScenarioObjective o) { o.scored = false; o.logKind = "none"; return o; }

    static ScoreItem R(ScoreMetric m, float good, float bad, float w) { return new ScoreItem { metric = m, good = good, bad = bad, weight = w }; }

    const string Switches =
        "Controller: hold A = SA (arm/disarm). Y / X = SB up / down. Tap the left grip = SD up/down; hold the left grip = QRTL.";

    static ScenarioObjective Arm(int mode, string modeHow)
    {
        return O("Arm the motors", ObjectiveKind.Arm, new[] { mode }, "takeoff",
            "Select " + FlightView.ModeName((uint)mode) + ": " + modeHow + ". Pull the throttle (left stick) fully down. " +
            "Then flip SA to ARM (hold A for half a second). The lift motors start to spin slowly.\n\n" + Switches,
            "Nothing happens? Read the message line on the banner. Usual causes: the throttle is not fully down, the mode is wrong, " +
            "or the simulator is still starting (wait 30 seconds). If SA was already at ARM, flip it to DISARM and back.");
    }

    static ScenarioObjective Disarm()
    {
        return O("Disarm the motors", ObjectiveKind.Disarm, null, "none",
            "The aircraft is on the ground. Flip SA to DISARM (hold A for half a second). The motors stop.",
            "Already disarmed by the autopilot after landing? Then this step completes by itself.");
    }

    static ScenarioObjective Climb30(int[] modes)
    {
        return Box(O("Climb to 30 m", ObjectiveKind.HoldBox, modes, "takeoff",
            "Push the throttle above the middle and climb straight up into the yellow box at 30 m. Click the left stick " +
            "(throttle to the middle) to stop climbing. Stay in the box for 3 seconds.",
            "Climbing slowly? Push the throttle further up. In QLOITER the aircraft holds its position while the right stick is centred."),
            new Vector3(0, 0, 30), new Vector3(10, 10, 5), 3f);
    }

    static ScenarioObjective SelectFbwa(int[] modes)
    {
        return Hold(O("Select FBWA", ObjectiveKind.Mode, modes, "transition",
            "Select FBWA: SD up, SB down (press X until the banner shows FBWA). Then push the throttle to about three quarters. " +
            "The pusher motor speeds the aircraft up; the lift motors keep it up until the wing flies.",
            "Hold the wings level with the right stick and keep the nose slightly up. Do not pull hard while the speed is still low."), 1f);
    }

    static ScenarioObjective GateA(int[] modes)
    {
        return Box(O("Fly through Gate A", ObjectiveKind.Gate, modes, "cruise",
            "Fly straight out along the runway and through Gate A, 200 m ahead at 40 m height. In FBWA the right stick sets " +
            "the bank and pitch angle; centred, the wings stay level.",
            "Too low? Raise the nose a little and add throttle. Stay above 15 m in FBWA, and keep the bank under 50 degrees."),
            new Vector3(200, 0, 40), new Vector3(15, 25, 15), 0f);
    }

    static ScenarioObjective Transition()
    {
        var o = O("Fixed-wing flight", ObjectiveKind.Transition, new[] { FBWA }, "transition",
            "Keep flying in FBWA until the transition is complete: the wing carries the aircraft and the lift motors stop.",
            "The transition needs airspeed. Keep the throttle at three quarters or more and the wings level.");
        o.showVisual = false;
        return o;
    }

    static ScenarioObjective ApproachGate()
    {
        return Box(O("Fly through the approach gate", ObjectiveKind.Gate, new[] { FBWA }, "cruise",
            "Turn around and fly back towards the pad, through the wide approach gate 140 m out at 35 m height. " +
            "Turn with the right stick to the side; level the wings when the nose points at the pad.",
            "Make the turn wide and smooth. Reduce the throttle a little to start descending towards 35 m."),
            new Vector3(140, 0, 35), new Vector3(15, 60, 15), 0f);
    }

    static ScenarioObjective BackTransition()
    {
        return Box(O("Back-transition", ObjectiveKind.HoldBox, new[] { QLOITER }, "transition",
            "Inside the large zone between the approach gate and the pad (around 90 m out, 30 m high), select QLOITER: SD up, SB up " +
            "(press Y until the banner shows QLOITER). The pusher stops, the lift motors take over and the aircraft slows to a hover.",
            "Select QLOITER early enough: the aircraft needs room to slow down before the pad."),
            new Vector3(90, 0, 30), new Vector3(60, 70, 25), 0.5f);
    }

    static ScenarioObjective HoverAbovePad()
    {
        return Box(O("Hover above the pad", ObjectiveKind.HoldBox, new[] { QLOITER, QHOVER }, "landing",
            "Fly the aircraft over the pad with the right stick and hold it in the yellow box 12 m above the pad for 3 seconds.",
            "Small stick inputs. Lower the throttle a little to descend into the box."),
            new Vector3(0, 0, 12), new Vector3(5, 5, 8), 3f);
    }

    static ScenarioObjective LandOnPad(float radius, float maxDescent, int[] modes)
    {
        return Land(O("Land on the pad", ObjectiveKind.Land, modes, "landing",
            "Lower the throttle slightly below the middle and descend slowly onto the pad, inside the yellow ring. " +
            "Slow down in the last metres: touch down slower than " + maxDescent.ToString("0.0") + " m/s.",
            "Drifting? Correct with small right-stick inputs before the last metre. Too fast? Raise the throttle towards the middle."),
            radius, maxDescent);
    }

    const string Recovery = " If you lose sight or orientation at any time: SD down, SB middle (QRTL), or hold the left grip. " +
                            "The aircraft flies home and lands by itself (the run then does not pass).";

    static void WriteDefinitions()
    {
        var common = new[] { R(ScoreMetric.StickSmoothness, 0.5f, 3f, 0.10f), R(ScoreMetric.LimitViolations, 0f, 3f, 0.20f) };

        // Level 1: VTOL take-off (Table 3.5)
        Write(1, "Level 1: VTOL take-off",
            "Level 1 of the quadplane operator training. Goal: arm, take off vertically, hold the height with the throttle, " +
            "and land with the autopilot. Mode QLOITER holds the position and the height while the sticks are centred, so you " +
            "only work the throttle. QLAND then lands the aircraft by itself. Time limit 4 minutes.",
            new[] { QLOITER, QLAND, QHOVER }, 25f, 40f, 240f,
            new[]
            {
                Arm(QLOITER, "SD up, SB up"),
                Box(O("Climb to 10 m", ObjectiveKind.HoldBox, new[] { QLOITER }, "takeoff",
                    "Push the throttle above the middle. The aircraft climbs straight up. Climb into the yellow box 10 m above the pad, " +
                    "then click the left stick (throttle to the middle) to hold the height. Stay in the box for 5 seconds.",
                    "The aircraft only climbs while the throttle is above the middle. Below the middle it descends."),
                    new Vector3(0, 0, 10), new Vector3(5, 5, 2), 5f),
                Hold(O("Select QLAND", ObjectiveKind.Mode, new[] { QLAND }, "none",
                    "Select QLAND: SD down, SB up (tap the left grip). The autopilot now lands the aircraft by itself.",
                    "The banner shows the mode name. QLAND = SD down with SB up."), 1f),
                Land(O("Land", ObjectiveKind.Land, new[] { QLAND }, "landing",
                    "Let QLAND bring the aircraft down onto the pad. Keep your hands off the right stick.",
                    "QLAND descends slowly. Wait for the touchdown."), 8f, 2.0f),
                Disarm()
            },
            new[] { R(ScoreMetric.TimeToAltitude, 10f, 40f, 0.20f), R(ScoreMetric.TakeoffOvershoot, 0.5f, 5f, 0.20f),
                    R(ScoreMetric.TakeoffDrift, 1f, 6f, 0.30f) }, common);

        // Level 2: hover and hover manoeuvres (Table 3.6)
        int[] qh = { QHOVER };
        Write(2, "Level 2: Hover and hover manoeuvres",
            "Level 2. Goal: hold the aircraft in place by hand. QHOVER keeps the aircraft level and holds the height while the " +
            "throttle is in the middle, but it does not hold the position: the aircraft drifts and you correct it with the right " +
            "stick. You hover in a box, slide to the right and back, turn 90 degrees left and back, and land on the pad yourself. " +
            "The boxes are smaller than in Level 1. Time limit 7 minutes.",
            new[] { QHOVER, QLOITER }, 20f, 40f, 420f,
            new[]
            {
                Arm(QHOVER, "SD up, SB middle"),
                Box(O("Hover in the box", ObjectiveKind.HoldBox, qh, "hover",
                    "Climb into the yellow box 6 m above the pad and click the left stick (throttle to the middle). Hold the aircraft " +
                    "inside the box for 10 seconds; correct any drift with small right-stick inputs.",
                    "Look at the aircraft, not the box edges. Push the right stick gently towards where the aircraft should go, then centre it."),
                    new Vector3(0, 0, 6), new Vector3(3, 3, 1.5f), 10f),
                Box(O("Slide to the right", ObjectiveKind.HoldBox, qh, "hover",
                    "Move the aircraft sideways into the box 10 m to the right (right stick to the right), without turning the nose. " +
                    "Hold it there for 5 seconds.", "Stop the slide early: the aircraft keeps moving after you centre the stick."),
                    new Vector3(0, 10, 6), new Vector3(3, 3, 1.5f), 5f),
                Box(O("Slide back", ObjectiveKind.HoldBox, qh, "hover",
                    "Move the aircraft back into the box above the pad and hold it there for 5 seconds.", ""),
                    new Vector3(0, 0, 6), new Vector3(3, 3, 1.5f), 5f),
                Heading(O("Turn 90 degrees left", ObjectiveKind.Heading, qh, "hover",
                    "Turn the nose 90 degrees to the left, towards the yellow pole on the left (left stick to the left). Hold the heading " +
                    "for 3 seconds.", "Turning can start a drift: keep correcting the position with the right stick."), -90f, 15f, 3f),
                Heading(O("Turn back", ObjectiveKind.Heading, qh, "hover",
                    "Turn the nose back along the runway, towards the pole straight ahead. Hold for 3 seconds.", ""), 0f, 15f, 3f),
                Box(O("Low hover above the pad", ObjectiveKind.HoldBox, qh, "hover",
                    "Descend into the low box 3 m above the pad (throttle a little below the middle, then back to the middle). " +
                    "Hold for 3 seconds.", "Descend slowly; the box is only 1.5 m above the ground at its bottom."),
                    new Vector3(0, 0, 3), new Vector3(2, 2, 1.5f), 3f),
                LandOnPad(2.5f, 1.5f, qh),
                Disarm()
            },
            new[] { R(ScoreMetric.HoverAltitudeRms, 0.5f, 3f, 0.25f), R(ScoreMetric.HoverPositionRms, 1f, 5f, 0.20f),
                    R(ScoreMetric.HoverMaxDrift, 1.5f, 8f, 0.10f), R(ScoreMetric.HoverHeadingRms, 5f, 30f, 0.15f) }, common);

        // Level 3: transition to fixed-wing flight (Table 3.7)
        int[] fw = { FBWA };
        Write(3, "Level 3: Transition to fixed-wing flight",
            "Level 3. Goal: the forward transition from hover to wing-borne flight. Take off in QLOITER to 30 m, point the nose " +
            "along the runway, and select FBWA: the pusher motor speeds the aircraft up while the lift motors help until the wing " +
            "flies. In FBWA the right stick sets the bank and pitch angle. Fly through Gate A, turn right through Gate B, then select " +
            "QRTL and let the autopilot land. From now on: stay above 15 m and under 50 degrees of bank in FBWA. Time limit 10 minutes." + Recovery,
            new[] { QLOITER, QHOVER, FBWA, QRTL }, 120f, 450f, 600f,
            new[]
            {
                Arm(QLOITER, "SD up, SB up"),
                Climb30(new[] { QLOITER }),
                Heading(O("Face along the runway", ObjectiveKind.Heading, new[] { QLOITER }, "hover",
                    "Check that the nose points away from you along the runway, at the yellow pole. If not, turn with the left stick. " +
                    "Hold for 2 seconds.", "The aircraft holds its position while you turn."), 0f, 20f, 2f),
                SelectFbwa(fw),
                GateA(fw),
                Transition(),
                Box(O("Fly through Gate B", ObjectiveKind.Gate, fw, "cruise",
                    "Turn right (right stick to the right, then centre it to hold the bank) and fly through Gate B, 120 m to the right " +
                    "of the runway and 100 m out, at 40 m height. Level the wings when you line up with the gate.",
                    "Bank, then pull back slightly to keep the height in the turn. Keep the bank under 50 degrees."),
                    new Vector3(100, 120, 40), new Vector3(15, 30, 15), 0f),
                Hold(O("Select QRTL", ObjectiveKind.Mode, new[] { QRTL }, "none",
                    "Select QRTL: SD down, SB middle (or hold the left grip). The autopilot flies home and lands.", ""), 1f),
                Land(O("Automatic landing", ObjectiveKind.Land, new[] { QRTL }, "none",
                    "Watch QRTL fly the aircraft home, slow down and land on the pad. Hands off the sticks.", ""), 15f, 2.5f),
                Disarm()
            },
            new[] { R(ScoreMetric.TransitionAltitudeLoss, 2f, 15f, 0.30f), R(ScoreMetric.TransitionDuration, 8f, 25f, 0.15f),
                    R(ScoreMetric.CruiseAltitudeRms, 3f, 15f, 0.25f) }, common);

        // Level 4: back-transition and VTOL landing (Table 3.8); steps 1-5 are preparation and not scored
        Write(4, "Level 4: Back-transition and VTOL landing",
            "Level 4. Goal: the back-transition from wing-borne flight to hover, and a precise vertical landing without help from " +
            "the autopilot. The first five steps repeat Level 3 up to the finished transition; they are preparation and not scored. " +
            "Then fly back through the approach gate, select QLOITER in the back-transition zone, hover above the pad and land on " +
            "it yourself. Time limit 10 minutes." + Recovery,
            new[] { QLOITER, QHOVER, FBWA, QRTL }, 120f, 450f, 600f,
            new[]
            {
                Prep(Arm(QLOITER, "SD up, SB up")),
                Prep(Climb30(new[] { QLOITER })),
                Prep(SelectFbwa(fw)),
                Prep(GateA(fw)),
                Prep(Transition()),
                ApproachGate(),
                BackTransition(),
                HoverAbovePad(),
                LandOnPad(3f, 1.5f, new[] { QLOITER, QHOVER }),
                Disarm()
            },
            new[] { R(ScoreMetric.TouchdownDistance, 1f, 8f, 0.35f), R(ScoreMetric.TouchdownDescent, 0.5f, 2f, 0.35f) }, common);

        // Level 5: complete flight (Table 3.9)
        Write(5, "Level 5: Complete flight",
            "Level 5. Goal: one complete quadplane flight with every phase scored and no automatic landing: take off to 10 m, " +
            "hover in QHOVER, climb to 30 m, transition in FBWA, fly through Gate A and the approach gate, back-transition, " +
            "hover above the pad and land on it. Time limit 12 minutes." + Recovery,
            new[] { QLOITER, QHOVER, FBWA, QRTL }, 120f, 450f, 720f, CompleteFlight(), CompleteFlightRubric(), null);

        WriteMission();
        AssetDatabase.SaveAssets();
        Debug.Log("Level definitions written to " + ScenarioFolder + "/S1..S6 (S6 = mission).");
    }

    // Level 5 and the mission fly the same route.
    static ScenarioObjective[] CompleteFlight()
    {
        int[] fw = { FBWA };
        return new[]
        {
            Arm(QLOITER, "SD up, SB up"),
            Box(O("Take off to 10 m", ObjectiveKind.HoldBox, new[] { QLOITER }, "takeoff",
                "Climb straight up into the yellow box 10 m above the pad and hold the height with the throttle in the middle " +
                "for 5 seconds.", ""), new Vector3(0, 0, 10), new Vector3(4, 4, 2), 5f),
            Box(O("Hover in QHOVER", ObjectiveKind.HoldBox, new[] { QHOVER }, "hover",
                "Select QHOVER: SD up, SB middle (press X once). Hold the aircraft in the smaller box for 8 seconds, correcting " +
                "the drift with the right stick.", "QHOVER does not hold the position: keep correcting with small inputs."),
                new Vector3(0, 0, 10), new Vector3(3, 3, 1.5f), 8f),
            Climb30(new[] { QLOITER, QHOVER }),
            SelectFbwa(fw),
            GateA(fw),
            Transition(),
            ApproachGate(),
            BackTransition(),
            HoverAbovePad(),
            LandOnPad(3f, 1.5f, new[] { QLOITER, QHOVER }),
            Disarm()
        };
    }

    static ScoreItem[] CompleteFlightRubric()
    {
        return new[]
        {
            R(ScoreMetric.TakeoffDrift, 1f, 6f, 0.10f), R(ScoreMetric.HoverAltitudeRms, 0.5f, 3f, 0.10f),
            R(ScoreMetric.HoverPositionRms, 1f, 5f, 0.10f), R(ScoreMetric.TransitionAltitudeLoss, 2f, 15f, 0.15f),
            R(ScoreMetric.CruiseAltitudeRms, 3f, 15f, 0.05f), R(ScoreMetric.TouchdownDistance, 1f, 8f, 0.15f),
            R(ScoreMetric.TouchdownDescent, 0.5f, 2f, 0.15f), R(ScoreMetric.StickSmoothness, 0.5f, 3f, 0.05f),
            R(ScoreMetric.LimitViolations, 0f, 3f, 0.15f)
        };
    }

    // The mission (S6): the pre-test and post-test. Always open. The Level 5 route and rubric, so the two tests and Level 5
    // compare directly, but as a test: no automatic help and no tips. Each step still says what to do.
    static void WriteMission()
    {
        ScenarioObjective[] steps = CompleteFlight();
        foreach (ScenarioObjective o in steps) { o.hint = ""; o.helpAfterSeconds = 0f; }
        Write(LevelSession.MissionLevel, "Mission: test flight",
            "Mission. This is the test flight, flown before the training (pre-test) and after it (post-test). There is no " +
            "automatic help: fly it the best you can. Take off to 10 m, hover in QHOVER, climb to 30 m, transition in FBWA, fly " +
            "through Gate A and the approach gate, back-transition, hover above the pad and land on it. Time limit 12 minutes." +
            Recovery,
            new[] { QLOITER, QHOVER, FBWA, QRTL }, 120f, 450f, 720f, steps, CompleteFlightRubric(), null, false);
    }

    static void Write(int level, string title, string briefing, int[] allowed, float maxAlt, float maxDist, float timeLimit,
                      ScenarioObjective[] steps, ScoreItem[] rubric, ScoreItem[] common, bool help = true)
    {
        string path = ScenarioFolder + "/S" + level + ".asset";
        var def = AssetDatabase.LoadAssetAtPath<ScenarioDefinition>(path);
        if (def == null)
        {
            if (!AssetDatabase.IsValidFolder(ScenarioFolder)) AssetDatabase.CreateFolder("Assets", "Scenarios");
            def = ScriptableObject.CreateInstance<ScenarioDefinition>();
            AssetDatabase.CreateAsset(def, path);
        }
        def.id = "S" + level;
        def.level = level;
        def.title = title;
        def.briefing = briefing;
        def.helpEnabled = help;
        def.objectives = steps;
        def.limits = new ScenarioLimits
        {
            maxAltitude = maxAlt, maxDistance = maxDist, maxBankHover = 35f, maxBankFixedWing = 50f, minAltFixedWing = 15f,
            maxTouchdownSpeed = 3f, timeLimit = timeLimit, allowedModes = allowed, warnFraction = 0.8f
        };
        var items = new List<ScoreItem>(rubric);
        if (common != null) items.AddRange(common);
        def.rubric = items.ToArray();
        EditorUtility.SetDirty(def);
    }
}
