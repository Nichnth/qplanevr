using System.Collections.Generic;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Debrief after a level (report chapter 3.4.5): score and result, the three metrics that lost the most points
// with their good and bad thresholds, the last five attempts of this level, and a 3D replay of the flight path
// with a slider that shows time, height, airspeed and mode. Built at runtime beside the menu board, inside the
// menu canvas, so the canvas' XR pointer raycaster also drives the slider.
public class DebriefPanel : MonoBehaviour
{
    public FlightScorer scorer;
    public ScenarioRunner runner;
    public RectTransform canvasRoot;       // MenuCanvas
    public TMP_Text styleFrom;             // the menu's status text: font and colour
    public Material material;              // TrainingUnlit, for the path line and the replay marker
    public Transform worldOrigin;          // SitlHome: the pad, x East, y Up, z North
    public Vector2 size = new Vector2(760f, 900f);
    public float gap = 30f;                // px between the menu board and the debrief
    public Color pathColor = new Color(0.1f, 0.8f, 1f);
    public Color markerColor = new Color(1f, 0.3f, 0.9f);
    public float pathWidth = 0.6f, markerSize = 2.5f;

    static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
    RectTransform panel;
    TMP_Text header, body, replayText;
    Slider slider;
    LineRenderer line;
    Transform marker;
    ScoreResult shown;

    void OnEnable()
    {
        if (scorer != null) scorer.Scored += Show;
        if (runner != null) runner.ScenarioStarted += OnRunStart;
    }

    void OnDisable()
    {
        if (scorer != null) scorer.Scored -= Show;
        if (runner != null) runner.ScenarioStarted -= OnRunStart;
    }

    void OnRunStart(ScenarioDefinition s) { Hide(); }

