using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

// Tools > UI > Capture all panels: enters Play mode and goes through the free-flight scene and the five level scenes.
// Free flight: home page, level mode, every starting guide slide, menu board, FPV, radio, debug, banner.
// Each level and the mission: menu board while waiting, then the how-to panel, banner and menu board for the start, every step (and its
// help text), the result (passed and an example failure) and the debrief with an example score. No SITL is needed: the
// runner is paused and its messages are sent the same way the runner sends them.
// Output: <project>/PanelShots/<scene>/*.png (outside Assets, so Unity does not import them). Stops Play mode when done.
public static class PanelCapture
{
    const string Flag = "PanelCapture.Run";
    static readonly string OutDir = Path.GetFullPath(Path.Combine(Application.dataPath, "../PanelShots"));
    const BindingFlags Any = BindingFlags.Instance | BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public;
    const float PxPerMetre = 1100f;
    static readonly string[] Scenes =
    {
        "Assets/Scenes/Game.unity",
        "Assets/Scenes/Levels/Level1.unity", "Assets/Scenes/Levels/Level2.unity", "Assets/Scenes/Levels/Level3.unity",
        "Assets/Scenes/Levels/Level4.unity", "Assets/Scenes/Levels/Level5.unity", "Assets/Scenes/Levels/Mission.unity",
    };

    [MenuItem("Tools/UI/Capture all panels")]
    static void Start()
    {
        SessionState.SetBool(Flag, true);
        if (EditorApplication.isPlaying) Begin();
        else EditorApplication.isPlaying = true;
    }

    [InitializeOnLoadMethod]
    static void Hook()
    {
        EditorApplication.playModeStateChanged += s =>
        {
            if (s == PlayModeStateChange.EnteredPlayMode && SessionState.GetBool(Flag, false)) Begin();
        };
    }

    static List<Action> steps;
    static int stepIndex, waitUntil, sceneIndex, shotNo;
    static bool loading;
    static string sceneDir;
    static Camera cam;
    static readonly List<string> saved = new List<string>();

    static T Find<T>() where T : UnityEngine.Object { return UnityEngine.Object.FindFirstObjectByType<T>(FindObjectsInactive.Include); }

    static void Begin()
    {
        SessionState.SetBool(Flag, false);
        if (Directory.Exists(OutDir)) foreach (string f in Directory.GetFiles(OutDir, "*.png", SearchOption.AllDirectories)) File.Delete(f);
        Directory.CreateDirectory(OutDir);
        saved.Clear();
        sceneIndex = -1;
        NextScene();
        EditorApplication.update -= Tick;
        EditorApplication.update += Tick;
    }

    static void NextScene()
    {
        sceneIndex++;
        steps = null;
        if (sceneIndex >= Scenes.Length)
        {
            File.WriteAllText(Path.Combine(OutDir, "list.txt"), string.Join("\n", saved));
            Debug.Log("PanelCapture: done, " + saved.Count + " images in " + OutDir);
            EditorApplication.update -= Tick;
            EditorApplication.isPlaying = false;
            return;
        }
        EditorSceneManager.LoadSceneInPlayMode(Scenes[sceneIndex], new LoadSceneParameters(LoadSceneMode.Single));
        loading = true;
        waitUntil = Time.frameCount + 150;      // let XR, the home page and the guide preview start
    }

    static void Tick()
    {
        if (!EditorApplication.isPlaying) { EditorApplication.update -= Tick; return; }
        if (Time.frameCount < waitUntil) return;
        if (loading)
        {
            loading = false;
            try { BuildSteps(); }
            catch (Exception e) { Debug.LogWarning("PanelCapture: " + Scenes[sceneIndex] + " setup failed: " + e); NextScene(); return; }
            stepIndex = 0;
        }
        if (steps == null) return;
        if (stepIndex >= steps.Count) { NextScene(); return; }
        try { steps[stepIndex](); }
        catch (Exception e) { Debug.LogWarning("PanelCapture: " + sceneDir + " step " + stepIndex + " failed: " + (e.InnerException ?? e)); }
        stepIndex++;
        waitUntil = Time.frameCount + 20;
    }

