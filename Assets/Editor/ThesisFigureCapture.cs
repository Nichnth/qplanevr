using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

// Renders the figures of report chapter 3.4 from the free-flight scene in Play mode, without SITL:
// scenario objects (ScenarioVisuals), the aircraft placed by hand, the how-to panel, the banner, the FPV panel
// and the debrief. Tools > Thesis > Capture chapter 3.4 figures. Output: <project>/Temp/ThesisFigures.
public static class ThesisFigureCapture
{
    const string Flag = "ThesisFigureCapture.Run";
    static string OutDir = Path.GetFullPath(Path.Combine(Application.dataPath, "../Temp/ThesisFigures"));
    const BindingFlags Any = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;

    [MenuItem("Tools/Thesis/Capture chapter 3.4 figures")]
    static void Start()
    {
        SessionState.SetBool(Flag, true);
        if (EditorApplication.isPlaying) Begin();
        else EditorApplication.isPlaying = true;
    }

    // Level 5 only (route map and pilot view). Also usable from the command line:
    // Unity.exe -batchmode -projectPath <project> -executeMethod ThesisFigureCapture.CaptureLevel5Batch
    const string OnlyKey = "ThesisFigureCapture.Only", BatchKey = "ThesisFigureCapture.Batch";

    [MenuItem("Tools/Thesis/Capture Level 5 figures")]
    static void StartLevel5()
    {
        SessionState.SetString(OnlyKey, "L5");
        Start();
    }

    public static void CaptureLevel5Batch()
    {
        SessionState.SetBool(BatchKey, true);
        UnityEditor.SceneManagement.EditorSceneManager.OpenScene("Assets/Scenes/Game.unity");
        StartLevel5();
    }

    [InitializeOnLoadMethod]
    static void Hook()
    {
        EditorApplication.playModeStateChanged += s =>
        {
            if (s == PlayModeStateChange.EnteredPlayMode && SessionState.GetBool(Flag, false)) Begin();
        };
    }

    // ---------------------------------------------------------------- state
    static List<Action> steps;
    static int stepIndex, waitUntil;
    static StringBuilder log;

    static ScenarioVisuals visuals;
    static FlightView view;
    static HowToPanel howTo;
    static FpvPanelControl fpv;
    static FpvHud hud;
    static DebriefPanel debrief;
    static Transform aircraft, head, anchor;
    static Camera main, cam;
    static readonly List<GameObject> temp = new List<GameObject>();
    static GameObject debugCanvas, radioCanvas, menuCanvas;
    static float eyeBack;

