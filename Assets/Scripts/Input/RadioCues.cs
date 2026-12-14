using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Red arrows on the 3D RadioMaster (HandheldRadio) that show what to do with the sticks and switches for the
// current level step, with a short label ("ARM: hold right 2 s", "Climb", "Turn right"...).
//   Left stick:  up/down = throttle, left/right = rudder.   Right stick: up/down = forward/back, left/right = roll.
//   SB (left shoulder) and SD (right shoulder): an arrow towards the antenna = up, towards you = down.
// The cue is worked out every frame from the step (ScenarioRunner) and the aircraft (FlightView); nothing shows
// outside a running level. Added to the radio by HandheldRadio.
// Above the radio's top edge a step card stands facing the eyes: "Step 2 of 5: ..." and what to do, so the step
// is read where the hands and the arrows are, without looking to a side panel. Tips (after the step's help time)
// and warnings are added under it.
public class RadioCues : MonoBehaviour
{
    public float above = 0.034f;          // m above the radio face (just over the stick caps)
    public float arrowMm = 30f;
    public Vector3 sbPos = new Vector3(-0.062f, 0.014f, 0.036f), sdPos = new Vector3(0.062f, 0.014f, 0.036f);   // shoulder switches
    public float cardWidthMm = 170f, cardGapM = 0.012f;   // step card above the top edge
    public static bool Preview;
    public static Transform FaceTarget;   // editor preview render: the card faces this camera instead of the main one           // Tools > Radio > Preview step arrows: sample cues on every part, for checking
    static readonly Color Red = new Color32(255, 160, 165, 255);

    HandheldRadio radio;
    ScenarioRunner runner;
    FlightView view;
    Cue leftCue, rightCue, sbCue, sdCue;
    static Sprite arrowSprite;
    float nextFind;

    // step card
    RectTransform card;
    TextMeshProUGUI cardTitle, cardBody;
    LevelSession session;
    ScenarioRunner hooked;
    int stuckStep = -1;
    string warning = ""; float warningUntil;

    class Cue
    {
        public GameObject go;
        public RectTransform arrow;
        public Image arrowImg;
        public TextMeshProUGUI label;
        public bool pulse;
        public float arrowLen;
        public Vector2 labelAt;             // fixed label place (mm); zero = beyond the arrow head
    }

    void Start() { Build(); }

