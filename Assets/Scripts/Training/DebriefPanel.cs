using System.Collections.Generic;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Debrief after a level (report chapter 3.4.5): score and result, the three metrics that lost the most points
// with their good and bad thresholds, the last five attempts of this level, and a 3D replay of the flight path
// with a slider that shows time, height, airspeed and mode. Built at runtime beside the menu board, inside the
// menu canvas, so the canvas' XR pointer raycaster also drives the slider.
// The panel grows with its text (FitPanelHeight) and has a close X (ClosablePanel). The runner's end-of-level
// advice ("if the aircraft is still flying...") is shown here; the how-to panel stays closed so it does not cover it.
public class DebriefPanel : MonoBehaviour, IClosable
{
    public FlightScorer scorer;
    public ScenarioRunner runner;
    public RectTransform canvasRoot;       // MenuCanvas
    public TMP_Text styleFrom;             // the menu's status text: font and colour
    public Material material;              // TrainingUnlit, for the path line and the replay marker
    public Transform worldOrigin;          // SitlHome: the pad, x East, y Up, z North
    public UiTheme theme;                  // optional: the Figma panel look (fonts, panel sprite, colours)
    public HowToPanel howTo;               // closed while the debrief is shown
    public float minHeight = 700f, maxHeight = 1400f;
    public Vector2 size = new Vector2(760f, 900f);
    public float gap = 30f;                // px between the menu board and the debrief
    public Color pathColor = new Color(0.1f, 0.8f, 1f);
    public Color markerColor = new Color(1f, 0.3f, 0.9f);
    public float pathWidth = 0.6f, markerSize = 2.5f;

    static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
    RectTransform panel;
    TMP_Text header, resultText, body, replayText;
    Slider slider;
    LineRenderer line;
    Transform marker;
    ScoreResult shown;
    string advice = "";                    // the runner's result text for this attempt

    void OnEnable()
    {
        if (scorer != null) scorer.Scored += Show;
        if (runner != null) { runner.ScenarioStarted += OnRunStart; runner.HowTo += OnHowTo; }
    }

    void OnDisable()
    {
        if (scorer != null) scorer.Scored -= Show;
        if (runner != null) { runner.ScenarioStarted -= OnRunStart; runner.HowTo -= OnHowTo; }
    }

    void OnRunStart(ScenarioDefinition s) { advice = ""; Hide(); }

    // The runner says the result after the scorer has scored, so the text is added to a debrief that is already shown.
    void OnHowTo(HowToReason reason, string title, string text)
    {
        if (reason != HowToReason.Result) return;
        advice = text.Replace(" Your score and the debrief are on the menu board.", "");
        if (shown != null) Render();
    }

    public bool IsOpen { get { return panel != null && panel.gameObject.activeSelf; } }
    public RectTransform Rect { get { return panel; } }
    public void Close() { if (panel != null) panel.gameObject.SetActive(false); }   // keeps the replay path in the field
    public void Reopen() { if (shown != null) { panel.gameObject.SetActive(true); if (howTo != null) howTo.Close(); } }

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
        var bg = go.GetComponent<Image>();
        if (theme != null && theme.panelSprite != null) { bg.sprite = theme.panelSprite; bg.type = Image.Type.Sliced; bg.color = Color.white; }
        else bg.color = new Color(0.05f, 0.08f, 0.12f, 0.92f);

        bool themed = theme != null;
        header = Text("Header", 30f, 70f, themed ? theme.Px(theme.titleSizePx) : 40f, themed ? FontStyles.UpperCase : FontStyles.Bold,
                      themed ? theme.titleFont : null);
        header.alignment = TextAlignmentOptions.Center;
        header.rectTransform.offsetMin = new Vector2(74f, -100f); header.rectTransform.offsetMax = new Vector2(-74f, -30f);   // clear of the close X
        if (themed)
        {
            header.enableAutoSizing = true; header.fontSizeMin = 24f; header.fontSizeMax = theme.Px(theme.titleSizePx);
            header.textWrappingMode = TextWrappingModes.NoWrap;
            var tt = header.gameObject.AddComponent<TwoToneText>();
            tt.lowerTint = theme.titleLowerTint; tt.lowerAmount = theme.titleLowerAmount; tt.split = theme.splitAboveBaseline;
        }
        resultText = Text("Result", 100f, 40f, 30f, FontStyles.Normal, null);
        resultText.alignment = TextAlignmentOptions.Center;
        // Body between the header and the replay area; the panel height follows it.
        body = Text("Body", 150f, 10f, 24f, FontStyles.Normal, null);
        body.rectTransform.anchorMin = Vector2.zero; body.rectTransform.anchorMax = Vector2.one;
        body.rectTransform.offsetMin = new Vector2(40f, 170f); body.rectTransform.offsetMax = new Vector2(-40f, -150f);
        replayText = Text("ReplayText", 0f, 70f, 24f, FontStyles.Normal, null);
        Bottom(replayText.rectTransform, 90f, 70f);