    static void Begin()
    {
        SessionState.SetBool(Flag, false);
        if (SessionState.GetString(OnlyKey, "") == "L5") OutDir = Path.GetFullPath(Path.Combine(Application.dataPath, "../ThesisFigures"));   // Temp is deleted when Unity quits
        Directory.CreateDirectory(OutDir);
        log = new StringBuilder();
        visuals = UnityEngine.Object.FindFirstObjectByType<ScenarioVisuals>(FindObjectsInactive.Include);
        view = UnityEngine.Object.FindFirstObjectByType<FlightView>(FindObjectsInactive.Include);
        howTo = UnityEngine.Object.FindFirstObjectByType<HowToPanel>(FindObjectsInactive.Include);
        fpv = UnityEngine.Object.FindFirstObjectByType<FpvPanelControl>(FindObjectsInactive.Include);
        hud = UnityEngine.Object.FindFirstObjectByType<FpvHud>(FindObjectsInactive.Include);
        debrief = UnityEngine.Object.FindFirstObjectByType<DebriefPanel>(FindObjectsInactive.Include);
        var follower = UnityEngine.Object.FindFirstObjectByType<AircraftFollower>(FindObjectsInactive.Include);
        debugCanvas = GameObject.Find("DebugCanvas");
        radioCanvas = GameObject.Find("RadioCanvas");
        menuCanvas = GameObject.Find("MenuCanvas");
        aircraft = howTo.aircraft != null ? howTo.aircraft : follower.transform;
        head = howTo.head;
        anchor = howTo.anchor;
        main = head.GetComponent<Camera>();
        if (follower != null) follower.enabled = false;
        if (hud != null) hud.enabled = false;
        howTo.enabled = false;
        foreach (Behaviour b in head.GetComponents<Behaviour>())
            if (b.GetType().Name.Contains("TrackedPoseDriver")) b.enabled = false;

        var go = new GameObject("ThesisCaptureCamera");
        cam = go.AddComponent<Camera>();
        cam.CopyFrom(main);
        cam.stereoTargetEye = StereoTargetEyeMask.None;
        cam.enabled = false;
        var ud = go.AddComponent<UniversalAdditionalCameraData>();
        var md = main.GetComponent<UniversalAdditionalCameraData>();
        ud.renderPostProcessing = md == null || md.renderPostProcessing;
        ud.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
        ud.antialiasingQuality = AntialiasingQuality.High;

        Log("aircraft " + NameOf(aircraft) + "  head " + NameOf(head) + "  anchor " + NameOf(anchor) + "  heading " + view.takeoffHeadingDeg);
        if (anchor != null) Log("anchor pos " + anchor.position + " fwd " + anchor.forward);

        steps = new List<Action>();
        bool onlyL5 = SessionState.GetString(OnlyKey, "") == "L5";
        SessionState.EraseString(OnlyKey);
        bool batch = SessionState.GetBool(BatchKey, false);
        SessionState.EraseBool(BatchKey);
        if (onlyL5)
        {
            Shot(Level5Map, "L5.png", 1800, 1500);
            Shot(Level5View, "L5view.png", 1920, 1080);
            Shot(Level3View, "L3view.png", 1920, 1080);
            Shot(Level4View, "L4view.png", 1920, 1080);
            steps.Add(() =>
            {
                File.WriteAllText(System.IO.Path.Combine(OutDir, "log.txt"), log.ToString());
                Debug.Log("ThesisFigureCapture: done, " + OutDir);
                EditorApplication.update -= Tick;
                if (batch) EditorApplication.Exit(0);
                else EditorApplication.isPlaying = false;
            });
            stepIndex = 0;
            waitUntil = Time.frameCount + 30;
            EditorApplication.update -= Tick;
            EditorApplication.update += Tick;
            return;
        }
        Shot(Level1, "L1.png", 1920, 1080);
        Shot(() => Level2(false), "L2a.png", 1920, 1080);
        Shot(() => Level2(true), "L2b.png", 1920, 1080);
        Shot(Level3, "L3.png", 1800, 1500);
        Shot(Level4, "L4.png", 1800, 1500);
        Shot(Layout, "UI.png", 1920, 1080);
        Shot(Debrief, "Debrief.png", 1140, 1350);
        Shot(DebriefPath, "DebriefPath.png", 1600, 1350);
        steps.Add(() =>
        {
            File.WriteAllText(System.IO.Path.Combine(OutDir, "log.txt"), log.ToString());
            Debug.Log("ThesisFigureCapture: done, " + OutDir);
            EditorApplication.update -= Tick;
            EditorApplication.isPlaying = false;
        });
        stepIndex = 0;
        waitUntil = Time.frameCount + 30;   // let Start() run everywhere
        EditorApplication.update -= Tick;
        EditorApplication.update += Tick;
    }

    static void Shot(Action setup, string file, int w, int h)
    {
        steps.Add(() => { Clear(); setup(); });
        steps.Add(() => Render(file, w, h));
    }

    static void Tick()
    {
        if (!EditorApplication.isPlaying) { EditorApplication.update -= Tick; return; }
        if (Time.frameCount < waitUntil) return;
        try { steps[stepIndex](); }
        catch (Exception e) { Log("step " + stepIndex + " failed: " + e); }
        stepIndex++;
        waitUntil = Time.frameCount + 12;
        if (stepIndex >= steps.Count) EditorApplication.update -= Tick;
    }

    // ---------------------------------------------------------------- helpers
    static void Log(string s) { log.AppendLine(s); Debug.Log("ThesisFigureCapture: " + s); }
    static string NameOf(Transform t) { if (t == null) return "null"; return t.parent == null ? t.name : NameOf(t.parent) + "/" + t.name; }

    static ScenarioDefinition Scenario(string id)
    {
        return AssetDatabase.LoadAssetAtPath<ScenarioDefinition>("Assets/Scenarios/" + id + ".asset");
    }

    static Quaternion Frame { get { return Quaternion.Euler(0f, view.takeoffHeadingDeg, 0f); } }
    // along, right, up (m from the pad) to world
    static Vector3 W(float along, float right, float up) { return Frame * new Vector3(right, up, along); }

    static void Build(ScenarioDefinition s, int current, float lineWidth)
    {
        visuals.lineWidth = lineWidth;
        typeof(ScenarioVisuals).GetMethod("Build", Any).Invoke(visuals, new object[] { s });
        typeof(ScenarioVisuals).GetMethod("OnStep", Any).Invoke(visuals, new object[] { current, s.objectives[Mathf.Max(0, current)] });
    }