    public void Build()
    {
        if (leftCue != null) return;
        radio = GetComponent<HandheldRadio>();
        TMP_FontAsset font = null;
        foreach (ClosablePanel p in FindObjectsByType<ClosablePanel>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (p.theme != null && p.theme.bodyFont != null) { font = p.theme.bodyFont; break; }
        Vector3 l = radio.leftGimbal != null ? radio.leftGimbal.localPosition : new Vector3(-0.041f, 0f, 0f);
        Vector3 r = radio.rightGimbal != null ? radio.rightGimbal.localPosition : new Vector3(0.041f, 0f, 0f);
        // stick labels sit just below the stick (towards you) so they never cover the arrow; switch labels to the outside
        leftCue = Make("LeftStickCue", new Vector3(l.x, above, l.z), font, arrowMm, new Vector2(0f, -30f));
        rightCue = Make("RightStickCue", new Vector3(r.x, above, r.z), font, arrowMm, new Vector2(0f, -30f));
        sbCue = Make("SBCue", sbPos, font, 18f, new Vector2(-30f, 0f));
        sdCue = Make("SDCue", sdPos, font, 18f, new Vector2(30f, 0f));
        MakeCard();
    }

    // ---- step card

    void MakeCard()
    {
        UiTheme theme = null;
        foreach (ClosablePanel p in FindObjectsByType<ClosablePanel>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (p.theme != null) { theme = p.theme; break; }

        // top edge of the radio (towards the antenna), from the meshes
        float topZ = 0.07f, faceY = 0.01f;
        bool any = false;
        foreach (MeshFilter mf in GetComponentsInChildren<MeshFilter>(true))
        {
            if (mf.sharedMesh == null) continue;
            Bounds b = mf.sharedMesh.bounds;
            for (int i = 0; i < 8; i++)
            {
                Vector3 c = b.center + Vector3.Scale(b.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                Vector3 p = transform.InverseTransformPoint(mf.transform.TransformPoint(c));
                if (!any) { topZ = p.z; faceY = p.y; any = true; }
                topZ = Mathf.Max(topZ, p.z); faceY = Mathf.Max(faceY, p.y);
            }
        }

        var go = new GameObject("StepCard", typeof(RectTransform));
        go.transform.SetParent(transform, false);
        var canvas = go.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.WorldSpace;
        canvas.sortingOrder = 55;
        card = (RectTransform)go.transform;
        card.localScale = Vector3.one * 0.001f;                        // 1 unit = 1 mm
        card.localPosition = new Vector3(0f, faceY, topZ + cardGapM);
        card.pivot = new Vector2(0.5f, 0f);                            // grows upwards from the radio
        card.sizeDelta = new Vector2(cardWidthMm, 40f);

        var bg = go.AddComponent<Image>();
        if (theme != null && theme.panelSprite != null) { bg.sprite = theme.panelSprite; bg.type = Image.Type.Sliced; bg.pixelsPerUnitMultiplier = 12f; }
        else bg.color = new Color32(51, 52, 51, 235);
        bg.raycastTarget = false;
        var lay = go.AddComponent<VerticalLayoutGroup>();
        lay.padding = new RectOffset(6, 6, 5, 6);
        lay.spacing = 2f;
        lay.childControlWidth = lay.childControlHeight = true;
        lay.childForceExpandWidth = true; lay.childForceExpandHeight = false;
        var fit = go.AddComponent<ContentSizeFitter>();
        fit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        cardTitle = CardText("Title", theme != null ? theme.titleFont : null, 7.5f, TextAlignmentOptions.Center);
        cardBody = CardText("Body", theme != null ? theme.bodyFont : null, 6.2f, TextAlignmentOptions.TopLeft);
        go.SetActive(false);
    }

    TextMeshProUGUI CardText(string name, TMP_FontAsset font, float size, TextAlignmentOptions align)
    {
        var tx = new GameObject(name, typeof(RectTransform)).AddComponent<TextMeshProUGUI>();
        tx.transform.SetParent(card, false);
        if (font != null) tx.font = font;
        tx.fontSize = size;
        tx.color = Color.white;
        tx.alignment = align;
        tx.textWrappingMode = TextWrappingModes.Normal;
        tx.raycastTarget = false;
        return tx;
    }

    void OnDestroy() { if (hooked != null) hooked.HowTo -= OnHowTo; }

    void OnHowTo(HowToReason reason, string title, string text)
    {
        if (reason == HowToReason.Stuck && hooked != null) stuckStep = hooked.ObjectiveIndex;
        else if (reason == HowToReason.Warning) { warning = text; warningUntil = Time.unscaledTime + 8f; }
        else if (reason == HowToReason.Start || reason == HowToReason.Step) { stuckStep = -1; warning = ""; }
    }

    void Card()
    {
        if (card == null) return;
        if (runner != hooked)
        {
            if (hooked != null) hooked.HowTo -= OnHowTo;
            hooked = runner;
            if (hooked != null) hooked.HowTo += OnHowTo;
        }
        string title = "", body = "";
        if (Preview)
        {
            title = "Step 1 of 5: Arm the motors";
            body = "Pull the throttle (left stick) fully down, then hold it right for 2 seconds. The lift motors start to spin slowly.";
        }
        else if (CrashRecovery.Instance != null && CrashRecovery.Instance.Busy)
        {
            title = "Crashed: returning to the pad";
            body = CrashRecovery.Instance.Cause + "\n" + CrashRecovery.Instance.Status;
        }
        else if (runner != null && runner.State == RunState.Running && runner.CurrentObjective != null)
        {
            ScenarioObjective o = runner.CurrentObjective;
            title = "Step " + (runner.ObjectiveIndex + 1) + " of " + runner.Active.objectives.Length + ": " + o.title;
            body = o.howTo.Trim();
            if (stuckStep == runner.ObjectiveIndex && o.hint.Length > 0) body += "\n<color=#F6C35B>Tip: " + o.hint.Trim() + "</color>";
        }
        else if (runner != null && runner.State == RunState.Resetting)
        {
            title = "Getting ready";
            body = "Preparing the aircraft on the pad. Keep the throttle fully down.";
        }
        else if (runner != null && runner.State == RunState.Idle && session != null && session.level > 0)
        {
            title = "Waiting for the simulator";
            body = "The level starts by itself when SITL is connected.";
        }
        if (title.Length > 0 && Time.unscaledTime < warningUntil && warning.Length > 0)
            body += "\n<color=#FFA0A5><b>" + warning + "</b></color>";

        bool on = title.Length > 0;
        if (card.gameObject.activeSelf != on) card.gameObject.SetActive(on);
        if (!on) return;
        if (cardTitle.text != title) cardTitle.text = title;
        if (cardBody.text != body) cardBody.text = body;

        Transform eye = FaceTarget != null ? FaceTarget : Camera.main != null ? Camera.main.transform : null;
        if (eye != null)                                               // stands up, facing the eyes
        {
            Vector3 d = card.position - eye.position;
            if (d.sqrMagnitude > 1e-4f) card.rotation = Quaternion.LookRotation(d, Vector3.up);
        }
    }

    // A small canvas lying on the radio face (readable from above, its top towards the antenna): arrow and label.
    Cue Make(string name, Vector3 localPos, TMP_FontAsset font, float len, Vector2 labelAt)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(transform, false);
        var canvas = go.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.WorldSpace;
        canvas.sortingOrder = 60;
        var rt = (RectTransform)go.transform;
        rt.sizeDelta = new Vector2(10f, 10f);
        rt.localScale = Vector3.one * 0.001f;                          // 1 unit = 1 mm
        rt.localPosition = localPos;
        rt.localRotation = Quaternion.LookRotation(Vector3.down, Vector3.forward);

        var a = new GameObject("Arrow", typeof(RectTransform)).AddComponent<Image>();
        a.transform.SetParent(rt, false);
        a.sprite = ArrowSprite();
        a.color = Red;
        a.raycastTarget = false;
        a.rectTransform.pivot = new Vector2(0.5f, 0f);                 // turns about its tail, at the stick
        a.rectTransform.sizeDelta = new Vector2(len * 0.6f, len);

        var tx = new GameObject("Label", typeof(RectTransform)).AddComponent<TextMeshProUGUI>();
        tx.transform.SetParent(rt, false);
        if (font != null) tx.font = font;
        tx.fontSize = 6.5f;
        tx.fontStyle = FontStyles.Bold;
        tx.color = Color.white;
        tx.alignment = TextAlignmentOptions.Center;
        tx.textWrappingMode = labelAt.x == 0f ? TextWrappingModes.Normal : TextWrappingModes.NoWrap;   // under a stick: two lines at most
        tx.lineSpacing = -15f;
        tx.raycastTarget = false;
        tx.rectTransform.sizeDelta = new Vector2(labelAt.x == 0f ? 58f : 60f, 18f);
        tx.outlineWidth = 0.25f;
        tx.outlineColor = new Color32(30, 30, 30, 255);
        go.SetActive(false);
        return new Cue { go = go, arrow = a.rectTransform, arrowImg = a, label = tx, arrowLen = len, labelAt = labelAt };
    }

    void Update() { Tick(); }

    public void Tick()
    {
        if (leftCue == null) return;
        if ((runner == null || view == null) && Time.unscaledTime >= nextFind)
        {
            nextFind = Time.unscaledTime + 1f;
            runner = FindFirstObjectByType<ScenarioRunner>();
            view = FindFirstObjectByType<FlightView>();
            session = FindFirstObjectByType<LevelSession>();
        }
        Card();
        Vector2 ls = Vector2.zero, rs = Vector2.zero; string lt = "", rtxt = "", sbt = "", sdt = "";
        int sbDir = 0, sdDir = 0; bool lHold = false;
        if (Preview)
        {
            ls = Vector2.right; lt = "ARM: hold right 2 s"; lHold = true;
            rs = new Vector2(0.4f, 1f); rtxt = "Fly to the marker";
            sbDir = 1; sbt = "SB up"; sdDir = -1; sdt = "SD down";
        }
        else if (runner != null && view != null && runner.State == RunState.Running && runner.CurrentObjective != null)
            Work(runner.CurrentObjective, view.Current, ref ls, ref lt, ref lHold, ref rs, ref rtxt, ref sbDir, ref sbt, ref sdDir, ref sdt);
        Show(leftCue, ls, lt, lHold);
        Show(rightCue, rs, rtxt, false);
        Show(sbCue, new Vector2(0f, sbDir), sbt, false);
        Show(sdCue, new Vector2(0f, sdDir), sdt, false);
    }

    void Show(Cue c, Vector2 dir, string text, bool pulse)
    {
        bool on = dir.sqrMagnitude > 0.01f && text.Length > 0;
        if (c.go.activeSelf != on) c.go.SetActive(on);
        if (!on) return;
        dir.Normalize();
        float ang = Mathf.Atan2(-dir.x, dir.y) * Mathf.Rad2Deg;         // 0 = towards the antenna, + = to the left
        c.arrow.localRotation = Quaternion.Euler(0f, 0f, ang);
        c.arrow.anchoredPosition = dir * 4f;                            // starts just off the cap centre
        c.label.rectTransform.anchoredPosition = c.labelAt != Vector2.zero ? c.labelAt : dir * (c.arrowLen + 12f);
        c.label.alignment = c.labelAt.x < 0f ? TextAlignmentOptions.MidlineRight : c.labelAt.x > 0f ? TextAlignmentOptions.MidlineLeft : TextAlignmentOptions.Center;
        c.label.rectTransform.pivot = new Vector2(c.labelAt.x < 0f ? 1f : c.labelAt.x > 0f ? 0f : 0.5f, 0.5f);
        if (c.label.text != text) c.label.text = text;
        float a = pulse ? 0.55f + 0.45f * Mathf.Abs(Mathf.Sin(Time.unscaledTime * 4f)) : 1f;
        c.arrowImg.color = new Color(Red.r, Red.g, Red.b, a);
    }

    // ---- what the step needs now

    static readonly int[] ModeNum = { 19, 18, 5, 20, 21, 17 };   // QLOITER, QHOVER, FBWA, QLAND, QRTL, QSTABILIZE
    static readonly string[] SbName = { "up", "middle", "down" };

    void Work(ScenarioObjective o, FlightSample f, ref Vector2 ls, ref string lt, ref bool lHold, ref Vector2 rs, ref string rt,
              ref int sbDir, ref string sbt, ref int sdDir, ref string sdt)
    {
        RcInput rc = RcInput.Current;
        bool rcOk = rc != null && rc.Connected;
        float thr = rcOk ? rc.Throttle01 : 0.5f;
        bool airborne = f.armed && !f.onGround;

        // Flight mode first: SB and SD towards the first allowed mode.
        bool modeOk = o.modes == null || o.modes.Length == 0 || System.Array.IndexOf(o.modes, (int)f.mode) >= 0;
        if (!modeOk && f.linkUp)
        {
            int slot = System.Array.IndexOf(ModeNum, o.modes[0]);
            if (slot >= 0)
            {
                bool sdDown = slot >= 3; int sb = slot % 3;
                int curSb = rcOk ? rc.SB : -1; bool curSd = rcOk && rc.SD;
                if (!rcOk || curSd != sdDown) { sdDir = sdDown ? -1 : 1; sdt = "SD " + (sdDown ? "down" : "up"); }
                if (!rcOk || curSb != sb) { sbDir = sb < curSb || (!rcOk && sb == 0) ? 1 : -1; sbt = "SB " + SbName[sb]; }
                if (sdDir != 0 || sbDir != 0) return;            // switch first, then the sticks
            }
        }

        switch (o.kind)
        {
            case ObjectiveKind.Arm:
                if (f.armed) return;
                if (thr > 0.05f) { ls = Vector2.down; lt = "Throttle fully down"; }
                else { ls = Vector2.right; lt = "ARM: hold right 2 s"; lHold = true; }
                return;
            case ObjectiveKind.Disarm:
                if (!f.armed) return;
                if (airborne) { ls = Vector2.down; lt = "Descend"; return; }
                if (thr > 0.05f) { ls = Vector2.down; lt = "Throttle fully down"; }
                else { ls = Vector2.left; lt = "DISARM: hold left 2 s"; lHold = true; }
                return;
            case ObjectiveKind.Transition:
                if (!f.fixedWing) { ls = Vector2.up; lt = "Throttle up for speed"; }
                return;
            case ObjectiveKind.Heading:
            {
                if (!airborne) { if (f.armed) { ls = Vector2.up; lt = "Throttle up: take off"; } return; }
                float err = Mathf.DeltaAngle(f.yawDeg, view.takeoffHeadingDeg + o.value);
                if (Mathf.Abs(err) > o.tolerance * 0.5f) { ls = new Vector2(Mathf.Sign(err), 0f); lt = err > 0f ? "Turn right" : "Turn left"; }
                return;
            }
            case ObjectiveKind.Mode:
                return;
        }

        // HoldBox, Gate, Land: height with the throttle, position with the right stick.
        if (!f.armed) return;
        if (!airborne)
        {
            if (o.kind != ObjectiveKind.Land) { ls = Vector2.up; lt = "Throttle up: take off"; }
            return;
        }
        Vector3 c = o.center, h = o.halfSize;
        if (o.kind == ObjectiveKind.Land) { ls = Vector2.down; lt = "Throttle a little below middle"; }
        else
        {
            float dz = c.z - f.up;
            if (dz > h.z * 0.5f) { ls = Vector2.up; lt = "Climb"; }
            else if (dz < -h.z * 0.5f) { ls = Vector2.down; lt = "Descend"; }
        }
        float dA = c.x - f.along, dR = c.y - f.right;
        float reach = o.kind == ObjectiveKind.Land ? Mathf.Max(1f, o.value * 0.5f) : Mathf.Max(1f, Mathf.Min(h.x, h.y) * 0.5f);
        if (dA * dA + dR * dR < reach * reach) return;
        float rel = Mathf.DeltaAngle(view.takeoffHeadingDeg, f.yawDeg) * Mathf.Deg2Rad;   // nose from the take-off line
        float fwd = dA * Mathf.Cos(rel) + dR * Mathf.Sin(rel);
        float side = -dA * Mathf.Sin(rel) + dR * Mathf.Cos(rel);
        if (f.fixedWing)
        {
            float turn = Mathf.Atan2(side, fwd) * Mathf.Rad2Deg;
            if (Mathf.Abs(turn) > 15f) { rs = new Vector2(Mathf.Sign(turn), 0f); rt = turn > 0f ? "Bank right" : "Bank left"; }
            return;
        }
        rs = new Vector2(side, fwd);
        rt = "Fly to the marker";
    }

    static Sprite ArrowSprite()
    {
        if (arrowSprite != null) return arrowSprite;
        const int W = 48, H = 80;
        var tex = new Texture2D(W, H, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
        var px = new Color32[W * H];
        for (int y = 0; y < H; y++)
            for (int x = 0; x < W; x++)
            {
                float cx = Mathf.Abs(x + 0.5f - W * 0.5f);
                float yy = y + 0.5f;
                float a;
                if (yy > H * 0.55f) a = Mathf.Clamp01((W * 0.5f) * (H - yy) / (H * 0.45f) - cx + 0.5f);   // head
                else a = Mathf.Clamp01(W * 0.17f - cx + 0.5f);                                            // shaft
                px[y * W + x] = new Color32(255, 255, 255, (byte)(a * 255f));
            }
        tex.SetPixels32(px);
        tex.Apply();
        arrowSprite = Sprite.Create(tex, new Rect(0, 0, W, H), new Vector2(0.5f, 0f), 100f);
        return arrowSprite;
    }
}