        GameObject sg = DefaultControls.CreateSlider(new DefaultControls.Resources());
        sg.name = "ReplaySlider";
        var sr = sg.GetComponent<RectTransform>();
        sr.SetParent(panel, false);
        Bottom(sr, 30f, 50f);
        slider = sg.GetComponent<Slider>();
        slider.wholeNumbers = true;
        Color handle = theme != null ? theme.button : markerColor;
        Color track = theme != null ? theme.panelBorder : new Color(0.6f, 0.7f, 0.8f);
        foreach (Image im in sg.GetComponentsInChildren<Image>()) im.color = im.gameObject.name == "Handle" ? handle : track;
        slider.onValueChanged.AddListener(OnSlider);

        var fit = go.AddComponent<FitPanelHeight>();
        fit.panel = panel; fit.text = body;
        fit.minHeight = minHeight; fit.maxHeight = maxHeight; fit.fontSize = 24f; fit.minFontSize = 18f;
        var close = go.AddComponent<ClosablePanel>();
        close.theme = theme; close.owner = this;
        panel.gameObject.SetActive(false);
    }

    static void Bottom(RectTransform rt, float bottom, float height)
    {
        rt.anchorMin = new Vector2(0f, 0f); rt.anchorMax = new Vector2(1f, 0f); rt.pivot = new Vector2(0.5f, 0f);
        rt.offsetMin = new Vector2(40f, bottom); rt.offsetMax = new Vector2(-40f, bottom + height);
    }

    TMP_Text Text(string name, float top, float height, float fontSize, FontStyles style, TMP_FontAsset font)
    {
        var go = new GameObject(name, typeof(RectTransform));
        var rt = go.GetComponent<RectTransform>();
        rt.SetParent(panel, false);
        rt.anchorMin = new Vector2(0f, 1f); rt.anchorMax = new Vector2(1f, 1f); rt.pivot = new Vector2(0.5f, 1f);
        rt.offsetMin = new Vector2(40f, -(top + height)); rt.offsetMax = new Vector2(-40f, -top);
        var t = go.AddComponent<TextMeshProUGUI>();
        if (styleFrom != null) { t.font = styleFrom.font; t.color = styleFrom.color; }
        if (font != null) t.font = font;
        else if (theme != null && theme.bodyFont != null) t.font = theme.bodyFont;
        if (theme != null) t.color = theme.text;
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
        if (howTo != null) howTo.Close();
        Render();
        DrawPath(r.path);
        slider.minValue = 0;
        slider.maxValue = Mathf.Max(0, r.path.Count - 1);
        slider.interactable = r.path.Count > 1;
        slider.SetValueWithoutNotify(slider.maxValue);
        OnSlider(slider.maxValue);
    }

    void Render()
    {
        ScoreResult r = shown;
        var sb = new StringBuilder();
        if (!r.counts)
        {
            TitleFit.Set(header, r.title, 10f);
            resultText.text = "Run stopped";
            sb.Append(advice.Length > 0 ? advice : r.reason).Append("\n\nThis attempt does not count and gets no score.\n");
        }
        else
        {
            bool pass = r.state == RunState.Passed;
            TitleFit.Set(header, r.title, 10f);
            resultText.text = (pass ? "<color=#4CE066>PASSED</color>" : "<color=#FFA0A5>NOT PASSED</color>") +
                              "   Score " + Mathf.RoundToInt(r.score) + " / 100   " + Clock(r.seconds);
            if (advice.Length > 0) sb.Append(advice).Append("\n\n");
            else if (!pass) sb.Append(r.reason).Append("\n\n");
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
                  .Append("  <color=#FFB3A0>-").Append(l.lost.ToString("0.0")).Append("</color>\n")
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