    static void MakeCamera()
    {
        var go = new GameObject("PanelCaptureCamera");
        cam = go.AddComponent<Camera>();
        cam.enabled = false;
        cam.orthographic = true;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color32(24, 26, 30, 255);
        var ud = go.AddComponent<UniversalAdditionalCameraData>();
        ud.renderPostProcessing = false;
        ud.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
        ud.antialiasingQuality = AntialiasingQuality.High;
    }

    static void BuildSteps()
    {
        MakeCamera();
        foreach (HandheldRadio r in UnityEngine.Object.FindObjectsByType<HandheldRadio>(FindObjectsSortMode.None)) r.gameObject.SetActive(false);   // it sits in front of the camera
        steps = new List<Action>();
        shotNo = 0;
        var session = Find<LevelSession>();
        int level = session != null ? session.level : 0;
        sceneDir = level <= 0 ? "0_FreeFlight" : level == LevelSession.MissionLevel ? "Mission" : "Level" + level;
        Directory.CreateDirectory(Path.Combine(OutDir, sceneDir));
        if (level <= 0) FreeFlight();
        else Level(level, session);
    }

    // ---------------------------------------------------------------- free flight
    static void FreeFlight()
    {
        var home = Find<HomePage>();
        var howTo = Find<HowToPanel>();
        var fpv = Find<FpvPanelControl>();
        var menu = Find<MainMenu>();
        if (home != null)
        {
            Add(() => { home.Open(); Page(home, "mainPage"); }, () => Shoot(Root(home), "Home"));
            Add(() => Page(home, "levelsPage"), () => Shoot(Root(home), "LevelMode"));
            StartingGuide guide = home.guide;
            if (guide != null)
            {
                Add(() => { Page(home, "guidePage"); guide.Begin(); }, null);
                for (int i = 0; i < guide.slides.Length; i++)
                {
                    int k = i;
                    bool figure = guide.slides[k].UsesRadio;
                    Add(() => guide.Show(k), () => Shoot(Root(home), "Guide_" + (k + 1).ToString("00"), figure ? 1.05f : 0f));
                }
            }
            Add(() => home.Close(), null);
        }
        if (menu != null) Add(() => menu.gameObject.SetActive(true), () => Shoot((RectTransform)menu.transform, "Menu"));
        if (fpv != null) Add(() => fpv.Reopen(), () => Shoot(fpv.panel.GetComponent<RectTransform>(), "FPV"));
        Add(() => Activate("RadioCanvas"), () => Shoot(Rect("RadioCanvas"), "Radio"));
        Add(() => Activate("DebugCanvas"), () => Shoot(Rect("DebugCanvas"), "Debug"));
        if (howTo != null && howTo.banner != null && howTo.showBanner)
            Add(() => howTo.banner.gameObject.SetActive(true), () => Shoot(howTo.banner as RectTransform, "Banner"));
    }