    static List<GameObject> Items()
    {
        return (List<GameObject>)typeof(ScenarioVisuals).GetField("items", Any).GetValue(visuals);
    }

    static void PaintItem(int i, Color c)
    {
        GameObject go = Items()[i];
        if (go == null) return;
        var mpb = new MaterialPropertyBlock();
        mpb.SetColor("_BaseColor", c);
        foreach (Renderer r in go.GetComponentsInChildren<Renderer>()) r.SetPropertyBlock(mpb);
    }

    static void SetItemActive(int i, bool on) { GameObject go = Items()[i]; if (go != null) go.SetActive(on); }

    static void Clear()
    {
        foreach (GameObject g in temp) if (g != null) UnityEngine.Object.Destroy(g);
        temp.Clear();
        Transform root = (Transform)typeof(ScenarioVisuals).GetField("root", Any).GetValue(visuals);
        if (root != null) root.gameObject.SetActive(false);
        howTo.panel.SetActive(false);
        if (howTo.banner != null) howTo.banner.gameObject.SetActive(false);
        if (fpv != null) fpv.panel.SetActive(false);
        cam.orthographic = false;
        aircraft.gameObject.SetActive(true);
        eyeBack = 0f;
        if (debugCanvas != null) debugCanvas.SetActive(false);
        if (radioCanvas != null) radioCanvas.SetActive(false);
        if (menuCanvas != null) menuCanvas.SetActive(false);
    }

    static void PlaceAircraft(float along, float right, float up, float yawFromTakeoff = 0f, float pitch = 0f, float roll = 0f)
    {
        aircraft.position = W(along, right, up);
        aircraft.rotation = Quaternion.Euler(-pitch, view.takeoffHeadingDeg + yawFromTakeoff, -roll);
    }

    static Vector3 Eye()
    {
        if (anchor != null) return anchor.position + Vector3.up * 1.65f - anchor.forward * eyeBack;
        return head.position;
    }

    static void PilotView(Vector3 lookAt, float vfov)
    {
        Vector3 e = Eye();
        Vector3 d = lookAt - e; d.y = 0f;
        head.SetPositionAndRotation(e, Quaternion.LookRotation(d.normalized, Vector3.up));
        cam.transform.SetPositionAndRotation(e, Quaternion.LookRotation(d.normalized, Vector3.up));
        cam.fieldOfView = vfov;
        cam.nearClipPlane = 0.05f;
        cam.farClipPlane = 2000f;
    }

    static void CamAt(Vector3 eye, Vector3 lookAt, float vfov)
    {
        Quaternion q = Quaternion.LookRotation((lookAt - eye).normalized, Vector3.up);
        head.SetPositionAndRotation(eye, q);
        cam.transform.SetPositionAndRotation(eye, q);
        cam.fieldOfView = vfov;
        cam.nearClipPlane = 0.05f;
        cam.farClipPlane = 2000f;
    }

    // Same placement as HowToPanel.Place, settled (no smoothing), panel on the left of the pad direction.
    static Vector3 Dir(float yawOffset, float down)
    {
        float baseYaw = anchor != null ? anchor.eulerAngles.y : head.eulerAngles.y;
        return Quaternion.Euler(down, baseYaw + yawOffset, 0f) * Vector3.forward;
    }

    static void OpenHowTo(string title, string body)
    {
        howTo.titleText.text = title;
        howTo.bodyText.text = body;
        howTo.panel.SetActive(true);
        Transform t = howTo.transform;
        t.position = head.position + Dir(-howTo.sideDeg, howTo.downDeg) * howTo.distance;
        t.rotation = Quaternion.LookRotation(t.position - head.position, Vector3.up);
    }

    static void Banner(string text)
    {
        if (howTo.banner == null) return;
        howTo.banner.gameObject.SetActive(true);
        howTo.banner.position = head.position + Dir(0f, howTo.bannerDownDeg) * howTo.bannerDistance;
        howTo.banner.rotation = Quaternion.LookRotation(howTo.banner.position - head.position, Vector3.up);
        howTo.bannerText.text = text;
    }