    void Build()
    {
        if (panel != null) return;
        var go = new GameObject("DebriefPanel", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        panel = go.GetComponent<RectTransform>();
        panel.SetParent(canvasRoot, false);
        panel.anchorMin = panel.anchorMax = new Vector2(1f, 0.5f);
        panel.pivot = new Vector2(0f, 0.5f);
        panel.anchoredPosition = new Vector2(gap, 0f);
        panel.sizeDelta = size;
        go.GetComponent<Image>().color = new Color(0.05f, 0.08f, 0.12f, 0.92f);

        header = Text("Header", 20f, 110f, 40f, FontStyles.Bold);
        body = Text("Body", 135f, 560f, 24f, FontStyles.Normal);
        replayText = Text("ReplayText", 710f, 70f, 24f, FontStyles.Normal);

        GameObject sg = DefaultControls.CreateSlider(new DefaultControls.Resources());
        sg.name = "ReplaySlider";
        var sr = sg.GetComponent<RectTransform>();
        sr.SetParent(panel, false);
        sr.anchorMin = new Vector2(0f, 1f); sr.anchorMax = new Vector2(1f, 1f); sr.pivot = new Vector2(0.5f, 1f);
        sr.offsetMin = new Vector2(40f, -840f); sr.offsetMax = new Vector2(-40f, -790f);
        slider = sg.GetComponent<Slider>();
        slider.wholeNumbers = true;
        foreach (Image im in sg.GetComponentsInChildren<Image>()) im.color = im.gameObject.name == "Handle" ? markerColor : new Color(0.6f, 0.7f, 0.8f);
        slider.onValueChanged.AddListener(OnSlider);
        panel.gameObject.SetActive(false);
    }

    TMP_Text Text(string name, float top, float height, float fontSize, FontStyles style)
    {
        var go = new GameObject(name, typeof(RectTransform));
        var rt = go.GetComponent<RectTransform>();
        rt.SetParent(panel, false);
        rt.anchorMin = new Vector2(0f, 1f); rt.anchorMax = new Vector2(1f, 1f); rt.pivot = new Vector2(0.5f, 1f);
        rt.offsetMin = new Vector2(40f, -(top + height)); rt.offsetMax = new Vector2(-40f, -top);
        var t = go.AddComponent<TextMeshProUGUI>();
        if (styleFrom != null) { t.font = styleFrom.font; t.color = styleFrom.color; }
        t.fontSize = fontSize;
        t.fontStyle = style;
        t.textWrappingMode = TextWrappingModes.Normal;
        t.raycastTarget = false;
        return t;
    }

    void Show(ScoreResult r)
    {
        Build();
        shown = r;
        panel.gameObject.SetActive(true);
        var sb = new StringBuilder();
        if (!r.counts)
        {
            header.text = r.title + "\n<size=28>Run stopped</size>";
            sb.Append(r.reason).Append("\n\nThis attempt does not count and gets no score.");
        }
        else
        {
            bool pass = r.state == RunState.Passed;
            header.text = r.title + "\n<size=30>" + (pass ? "<color=#4CE066>PASSED</color>" : "<color=#FF5A4A>NOT PASSED</color>") +
                          "   Score " + Mathf.RoundToInt(r.score) + " / 100   " + Clock(r.seconds) + "</size>";
            if (!pass) sb.Append(r.reason).Append("\n\n");
            sb.Append("<b>Top mistakes</b> (points lost)\n");
            var worst = new List<ScoreLine>(r.lines);
            worst.Sort((a, b) => b.lost.CompareTo(a.lost));
            int shownCount = 0;
            foreach (ScoreLine l in worst)
            {
                if (shownCount == 3 || l.lost < 0.05f) break;
                shownCount++;
                string unit = ScoreItem.Unit(l.metric);
                sb.Append(shownCount).Append(". ").Append(ScoreItem.Label(l.metric)).Append(": ")
                  .Append(l.valid ? l.value.ToString("0.0") + (unit.Length > 0 ? " " + unit : "") : "not reached")
                  .Append("  <color=#FF8A70>-").Append(l.lost.ToString("0.0")).Append("</color>\n")
                  .Append("    good ").Append(l.good.ToString("0.##")).Append(", bad ").Append(l.bad.ToString("0.##"))
                  .Append(unit.Length > 0 ? " " + unit : "").Append('\n');
            }
            if (shownCount == 0) sb.Append("None. Every metric reached its good threshold.\n");
        }
        sb.Append("\n<b>Last attempts at this level</b>\n");
        List<AttemptRecord> recent = FlightScorer.Recent(r.level, 5);
        if (recent.Count == 0) sb.Append("None yet.\n");
        foreach (AttemptRecord a in recent)
            sb.Append(a.when).Append("   ").Append(a.passed ? "passed" : "not passed").Append("   ")
              .Append(Mathf.RoundToInt(a.score)).Append(" / 100   ").Append(Clock(a.seconds)).Append('\n');
        body.text = sb.ToString();

        DrawPath(r.path);
        slider.minValue = 0;
        slider.maxValue = Mathf.Max(0, r.path.Count - 1);
        slider.interactable = r.path.Count > 1;
        slider.SetValueWithoutNotify(slider.maxValue);
        OnSlider(slider.maxValue);
    }

    static string Clock(float s) { return (int)(s / 60f) + ":" + ((int)(s % 60f)).ToString("00"); }

    Vector3 World(PathPoint p)
    {
        var local = new Vector3(p.east, p.up, p.north);
        return worldOrigin != null ? worldOrigin.TransformPoint(local) : local;
    }

    void DrawPath(List<PathPoint> pts)
    {
        if (line == null)
        {
            var go = new GameObject("ReplayPath");
            line = go.AddComponent<LineRenderer>();
            line.useWorldSpace = true;
            line.sharedMaterial = material;
            line.widthMultiplier = pathWidth;
            line.numCornerVertices = 2;
            var mpb = new MaterialPropertyBlock(); mpb.SetColor(BaseColor, pathColor); line.SetPropertyBlock(mpb);
            GameObject m = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            m.name = "ReplayMarker";
            Destroy(m.GetComponent<Collider>());
            m.transform.localScale = Vector3.one * markerSize;
            Renderer mr = m.GetComponent<Renderer>();
            mr.sharedMaterial = material;
            var mpb2 = new MaterialPropertyBlock(); mpb2.SetColor(BaseColor, markerColor); mr.SetPropertyBlock(mpb2);
            marker = m.transform;
        }
        line.positionCount = pts.Count;
        for (int i = 0; i < pts.Count; i++) line.SetPosition(i, World(pts[i]));
        line.gameObject.SetActive(pts.Count > 1);
        marker.gameObject.SetActive(pts.Count > 0);
    }

    void OnSlider(float v)
    {
        if (shown == null || shown.path.Count == 0) { replayText.text = "No flight path recorded."; return; }
        int i = Mathf.Clamp(Mathf.RoundToInt(v), 0, shown.path.Count - 1);
        PathPoint p = shown.path[i];
        marker.position = World(p);
        replayText.text = string.Format("Replay  {0}   height {1:F1} m   airspeed {2:F1} m/s   {3}   step {4}",
                                        Clock(p.t), p.up, p.airspeed, FlightView.ModeName(p.mode), p.step + 1);
    }

    void Hide()
    {
        if (panel != null) panel.gameObject.SetActive(false);
        if (line != null) line.gameObject.SetActive(false);
        if (marker != null) marker.gameObject.SetActive(false);
        shown = null;
    }
}