    // ---------------------------------------------------------------- one level
    static void Level(int level, LevelSession session)
    {
        var runner = Find<ScenarioRunner>();
        var howTo = Find<HowToPanel>();
        var menu = Find<MainMenu>();
        var debrief = Find<DebriefPanel>();
        var view = Find<FlightView>();
        ScenarioDefinition s = null;
        foreach (ScenarioDefinition d in runner.scenarios) if (d != null && d.level == level) { s = d; break; }
        if (s == null && runner.scenarios.Length > 0) s = runner.scenarios[0];
        session.enabled = false;        // no automatic start
        runner.enabled = false;         // no step checks without SITL; messages are sent below
        var menuRect = (RectTransform)menu.transform;
        RectTransform howRect = howTo.panel.GetComponent<RectTransform>();
        var bannerRect = howTo.banner as RectTransform;
        int n = s.objectives.Length;

        Add(() => { menu.gameObject.SetActive(true); }, () => Shoot(menuRect, "Menu_Waiting"));

        // start: the runner says this while the simulator is reset
        Add(() =>
        {
            SetRunner(runner, s, RunState.Resetting, -1, "");
            Say(runner, HowToReason.Start, s.title, "Getting the aircraft ready on the pad. Keep the throttle fully down.\n\n" + s.briefing);
            OpenHowTo(howTo, debrief);
        }, () => Shoot(howRect, "Start_HowTo"));
        Add(null, () => Shoot(bannerRect, "Start_Banner"));
        Add(null, () => Shoot(menuRect, "Start_Menu"));

        for (int i = 0; i < n; i++)
        {
            int k = i;
            ScenarioObjective o = s.objectives[k];
            string tag = "Step" + (k + 1).ToString("00");
            Add(() =>
            {
                SetRunner(runner, s, RunState.Running, k, "");
                string title = "Step " + (k + 1) + " of " + n + ": " + o.title;
                Say(runner, k == 0 ? HowToReason.Start : HowToReason.Step, title, k == 0 ? s.briefing + "\n\n" + o.howTo : o.howTo);
                OpenHowTo(howTo, debrief);
            }, () => Shoot(howRect, tag + "_HowTo"));
            Add(null, () => Shoot(bannerRect, tag + "_Banner"));
            Add(null, () => Shoot(menuRect, tag + "_Menu"));
            if (s.helpEnabled && o.helpAfterSeconds > 0f)
                Add(() =>
                {
                    Say(runner, HowToReason.Stuck, "Help: " + o.title, o.howTo + (o.hint.Length > 0 ? "\n\nTip: " + o.hint : ""));
                    OpenHowTo(howTo, debrief);
                }, () => Shoot(howRect, tag + "_Help"));
        }

        ScoreResult sample = Sample(s, view);
        Add(() =>
        {
            SetRunner(runner, s, RunState.Passed, n - 1, "All steps completed.");
            Say(runner, HowToReason.Result, s.title, string.Format(
                "Passed in {0}:{1:00}. If the motors are still armed, hold the throttle fully down and the rudder fully left until they stop. Your score and the debrief are on the menu board.",
                (int)(sample.seconds / 60), (int)(sample.seconds % 60)));
            OpenHowTo(howTo, debrief);
        }, () => Shoot(howRect, "Result_Passed_HowTo"));
        Add(null, () => Shoot(bannerRect, "Result_Passed_Banner"));
        Add(null, () => Shoot(menuRect, "Result_Passed_Menu"));
        Add(() =>
        {
            howTo.Close();
            typeof(DebriefPanel).GetMethod("Show", Any).Invoke(debrief, new object[] { sample });
        }, () => Shoot(debrief.Rect, "Debrief_Passed"));
        Add(() =>
        {
            const string reason = "Crash: the aircraft tipped over.";
            SetRunner(runner, s, RunState.Failed, 0, reason);
            Say(runner, HowToReason.Result, s.title, "Not passed. " + reason +
                "\n\nIf the aircraft is still flying: SD down, SB middle (QRTL) and let it land itself, or land it yourself. Then press Restart level on the menu board.");
            OpenHowTo(howTo, debrief);
        }, () => Shoot(howRect, "Result_Failed_Example_HowTo"));
        Add(null, () => Shoot(menuRect, "Result_Failed_Example_Menu"));
        ScoreResult failed = Sample(s, view);
        failed.state = RunState.Failed;
        failed.reason = "Crash: the aircraft tipped over.";
        Add(() =>
        {
            howTo.Close();
            typeof(DebriefPanel).GetMethod("Show", Any).Invoke(debrief, new object[] { failed });
        }, () => Shoot(debrief.Rect, "Debrief_Failed_Example"));
    }

    static void SetRunner(ScenarioRunner r, ScenarioDefinition s, RunState state, int index, string reason)
    {
        typeof(ScenarioRunner).GetProperty("Active").SetValue(r, s);
        typeof(ScenarioRunner).GetProperty("State").SetValue(r, state);
        typeof(ScenarioRunner).GetProperty("ObjectiveIndex").SetValue(r, index);
        typeof(ScenarioRunner).GetProperty("Reason").SetValue(r, reason);
    }

    static void Say(ScenarioRunner r, HowToReason reason, string title, string text)
    {
        typeof(ScenarioRunner).GetMethod("Say", Any).Invoke(r, new object[] { reason, title, text });
    }

    static void OpenHowTo(HowToPanel h, DebriefPanel d)
    {
        if (d != null) d.Close();
        h.panel.SetActive(true);
    }