    static void ShowFpv(string mode)
    {
        if (fpv == null) return;
        fpv.panel.SetActive(true);
        typeof(FpvPanelControl).GetField("preset", Any).SetValue(fpv, fpv.yawPresetsDeg.Length - 1);
        fpv.Place();
        if (hud != null)
        {
            if (hud.modeText != null) hud.modeText.text = mode;
            if (hud.armText != null) hud.armText.text = "ARMED";
            if (hud.batteryText != null) hud.batteryText.text = "BAT 86%";
            if (hud.bottomText != null) hud.bottomText.text = "";
            if (hud.banner != null) hud.banner.text = "";
        }
    }

    static GameObject Label(string text, Vector3 pos, Quaternion rot, float size, Color colour)
    {
        var go = new GameObject("Label " + text);
        temp.Add(go);
        var t = go.AddComponent<TextMeshPro>();
        t.text = text;
        t.fontSize = size;
        t.color = colour;
        t.alignment = TextAlignmentOptions.Center;
        t.textWrappingMode = TextWrappingModes.NoWrap;
        t.fontStyle = FontStyles.Bold;
        t.rectTransform.sizeDelta = new Vector2(200f, 20f);
        t.outlineWidth = 0.25f;
        t.outlineColor = new Color32(0, 0, 0, 255);
        go.transform.SetPositionAndRotation(pos, rot);
        return go;
    }

    static LineRenderer PathLine(Color c, float width, params Vector3[] pts)
    {
        var go = new GameObject("CapturePath");
        temp.Add(go);
        var lr = go.AddComponent<LineRenderer>();
        lr.useWorldSpace = true;
        lr.positionCount = pts.Length;
        lr.SetPositions(pts);
        lr.widthMultiplier = width;
        lr.numCornerVertices = 4;
        lr.sharedMaterial = visuals.material;
        var mpb = new MaterialPropertyBlock(); mpb.SetColor("_BaseColor", c); lr.SetPropertyBlock(mpb);
        return lr;
    }

    // Smooth route through (along, right) points at given heights.
    static Vector3[] Route(params Vector3[] arh)
    {
        var list = new List<Vector3>();
        for (int i = 0; i < arh.Length - 1; i++)
        {
            Vector3 p0 = arh[Mathf.Max(0, i - 1)], p1 = arh[i], p2 = arh[i + 1], p3 = arh[Mathf.Min(arh.Length - 1, i + 2)];
            for (int k = 0; k < 12; k++)
            {
                float t = k / 12f;
                Vector3 q = 0.5f * ((2f * p1) + (-p0 + p2) * t + (2f * p0 - 5f * p1 + 4f * p2 - p3) * t * t + (-p0 + 3f * p1 - 3f * p2 + p3) * t * t * t);
                list.Add(W(q.x, q.y, q.z));
            }
        }
        Vector3 e = arh[arh.Length - 1];
        list.Add(W(e.x, e.y, e.z));
        return list.ToArray();
    }

    static void TopDown(float centreAlong, float centreRight, float halfHeight)
    {
        cam.orthographic = true;
        cam.orthographicSize = halfHeight;
        cam.nearClipPlane = 1f;
        cam.farClipPlane = 1500f;
        Vector3 c = W(centreAlong, centreRight, 0f);
        cam.transform.SetPositionAndRotation(c + Vector3.up * 600f, Quaternion.Euler(90f, view.takeoffHeadingDeg, 0f));
    }

    static Quaternion Flat { get { return Quaternion.Euler(90f, view.takeoffHeadingDeg, 0f); } }