    // An example attempt for the debrief: every rubric item partly lost, a path through the level's step centres.
    static ScoreResult Sample(ScenarioDefinition s, FlightView view)
    {
        var r = new ScoreResult { level = s.level, scenarioId = s.id, title = s.title, state = RunState.Passed, counts = true,
                                  when = DateTime.Now.ToString("yyyy-MM-dd HH:mm") };
        float[] part = { 0.18f, 0.32f, 0.08f, 0.24f, 0f, 0.12f, 0.4f, 0.05f };
        float sumW = 0f, sum = 0f;
        foreach (ScoreItem it in s.rubric) sumW += it.weight;
        for (int i = 0; i < s.rubric.Length; i++)
        {
            ScoreItem it = s.rubric[i];
            float v = it.good + part[i % part.Length] * (it.bad - it.good);
            float sub = Mathf.Clamp01((it.bad - v) / (it.bad - it.good));
            sum += it.weight * sub;
            r.lines.Add(new ScoreLine { metric = it.metric, value = v, good = it.good, bad = it.bad, weight = it.weight, sub = sub,
                                        lost = sumW > 0f ? 100f * it.weight * (1f - sub) / sumW : 0f, valid = true });
        }
        r.score = sumW > 0f ? 100f * sum / sumW : 0f;

        float hd = (view != null ? view.takeoffHeadingDeg : 0f) * Mathf.Deg2Rad;
        Vector3 at = Vector3.zero;
        float t = 0f;
        for (int i = 0; i < s.objectives.Length; i++)
        {
            ScenarioObjective o = s.objectives[i];
            Vector3 to = at;
            if (o.kind == ObjectiveKind.HoldBox || o.kind == ObjectiveKind.Gate) to = o.center;
            else if (o.kind == ObjectiveKind.Land) to = new Vector3(o.center.x, o.center.y, 0f);
            uint mode = o.modes.Length > 0 ? (uint)o.modes[0] : 17u;
            bool fw = mode == 5;
            float seg = Mathf.Max(4f, o.holdSeconds + (to - at).magnitude / (fw ? 18f : 2.5f));
            for (float u = 0f; u < seg; u += 0.5f)
            {
                Vector3 p = Vector3.Lerp(at, to, Mathf.SmoothStep(0f, 1f, u / seg));
                r.path.Add(new PathPoint { t = t + u, east = p.x * Mathf.Sin(hd) + p.y * Mathf.Cos(hd), north = p.x * Mathf.Cos(hd) - p.y * Mathf.Sin(hd),
                                           up = p.z, airspeed = fw ? 18f : 1f, mode = mode, armed = o.kind != ObjectiveKind.Arm || u > 2f, step = i });
            }
            t += seg;
            at = to;
        }
        r.seconds = t;
        return r;
    }

    static void Add(Action setup, Action shot)
    {
        if (setup != null) steps.Add(setup);
        if (shot != null) steps.Add(shot);
    }

    static void Page(HomePage home, string field)
    {
        var page = (GameObject)typeof(HomePage).GetField(field, Any).GetValue(home);
        typeof(HomePage).GetMethod("ShowPage", Any).Invoke(home, new object[] { page });
    }

    static RectTransform Root(Component c) { return (RectTransform)c.GetComponentInParent<Canvas>(true).rootCanvas.transform; }

    static void Activate(string name)
    {
        foreach (Canvas c in Resources.FindObjectsOfTypeAll<Canvas>())
            if (c.name == name && c.gameObject.scene.IsValid()) { c.gameObject.SetActive(true); c.enabled = true; }
    }

    static RectTransform Rect(string name)
    {
        foreach (Canvas c in Resources.FindObjectsOfTypeAll<Canvas>())
            if (c.name == name && c.gameObject.scene.IsValid()) return (RectTransform)c.transform;
        return null;
    }

    // Straight-on orthographic shot of a world-space rect, other panels hidden. extraRight (metres) widens the frame
    // to the right, for the starting guide's 3D preview beside the panel.
    static bool BannerOn() { var h = UnityEngine.Object.FindFirstObjectByType<HowToPanel>(); return h != null && h.showBanner; }

    static void Shoot(RectTransform rt, string name, float extraRight = 0f)
    {
        if (rt == null || (name.EndsWith("Banner") && !rt.gameObject.activeInHierarchy && !BannerOn())) return;   // banner turned off (HowToPanel.showBanner)
        float widen = name.EndsWith("Banner") ? 1.8f : 1f;   // the banner draws past its own rect
        shotNo++;
        string file = sceneDir + "/" + shotNo.ToString("00") + "_" + name + ".png";
        if (rt == null) { Debug.LogWarning("PanelCapture: nothing to shoot for " + file); return; }
        Vector3[] c = Corners(rt);
        float w = (c[3] - c[0]).magnitude, h = (c[1] - c[0]).magnitude;
        w *= widen;
        Vector3 right = (c[3] - c[0]).normalized, up = (c[1] - c[0]).normalized, fwd = rt.forward;
        Vector3 centre = (c[0] + c[2]) * 0.5f + right * (extraRight * 0.5f);
        w += extraRight;
        float m = 0.04f * Mathf.Max(w, h);
        w += 2f * m; h += 2f * m;
        if (extraRight > 0f) h = Mathf.Max(h, w * 0.5f);
        const float back = 1.2f;
        cam.transform.SetPositionAndRotation(centre - fwd * back, Quaternion.LookRotation(fwd, up));
        cam.orthographicSize = h * 0.5f;
        cam.nearClipPlane = 0.02f;
        cam.farClipPlane = back + 0.1f;          // only the panel, not the field behind it
        int pw = Mathf.Clamp(Mathf.RoundToInt(w * PxPerMetre), 600, 3600), ph = Mathf.Clamp(Mathf.RoundToInt(h * PxPerMetre), 400, 3600);
        Canvas own = rt.GetComponentInParent<Canvas>(true);
        Canvas ownRoot = own != null ? own.rootCanvas : null;
        var hidden = new List<Canvas>();
        foreach (Canvas cv in UnityEngine.Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None))
            if (cv.isRootCanvas && cv != ownRoot && cv.enabled) { cv.enabled = false; hidden.Add(cv); }
        Render(Path.Combine(OutDir, file), pw, ph);
        foreach (Canvas cv in hidden) cv.enabled = true;
        saved.Add(file);
    }

    // World corners (bl, tl, tr, br) of the rect grown to hold every visible child graphic: some panels draw outside
    // their own rect (the banner background and text).
    static Vector3[] Corners(RectTransform rt)
    {
        Rect r = rt.rect;
        float x0 = r.xMin, x1 = r.xMax, y0 = r.yMin, y1 = r.yMax;
        var w = new Vector3[4];
        foreach (UnityEngine.UI.Graphic g in rt.GetComponentsInChildren<UnityEngine.UI.Graphic>(false))
        {
            if (!g.enabled || g.color.a <= 0.01f) continue;
            g.rectTransform.GetWorldCorners(w);
            foreach (Vector3 p in w)
            {
                Vector3 l = rt.InverseTransformPoint(p);
                x0 = Mathf.Min(x0, l.x); x1 = Mathf.Max(x1, l.x); y0 = Mathf.Min(y0, l.y); y1 = Mathf.Max(y1, l.y);
            }
        }
        return new[] { rt.TransformPoint(x0, y0, 0f), rt.TransformPoint(x0, y1, 0f), rt.TransformPoint(x1, y1, 0f), rt.TransformPoint(x1, y0, 0f) };
    }

    static void Render(string path, int w, int h)
    {
        var rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
        rt.Create();
        cam.targetTexture = rt;
        cam.aspect = (float)w / h;
        var req = new RenderPipeline.StandardRequest { destination = rt };
        if (RenderPipeline.SupportsRenderRequest(cam, req)) RenderPipeline.SubmitRenderRequest(cam, req);
        else cam.Render();
        RenderTexture prev = RenderTexture.active;
        RenderTexture.active = rt;
        var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
        tex.Apply();
        RenderTexture.active = prev;
        File.WriteAllBytes(path, tex.EncodeToPNG());
        UnityEngine.Object.Destroy(tex);
        cam.targetTexture = null;
        rt.Release();
        UnityEngine.Object.Destroy(rt);
    }
}