    static void Render(string file, int w, int h)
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
        File.WriteAllBytes(System.IO.Path.Combine(OutDir, file), tex.EncodeToPNG());
        UnityEngine.Object.Destroy(tex);
        cam.targetTexture = null;
        rt.Release();
        UnityEngine.Object.Destroy(rt);
        Log("saved " + file);
        WriteMarks(file, w, h);
    }

    static readonly List<KeyValuePair<string, Vector3>> marks = new List<KeyValuePair<string, Vector3>>();
    static void Mark(string name, Vector3 world) { marks.Add(new KeyValuePair<string, Vector3>(name, world)); }
    static void WriteMarks(string file, int w, int h)
    {
        if (marks.Count == 0) return;
        cam.aspect = (float)w / h;
        var sb = new StringBuilder();
        foreach (var m in marks)
        {
            Vector3 v = cam.WorldToViewportPoint(m.Value);
            sb.Append(m.Key).Append(';').Append(Mathf.RoundToInt(v.x * w)).Append(';').Append(Mathf.RoundToInt((1f - v.y) * h)).Append('\n');
        }
        File.WriteAllText(System.IO.Path.Combine(OutDir, System.IO.Path.ChangeExtension(file, ".marks.txt")), sb.ToString());
        marks.Clear();
    }

    static string BannerText(int step, ScenarioDefinition s, string mode, float height, float speed)
    {
        return string.Format("Step {0}/{1}: {2}\n{3}  {4}  height {5:F1} m  speed {6:F0} m/s",
            step + 1, s.objectives.Length, s.objectives[step].title, "ARMED", mode, height, speed);
    }

    // ---------------------------------------------------------------- figures
    static void Level1()
    {
        ScenarioDefinition s = Scenario("S1");
        Build(s, 1, 0.12f);
        PlaceAircraft(0.4f, -0.3f, 9.6f);
        eyeBack = 11f;
        PilotView(W(0f, 0f, 5f), 72f);
        ScenarioObjective first = s.objectives[0];
        OpenHowTo(s.title, s.briefing + "\n\n" + first.howTo);
        Banner(BannerText(1, s, "QLOITER", 9.6f, 0f));
    }

    static void Level2(bool turn)
    {
        ScenarioDefinition s = Scenario("S2");
        Color cur = visuals.current, done = visuals.done, later = visuals.later;
        if (!turn)
        {
            Build(s, 1, 0.12f);
            PaintItem(3, cur);                 // "slide back" is the same box as step 2
            PlaceAircraft(0.3f, 0.4f, 6.1f);
            eyeBack = 9f;
            PilotView(W(0f, 5f, 4f), 62f);
            Banner(BannerText(1, s, "QHOVER", 6.1f, 0f));
        }
        else
        {
            Build(s, 4, 0.12f);
            PlaceAircraft(0f, 0f, 6f, -90f);
            CamAt(W(-12f, 6f, 7f), W(0f, -12f, 5.5f), 55f);
        }
    }

    static void Level3()
    {
        ScenarioDefinition s = Scenario("S3");
        Build(s, 0, 1.2f);
        for (int i = 0; i < s.objectives.Length; i++) PaintItem(i, visuals.current);
        aircraft.gameObject.SetActive(false);
        Color path = new Color(0.1f, 0.85f, 1f), rtl = new Color(1f, 0.45f, 0.9f);
        PathLine(path, 2.2f, Route(new Vector3(0, 0, 30), new Vector3(30, 0, 32), new Vector3(110, 0, 38), new Vector3(200, 0, 40),
            new Vector3(240, 30, 40), new Vector3(220, 100, 40), new Vector3(160, 125, 40), new Vector3(100, 120, 40)));
        PathLine(rtl, 2.2f, Route(new Vector3(100, 120, 40), new Vector3(50, 70, 35), new Vector3(0, 0, 30)));
        float sz = 60f;
        Color white = Color.white;
        Label("PAD (0, 0)", W(-24f, -40f, 1f), Flat, sz, white);
        Label("Naik 30 m (QLOITER)", W(8f, -62f, 1f), Flat, sz, white);
        Label("Tiang arah, lalu pilih FBWA", W(40f, -75f, 1f), Flat, sz, white);
        Label("Zona transisi", W(100f, -45f, 1f), Flat, sz, white);
        Label("Gate A: 200 m, tinggi 40 m", W(200f, -78f, 1f), Flat, sz, white);
        Label("Belok kanan", W(256f, 70f, 1f), Flat, sz, white);
        Label("Gate B: (100 m, 120 m), 40 m", W(88f, 175f, 1f), Flat, sz, white);
        Label("QRTL kembali ke pad", W(32f, 105f, 1f), Flat, sz, rtl);
        Label("Ring pendaratan r = 15 m", W(-32f, 45f, 1f), Flat, sz, white);
        ScaleBar(-25f, 150f);
        TopDown(115f, 50f, 155f);
    }

    static void Level4()
    {
        ScenarioDefinition s = Scenario("S4");
        Build(s, 0, 1.2f);
        for (int i = 0; i < s.objectives.Length; i++) PaintItem(i, s.objectives[i].scored ? visuals.current : visuals.later);
        aircraft.gameObject.SetActive(false);
        Color prep = new Color(0.85f, 0.85f, 0.85f), scored = new Color(0.1f, 0.85f, 1f);
        PathLine(prep, 2.2f, Route(new Vector3(0, 0, 30), new Vector3(60, 0, 34), new Vector3(200, 0, 40),
            new Vector3(240, 25, 40), new Vector3(230, 70, 38), new Vector3(185, 40, 36)));
        PathLine(scored, 2.2f, Route(new Vector3(185, 40, 36), new Vector3(140, 10, 35), new Vector3(90, 0, 30),
            new Vector3(30, 0, 18), new Vector3(0, 0, 12)));
        float sz = 60f;
        Color white = Color.white;
        Label("PAD", W(-2f, 22f, 1f), Flat, sz, white);
        Label("Persiapan, tidak dinilai", W(205f, 130f, 1f), Flat, sz, prep);
        Label("Gate A: 200 m", W(203f, -55f, 1f), Flat, sz, white);
        Label("Belokan balik", W(262f, 70f, 1f), Flat, sz, white);
        Label("Gerbang pendekatan:", W(146f, -122f, 1f), Flat, sz, white);
        Label("140 m, tinggi 35 m", W(134f, -122f, 1f), Flat, sz, white);
        Label("Zona back-transition", W(96f, -122f, 1f), Flat, sz, white);
        Label("(30 m sampai 150 m)", W(84f, -122f, 1f), Flat, sz, white);
        Label("Kotak di atas pad: 12 m", W(8f, -60f, 1f), Flat, sz, white);
        Label("Lingkaran pendaratan r = 3 m", W(-18f, -60f, 1f), Flat, sz, white);
        Label("Bagian yang dinilai", W(125f, 115f, 1f), Flat, sz, scored);
        ScaleBar(-25f, 120f);
        TopDown(115f, 20f, 155f);
    }

    static void Level5Map()
    {
        ScenarioDefinition s = Scenario("S5");
        Build(s, 0, 1.2f);
        for (int i = 0; i < s.objectives.Length; i++) PaintItem(i, visuals.current);
        aircraft.gameObject.SetActive(false);
        Color fbwa = new Color(0.25f, 0.95f, 0.55f), vtol = new Color(0.1f, 0.85f, 1f);
        PathLine(fbwa, 2.2f, Route(new Vector3(0, 0, 30), new Vector3(60, 0, 34), new Vector3(200, 0, 40),
            new Vector3(240, 25, 40), new Vector3(230, 70, 38), new Vector3(185, 40, 36), new Vector3(140, 10, 35)));
        PathLine(vtol, 2.2f, Route(new Vector3(140, 10, 35), new Vector3(90, 0, 30),
            new Vector3(30, 0, 18), new Vector3(0, 0, 12)));
        float sz = 60f;
        Color white = Color.white;
        Label("PAD", W(-2f, 22f, 1f), Flat, sz, white);
        Label("Naik 10 m, hover QHOVER,", W(-14f, 75f, 1f), Flat, sz, white);
        Label("lalu naik 30 m", W(-26f, 75f, 1f), Flat, sz, white);
        Label("Gate A: 200 m, tinggi 40 m", W(203f, -85f, 1f), Flat, sz, white);
        Label("Belokan balik", W(262f, 70f, 1f), Flat, sz, white);
        Label("Gerbang pendekatan:", W(146f, -122f, 1f), Flat, sz, white);
        Label("140 m, tinggi 35 m", W(134f, -122f, 1f), Flat, sz, white);
        Label("Zona back-transition", W(96f, -122f, 1f), Flat, sz, white);
        Label("(30 m sampai 150 m)", W(84f, -122f, 1f), Flat, sz, white);
        Label("Kotak di atas pad: 12 m", W(8f, -60f, 1f), Flat, sz, white);
        Label("Lingkaran pendaratan r = 3 m", W(-18f, -60f, 1f), Flat, sz, white);
        Label("FBWA", W(150f, 130f, 1f), Flat, sz, fbwa);
        Label("QLOITER / QHOVER", W(60f, 108f, 1f), Flat, sz, vtol);
        ScaleBar(-25f, 120f);
        TopDown(115f, 20f, 155f);
    }

    static void Level5View()
    {
        StepView("S5", 2, () => PlaceAircraft(0.3f, -0.2f, 10.2f), W(0f, 0f, 7f), 11f);
    }

    // Level 3, step 5: fixed-wing flight in FBWA towards Gate A (200 m along, 40 m up).
    static void Level3View()
    {
        StepView("S3", 4, () => PlaceAircraft(42f, 1f, 31f, 0f, 3f, 0f), W(150f, 0f, 0f), 0f);
    }

    // Level 4, step 7: back-transition in QLOITER inside the zone, slowing down towards the pad.
    static void Level4View()
    {
        StepView("S4", 6, () => PlaceAircraft(32f, 2f, 17f, 180f, 6f, 0f), W(150f, 0f, 0f), 0f);
    }

    // Pilot view during one step, as in the game: the step objects, the aircraft, and the step card on the 3D radio.
    static void StepView(string id, int step, Action place, Vector3 lookAt, float back)
    {
        ScenarioDefinition s = Scenario(id);
        Build(s, step, 0.12f);
        place();
        eyeBack = back;
        PilotView(lookAt, 72f);
        ScenarioObjective o = s.objectives[step];
        GameObject homeCanvas = GameObject.Find("HomeCanvas");
        if (homeCanvas != null) homeCanvas.SetActive(false);
        // The step card on the 3D radio, as in the game: the radio low in front of the eyes, the card standing on it.
        var hr = UnityEngine.Object.FindFirstObjectByType<HandheldRadio>(FindObjectsInactive.Include);
        if (hr == null) { Log("no HandheldRadio"); return; }
        hr.gameObject.SetActive(true);
        var cues = hr.GetComponent<RadioCues>();
        cues.Build();
        hr.enabled = false;
        cues.enabled = false;
        Quaternion body = Quaternion.Euler(0f, head.eulerAngles.y, 0f);
        hr.transform.SetPositionAndRotation(head.position + body * new Vector3(0f, -hr.down, hr.distance), body * Quaternion.Euler(-hr.tiltDeg, 0f, 0f));
        foreach (string f in new[] { "leftCue", "rightCue", "sbCue", "sdCue" })
        {
            object cue = typeof(RadioCues).GetField(f, Any).GetValue(cues);
            if (cue != null) ((GameObject)cue.GetType().GetField("go").GetValue(cue)).SetActive(false);
        }
        var card = (RectTransform)typeof(RadioCues).GetField("card", Any).GetValue(cues);
        ((TextMeshProUGUI)typeof(RadioCues).GetField("cardTitle", Any).GetValue(cues)).text = "Step " + (step + 1) + " of " + s.objectives.Length + ": " + o.title;
        ((TextMeshProUGUI)typeof(RadioCues).GetField("cardBody", Any).GetValue(cues)).text = o.howTo.Trim();
        card.gameObject.SetActive(true);
        card.rotation = Quaternion.LookRotation(card.position - head.position, Vector3.up);
    }

    static void ScaleBar(float along, float right)
    {
        PathLine(Color.white, 1.5f, W(along, right, 1f), W(along, right + 50f, 1f));
        PathLine(Color.white, 1.5f, W(along - 3f, right, 1f), W(along + 3f, right, 1f));
        PathLine(Color.white, 1.5f, W(along - 3f, right + 50f, 1f), W(along + 3f, right + 50f, 1f));
        Label("50 m", W(along + 8f, right + 25f, 1f), Flat, 60f, Color.white);
    }

    static void Layout()
    {
        ScenarioDefinition s = Scenario("S2");
        Build(s, 1, 0.12f);
        PaintItem(3, visuals.current);
        PlaceAircraft(0.3f, 0.4f, 6.1f);
        PilotView(W(0f, 0f, 4f), 70f);
        OpenHowTo(s.objectives[1].title, s.objectives[1].howTo + (s.objectives[1].hint.Length > 0 ? "\n\nTip: " + s.objectives[1].hint : ""));
        Banner(BannerText(1, s, "QHOVER", 6.1f, 0f));
        ShowFpv("QHOVER");
        Mark("panel", howTo.transform.position);
        Mark("banner", howTo.banner.position);
        Mark("fpv", fpv.panel.transform.position);
        Mark("aircraft", aircraft.position);
        Mark("box", W(0f, 0f, 6f + 1.5f));
        Mark("pad", W(0f, 0f, 0f));
    }

    // ---------------------------------------------------------------- debrief (illustrative attempt)
    static ScoreResult sample;

    static ScoreResult Sample()
    {
        ScenarioDefinition s = Scenario("S1");
        var r = new ScoreResult { level = 1, scenarioId = s.id, title = s.title, state = RunState.Passed, counts = true, seconds = 52f, when = "contoh" };
        var values = new Dictionary<ScoreMetric, float>
        {
            { ScoreMetric.TimeToAltitude, 14.2f }, { ScoreMetric.TakeoffOvershoot, 1.4f }, { ScoreMetric.TakeoffDrift, 2.1f },
            { ScoreMetric.StickSmoothness, 1.3f }, { ScoreMetric.LimitViolations, 0f },
        };
        float sumW = 0f, sum = 0f;
        foreach (ScoreItem it in s.rubric) sumW += it.weight;
        foreach (ScoreItem it in s.rubric)
        {
            float v = values.ContainsKey(it.metric) ? values[it.metric] : it.good;
            float sub = Mathf.Clamp01((it.bad - v) / (it.bad - it.good));
            sum += it.weight * sub;
            r.lines.Add(new ScoreLine { metric = it.metric, value = v, good = it.good, bad = it.bad, weight = it.weight, sub = sub,
                                        lost = 100f * it.weight * (1f - sub) / sumW, valid = true });
        }
        r.score = 100f * sum / sumW;
        // path: arm, climb to ~10.4 m with drift, hold, QLAND, touchdown, disarm (east, north, up)
        float hd = view.takeoffHeadingDeg * Mathf.Deg2Rad;
        for (float t = 0f; t <= 52f; t += 0.5f)
        {
            float up, a, rr; uint mode = 19; int step;
            if (t < 4f) { up = 0f; step = 0; }
            else if (t < 18f) { float k = (t - 4f) / 14f; up = 10.4f * Mathf.SmoothStep(0f, 1f, k) + 1.4f * Mathf.Sin(k * Mathf.PI) * k; step = 1; }
            else if (t < 32f) { up = 10.4f - 0.4f * (t - 18f) / 14f + 0.25f * Mathf.Sin(t); step = 1; }
            else if (t < 34f) { up = 10f; step = 2; mode = 20; }
            else if (t < 48f) { up = Mathf.Max(0f, 10f * (1f - (t - 34f) / 14f)); step = 3; mode = 20; }
            else { up = 0f; step = 4; mode = 20; }
            float drift = Mathf.Clamp01((t - 4f) / 20f);
            a = 1.2f * drift + 0.3f * Mathf.Sin(t * 0.4f);
            rr = -1.6f * drift + 0.4f * Mathf.Cos(t * 0.3f);
            if (t >= 34f) { a *= 1f - (t - 34f) / 30f; rr *= 1f - (t - 34f) / 30f; }
            float east = a * Mathf.Sin(hd) + rr * Mathf.Cos(hd);
            float north = a * Mathf.Cos(hd) - rr * Mathf.Sin(hd);
            r.path.Add(new PathPoint { t = t, east = east, north = north, up = up, airspeed = 0.8f, mode = mode, armed = t > 2f && t < 50f, step = step });
        }
        return r;
    }

    static void Debrief()
    {
        if (menuCanvas != null) menuCanvas.SetActive(true);
        sample = Sample();
        typeof(DebriefPanel).GetMethod("Show", Any).Invoke(debrief, new object[] { sample });
        var slider = (UnityEngine.UI.Slider)typeof(DebriefPanel).GetField("slider", Any).GetValue(debrief);
        slider.value = Mathf.Round(slider.maxValue * 0.45f);
        var panel = (RectTransform)typeof(DebriefPanel).GetField("panel", Any).GetValue(debrief);
        var c = new Vector3[4];
        panel.GetWorldCorners(c);
        Vector3 centre = (c[0] + c[2]) * 0.5f;
        float hgt = (c[1] - c[0]).magnitude;
        cam.fieldOfView = 30f;
        float d = hgt * 0.5f / Mathf.Tan(15f * Mathf.Deg2Rad) * 1.06f;
        Vector3 fwd = panel.forward;
        cam.transform.SetPositionAndRotation(centre - fwd * d, Quaternion.LookRotation(fwd, panel.up));
        cam.nearClipPlane = 0.01f;
        Log("debrief score " + sample.score.ToString("F1"));
    }

    static void DebriefPath()
    {
        // the debrief from the step before is still shown (path line and replay marker in the world)
        var line = (LineRenderer)typeof(DebriefPanel).GetField("line", Any).GetValue(debrief);
        if (line != null) line.widthMultiplier = 0.2f;
        var marker = (Transform)typeof(DebriefPanel).GetField("marker", Any).GetValue(debrief);
        if (marker != null) marker.localScale = Vector3.one * 0.9f;
        CamAt(W(-16f, 13f, 8f), W(0f, 0f, 5f), 45f);
        aircraft.gameObject.SetActive(false);
        Transform tr = (Transform)typeof(ScenarioVisuals).GetField("root", Any).GetValue(visuals);
        if (tr != null) tr.gameObject.SetActive(false);
    }
}
