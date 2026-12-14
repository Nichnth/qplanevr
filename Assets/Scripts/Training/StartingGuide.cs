using System;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

// The starting guide on the home page: 13 slides, from the report's table 3.4 (Figma Design-Page, starting-guide-1 to 13).
// Slides 1-6 are for reading: welcome, what a quadplane is, the six modes, then the modes two at a time.
// Slides 7-13 are hands-on: each tells the pilot what to do with the RadioMaster, the bars around the radio drawing
// follow the sticks live, and the tasks tick (struck through) as the radio meets them. Next stays grey until every
// task of the slide is done; a done slide stays unlocked. The last slide ends with Finish guide.
// Buttons: Previous / Next / Finish guide, or A / B / X on the Touch controllers while the guide is open.
// While the guide is open the rudder goes to SITL centred (RcInput.CentreYawForGuide): the arming practice only
// happens here, the real aircraft never arms.
// Built by Tools > UI > Build home page (HomePageBuilder), which fills the references below.
public class StartingGuide : MonoBehaviour
{
    public enum Check { None, Edges, Throttle, Rudder, Elevator, Aileron, Modes, Arming }
    public enum Figure { None, Bars, Modes, Cover, Pair, ModeTable }
    [Flags] public enum Lit { None = 0, Aileron = 1, Pitch = 2, Rudder = 4, Throttle = 8, All = 15 }

    [Serializable]
    public class Slide
    {
        [TextArea(2, 10)] public string instruction;
        public string[] tasks = new string[0];
        public Check check;
        public Figure figure;
        public Lit lit;                     // bars drawn white; the others are dimmed
        public Sprite radio;                // radio drawing for this slide
        public Sprite imageA, imageB;       // Pair: the two drawings
        [TextArea(2, 5)] public string captionA, captionB;   // Pair: text under each drawing (empty = the instruction runs under both)
        public bool UsesRadio { get { return figure == Figure.Bars || figure == Figure.Modes; } }
    }

    [Serializable]
    public class Bar
    {
        public RectTransform fill;          // anchored at the left (horizontal) or bottom (vertical) of the frame
        public Graphic[] parts;             // frame lines, fill and label: coloured together
        public bool vertical;
    }

    public Slide[] slides = DefaultSlides(_ => null);

    [Header("Layout (filled by the builder)")]
    public TMP_Text counter;                // "3 / 13"
    public RectTransform progressFill;
    public TMP_Text instruction, tasks, note;
    public RectTransform leftColumn;        // progress row and text; wider (and a little further left) on the reading slides
    public Vector2 columnNarrow, columnWide;        // x = left edge, y = width
    public GameObject barsFigure, modesFigure, coverFigure, pairFigure, modeTableFigure;
    public Image radioImage, modesRadio, pairA, pairB;
    public TMP_Text pairCaptionA, pairCaptionB, pairText;
    public Bar aileron, pitch, rudder, throttle;
    public TMP_Text modeLabel;
    public Image[] modeCells = new Image[6];       // index = (SD ? 3 : 0) + SB, the same order as the flight modes
    public Button prevButton, nextButton, finishButton;

    [Header("Look")]
    public Color red = new Color32(255, 160, 165, 255);        // #FFA0A5
    public Color lit = Color.white;
    public Color dim = new Color(1f, 1f, 1f, 0.25f);
    public Color cellLit = new Color32(237, 82, 90, 150);

    [Header("Checks")]
    [Tooltip("RcInput.Pitch is +1 when the elevator channel is high (stick back on ArduPilot). Untick if the bar moves the wrong way.")]
    public bool pitchHighIsStickBack = true;
    public float full = 0.85f, centre = 0.10f, hold = 0.3f, armHold = 2f;

    [Header("Touch controller buttons")]
    public InputAction prevAction = new InputAction("GuidePrevious", InputActionType.Button, "<XRController>{RightHand}/{PrimaryButton}");
    public InputAction nextAction = new InputAction("GuideNext", InputActionType.Button, "<XRController>{RightHand}/{SecondaryButton}");
    public InputAction finishAction = new InputAction("GuideFinish", InputActionType.Button, "<XRController>{LeftHand}/{PrimaryButton}");

    public static bool IsActive { get; private set; }   // HandPanelButtons leaves A and B to the guide while true
    public Action onFinish;

    public int Index { get; private set; }
    bool[] unlocked = new bool[0];
    bool[] ticked = new bool[0];
    int step;                    // sequential checks: the task being worked on
    float heldFor;               // how long the current condition has been met
    int edgesSeen;               // Edges: bit per stick direction
    int modesSeen;               // Modes: bit per mode
    int lastMode = -1;
    bool armed;                  // Arming: the practice state (never sent to SITL)

    [Header("3D preview")]
    public bool showPreview = true;         // a live copy of the quadplane beside the panel (GuidePreview)
    GuidePreview preview;
    bool previewTried;

    public const string Hi = "<color=#FFA0A5>", End = "</color>";
    static readonly string[] ModeHelp =
    {
        "Hover: holds height and position by itself.", "Hover: holds height, drifts with the wind.",
        "Plane flight: flies forward on the wing.", "Lands straight down by itself.",
        "Flies home and lands by itself.", "Hover: you hold the height yourself.",
    };
    static readonly string[] ModeNames = { "QLOITER", "QHOVER", "FBWA", "QLAND", "QRTL", "QSTABILIZE" };

    void Awake()
    {
        if (prevButton != null) prevButton.onClick.AddListener(Previous);
        if (nextButton != null) nextButton.onClick.AddListener(Next);
        if (finishButton != null) finishButton.onClick.AddListener(Finish);
    }

    void OnEnable()
    {
        IsActive = true;
        RcInput.CentreYawForGuide = true;
        prevAction.performed += OnPrev; nextAction.performed += OnNext; finishAction.performed += OnFinishPressed;
        prevAction.Enable(); nextAction.Enable(); finishAction.Enable();
    }

    void OnDisable()
    {
        IsActive = false;
        RcInput.CentreYawForGuide = false;
        if (preview != null) preview.gameObject.SetActive(false);
        prevAction.performed -= OnPrev; nextAction.performed -= OnNext; finishAction.performed -= OnFinishPressed;
        prevAction.Disable(); nextAction.Disable(); finishAction.Disable();
    }

    void OnPrev(InputAction.CallbackContext c) { Previous(); }
    void OnNext(InputAction.CallbackContext c) { Next(); }
    void OnFinishPressed(InputAction.CallbackContext c) { Finish(); }

    // Opens the guide at the first slide.
    public void Begin()
    {
        if (unlocked.Length != slides.Length) unlocked = new bool[slides.Length];
        Show(0);
    }

    public void Previous() { if (Index > 0) Show(Index - 1); }

    public void Next()
    {
        if (Index < slides.Length - 1 && unlocked[Index]) Show(Index + 1);
    }

    public void Finish() { if (onFinish != null) onFinish(); }

    public void Show(int i)
    {
        if (slides == null || slides.Length == 0) return;
        if (unlocked.Length != slides.Length) unlocked = new bool[slides.Length];
        Index = Mathf.Clamp(i, 0, slides.Length - 1);
        Slide s = slides[Index];
        ticked = new bool[s.tasks != null ? s.tasks.Length : 0];
        step = 0; heldFor = 0f; edgesSeen = 0; modesSeen = 0; armed = false;
        if (s.check == Check.None || ticked.Length == 0) unlocked[Index] = true;

        if (counter != null) counter.text = (Index + 1) + " / " + slides.Length;
        if (progressFill != null) progressFill.anchorMax = new Vector2((Index + 1f) / slides.Length, 1f);
        bool pair = s.figure == Figure.Pair, wide = pair || s.figure == Figure.ModeTable;
        bool under = pair && string.IsNullOrEmpty(s.captionA);      // the text runs under both drawings
        if (instruction != null) instruction.text = under ? "" : s.instruction;
        if (leftColumn != null)
        {
            Vector2 c = wide ? columnWide : columnNarrow;
            leftColumn.anchoredPosition = new Vector2(c.x, leftColumn.anchoredPosition.y);
            leftColumn.sizeDelta = new Vector2(c.y, leftColumn.sizeDelta.y);
        }
        if (coverFigure != null) coverFigure.SetActive(s.figure == Figure.Cover);
        if (modeTableFigure != null) modeTableFigure.SetActive(s.figure == Figure.ModeTable);
        if (pairFigure != null) pairFigure.SetActive(pair);
        if (pair)
        {
            if (pairA != null) pairA.sprite = s.imageA;
            if (pairB != null) pairB.sprite = s.imageB;
            if (pairCaptionA != null) pairCaptionA.text = s.captionA;
            if (pairCaptionB != null) pairCaptionB.text = s.captionB;
            if (pairText != null) pairText.text = under ? s.instruction : "";
        }

        if (barsFigure != null) barsFigure.SetActive(s.figure == Figure.Bars);
        if (modesFigure != null) modesFigure.SetActive(s.figure == Figure.Modes);
        if (radioImage != null && s.figure == Figure.Bars && s.radio != null) radioImage.sprite = s.radio;
        if (modesRadio != null && s.figure == Figure.Modes && s.radio != null) modesRadio.sprite = s.radio;
        Colour(aileron, (s.lit & Lit.Aileron) != 0);
        Colour(pitch, (s.lit & Lit.Pitch) != 0);
        Colour(rudder, (s.lit & Lit.Rudder) != 0);
        Colour(throttle, (s.lit & Lit.Throttle) != 0);

        if (showPreview && !previewTried && s.UsesRadio)
        {
            previewTried = true;
            Canvas c = GetComponentInParent<Canvas>();
            if (c != null) preview = GuidePreview.Create((RectTransform)c.rootCanvas.transform, instruction != null ? instruction.font : null);
        }
        if (preview != null)
        {
            preview.gameObject.SetActive(s.UsesRadio);
            preview.ResetPose();
        }
        Refresh();
    }

    // What the 3D preview's caption says: the effect of the stick the user is moving.
    string Effect(Slide s, bool ok, float ail, float up, float rud, float thr, int mode)
    {
        if (!ok) return "Move the sticks to see what the aircraft does.";
        switch (s.check)
        {
            case Check.Throttle:
                return "<b>Throttle " + Mathf.RoundToInt(thr * 100f) + "%</b>\nThe props " +
                       (thr > 0.55f ? "speed up: the aircraft " + Hi + "climbs" + End + "."
                        : thr < 0.45f ? "slow down: the aircraft " + Hi + "descends" + End + "."
                        : "hold: the aircraft " + Hi + "holds its height" + End + ".");
            case Check.Rudder:
                return rud > centre ? "<b>Rudder right</b>\nThe nose " + Hi + "turns right" + End + " (yaw), on the spot."
                     : rud < -centre ? "<b>Rudder left</b>\nThe nose " + Hi + "turns left" + End + " (yaw), on the spot."
                     : "<b>Rudder centred</b>\nThe turn stops; the nose stays where it points.";
            case Check.Elevator:
                return up > centre ? "<b>Stick forward</b>\nNose tips down: the aircraft " + Hi + "flies forward" + End + "."
                     : up < -centre ? "<b>Stick back</b>\nNose tips up: the aircraft " + Hi + "flies backwards" + End + "."
                     : "<b>Elevator centred</b>\nThe aircraft levels and stops.";
            case Check.Aileron:
                return ail > centre ? "<b>Stick right</b>\nRight wing dips: the aircraft " + Hi + "slides right" + End + "."
                     : ail < -centre ? "<b>Stick left</b>\nLeft wing dips: the aircraft " + Hi + "slides left" + End + "."
                     : "<b>Aileron centred</b>\nThe wings level and the aircraft stops.";
            case Check.Modes:
                return mode >= 0 ? "<b>" + ModeNames[mode] + "</b>\n" + ModeHelp[mode] : "";
            case Check.Arming:
                return armed ? "<b>" + Hi + "ARMED" + End + "</b> (practice)\nThe motors spin: the aircraft is live."
                             : "<b>DISARMED</b>\nThe motors are off: safe to approach.";
            default:
                string t = "<b>Throttle " + Mathf.RoundToInt(thr * 100f) + "%</b>";
                if (Mathf.Abs(rud) > centre) t += "  ·  rudder " + (rud > 0f ? "right" : "left");
                if (Mathf.Abs(up) > centre) t += "  ·  stick " + (up > 0f ? "forward" : "back");
                if (Mathf.Abs(ail) > centre) t += "  ·  aileron " + (ail > 0f ? "right" : "left");
                return t + "\nWatch how each stick moves the aircraft.";
        }
    }

    void Colour(Bar b, bool on)
    {
        if (b == null || b.parts == null) return;
        foreach (Graphic g in b.parts) if (g != null) g.color = on ? lit : dim;
    }

    void Update()
    {
        if (slides == null || slides.Length == 0) return;
        Slide s = slides[Index];
        RcInput rc = RcInput.Current;
        bool ok = rc != null && rc.isActiveAndEnabled && rc.Connected;

        float ail = ok ? rc.Roll : 0f, rud = ok ? rc.Yaw : 0f, thr = ok ? rc.Throttle01 : 0f;
        float up = ok ? (pitchHighIsStickBack ? -rc.Pitch : rc.Pitch) : 0f;
        SetBar(aileron, (ail + 1f) * 0.5f);
        SetBar(rudder, (rud + 1f) * 0.5f);
        SetBar(pitch, (up + 1f) * 0.5f);
        SetBar(throttle, thr);

        int mode = ok ? (rc.SD ? 3 : 0) + rc.SB : -1;
        if (s.figure == Figure.Modes) ShowModes(mode);

        if (ok && !unlocked[Index]) Evaluate(s.check, ail, up, rud, thr, mode);
        if (preview != null && preview.gameObject.activeSelf)
        {
            Lit show = s.check == Check.Modes ? Lit.None : s.lit;
            preview.Drive(show, ail, up, rud, thr, ok ? rc.Pitch : 0f, s.check == Check.Arming, armed,
                          Effect(s, ok, ail, up, rud, thr, mode));
        }
        Refresh();
        if (note != null)
        {
            string n = !ok && !unlocked[Index] ? "Plug in the RadioMaster to continue." : "";
            if (s.check == Check.Arming && ok) n = armed ? Hi + "ARMED" + End + " (practice only)" : "DISARMED";
            if (note.text != n) note.text = n;
        }
    }

    void SetBar(Bar b, float v01)
    {
        if (b == null || b.fill == null) return;
        v01 = Mathf.Clamp01(v01);
        b.fill.anchorMin = Vector2.zero;
        b.fill.anchorMax = b.vertical ? new Vector2(1f, v01) : new Vector2(v01, 1f);
    }

    void ShowModes(int mode)
    {
        for (int i = 0; i < modeCells.Length; i++)
            if (modeCells[i] != null) modeCells[i].color = i == mode ? cellLit : new Color(0f, 0f, 0f, 0f);
        if (modeLabel != null)
        {
            string t = Hi + "Mode:" + End + " " + (mode >= 0 ? ModeNames[mode] : "-");
            if (modeLabel.text != t) modeLabel.text = t;
        }
    }

    // A condition must stay true for `seconds` before it counts, so a flick through it does not.
    bool Held(bool cond, float seconds)
    {
        heldFor = cond ? heldFor + Time.unscaledDeltaTime : 0f;
        if (heldFor < seconds) return false;
        heldFor = 0f;
        return true;
    }

    // Sequential checks: task `step` ticks when its condition holds, then the next one is worked on.
    void Seq(bool cond, float seconds)
    {
        if (step >= ticked.Length) return;
        if (Held(cond, seconds)) { ticked[step] = true; step++; }
    }

    void Evaluate(Check c, float ail, float up, float rud, float thr, int mode)
    {
        bool mid = thr > 0.4f && thr < 0.6f;
        switch (c)
        {
            case Check.Edges:
                if (rud < -full) edgesSeen |= 1; if (rud > full) edgesSeen |= 2;
                if (thr > 0.95f) edgesSeen |= 4; if (thr < 0.05f) edgesSeen |= 8;
                if (ail < -full) edgesSeen |= 16; if (ail > full) edgesSeen |= 32;
                if (up > full) edgesSeen |= 64; if (up < -full) edgesSeen |= 128;
                if (ticked.Length > 0) ticked[0] = (edgesSeen & 15) == 15;
                if (ticked.Length > 1) ticked[1] = (edgesSeen & 240) == 240;
                break;
            case Check.Throttle:
                Seq(step == 0 ? thr > 0.95f : step == 1 ? thr < 0.05f : mid, step == 2 ? 1f : hold);
                break;
            case Check.Rudder: Seq(Sweep(rud), hold); break;
            case Check.Elevator: Seq(Sweep(up, true), hold); break;
            case Check.Aileron: Seq(Sweep(ail), hold); break;
            case Check.Modes:
                if (mode != lastMode) { heldFor = 0f; lastMode = mode; }   // each mode must be held on its own
                if (mode >= 0 && Held(true, hold)) modesSeen |= 1 << mode;
                for (int i = 0; i < 6 && i < ticked.Length; i++) ticked[i] = (modesSeen & (1 << i)) != 0;
                if (ticked.Length > 6) ticked[6] = modesSeen == 63 && mode == 0;
                break;
            case Check.Arming:
                bool low = thr < 0.05f;
                if (step == 0) Seq(low, hold);
                else if (step == 1) { Seq(low && rud > full, armHold); if (step == 2) armed = true; }
                else if (step == 2) { Seq(low && rud < -full, armHold); if (step == 3) armed = false; }
                break;
        }
        bool all = ticked.Length > 0;
        foreach (bool b in ticked) all &= b;
        if (all) unlocked[Index] = true;
    }

    // Fully one way, fully the other way, then centred (step 0, 1, 2). Elevator starts with stick up (forward).
    bool Sweep(float v, bool upFirst = false)
    {
        if (step == 0) return upFirst ? v > full : v < -full;
        if (step == 1) return upFirst ? v < -full : v > full;
        return Mathf.Abs(v) < centre;
    }

    void Refresh()
    {
        Slide s = slides[Index];
        if (tasks != null)
        {
            string t = "";
            if (s.tasks != null && s.tasks.Length > 0)
            {
                t = "<i><b>" + Hi + "Task:" + End + "</b></i>";
                for (int i = 0; i < s.tasks.Length; i++)
                {
                    bool done = unlocked[Index] || (i < ticked.Length && ticked[i]);
                    string line = (i + 1) + ". " + s.tasks[i];
                    t += "\n" + (done ? "<alpha=#66><s>" + line + "</s><alpha=#FF>" : line);
                }
                if (unlocked[Index] && s.check != Check.None) t += "\n\n" + Hi + (Index < slides.Length - 1 ? "Well done. Press Next (B)." : "You are ready. Press Finish guide (X).") + End;
            }
            if (tasks.text != t) tasks.text = t;
        }
        if (prevButton != null) prevButton.interactable = Index > 0;
        if (nextButton != null) nextButton.interactable = Index < slides.Length - 1 && unlocked[Index];
    }

    // The 13 slides of the report's table 3.4. art(name) gives the sprite Assets/UI/Guide/<name>.png.
    public static Slide[] DefaultSlides(Func<string, Sprite> art)
    {
        const string Vtol = "<color=#EAAD58><b>", Wing = "<color=#24D9CA><b>", E = "</b></color>";   // the colours of the drawings
        Sprite both = art("Radio_Both"), left = art("Radio_Left"), right = art("Radio_Right");
        return new[]
        {
            new Slide { figure = Figure.Cover,
                instruction = "<b>Welcome, pilot!</b>\nQuadplanes map land, inspect power lines and carry medicine to places that are hard to reach. " +
                              "They need operators who can fly them safely. This program trains you to be one.\n\n" +
                              "<i><b>" + Hi + "Your journey:" + End + "</b></i>\n" +
                              "1. <b>Pre-test:</b> a first mission, to see where you start.\n" +
                              "2. <b>Level 1 to 5:</b> practice, one skill at a time.\n" +
                              "3. <b>Post-test:</b> the mission again, to see how much you improved.\n\n" +
                              "First, get to know your aircraft and your radio." },
            new Slide { figure = Figure.Pair, imageA = art("Plane_Vtol"), imageB = art("Plane_Fixed"),
                instruction = "A quadplane is two aircraft in one. In " + Vtol + "VTOL flight" + E + " four lift motors carry it, so it takes off, hovers and lands " +
                              "like a drone. In " + Wing + "fixed-wing flight" + E + " the rear motor pushes it forward and the wings carry it: faster and further. " +
                              "Changing from one to the other is called <b>transition</b>." },
            new Slide { figure = Figure.ModeTable,
                instruction = "You will use six flight modes. They differ in how much the autopilot does for you. " +
                              Hi + "Filled" + End + ": the autopilot takes care of it. Empty: it is up to you." },
            new Slide { figure = Figure.Pair, imageA = art("Mode_Qloiter"), imageB = art("Mode_Qhover"),
                captionA = "<b>" + Hi + "QLOITER" + End + "</b>\nHolds position and height by itself. Let go of the sticks and it stays where it is. The easiest mode.",
                captionB = "<b>" + Hi + "QHOVER" + End + "</b>\nHolds only the height. You control where it goes, and the wind can push it away." },
            new Slide { figure = Figure.Pair, imageA = art("Mode_Qstabilize"), imageB = art("Mode_Fbwa"),
                captionA = "<b>" + Hi + "QSTABILIZE" + End + "</b> (VTOL)\nKeeps roll and pitch steady, nothing more. You control height and position yourself.",
                captionB = "<b>" + Hi + "FBWA" + End + "</b> (fixed-wing)\nKeeps roll and pitch steady and never tilts past a set limit. You control the speed." },
            new Slide { figure = Figure.Pair, imageA = art("Mode_Qland"), imageB = art("Mode_Qrtl"),
                captionA = "<b>" + Hi + "QLAND" + End + "</b>\nLands straight down, right where it is. Check that the ground below is clear.",
                captionB = "<b>" + Hi + "QRTL" + End + "</b>\nFlies back to the home point and lands. Use it when you can no longer tell which way the aircraft points." },
            new Slide { check = Check.Edges, figure = Figure.Bars, lit = Lit.All, radio = both,
                instruction = "This is your radio, the <b>RadioMaster Pocket</b>. Each stick controls two things:\n" +
                              "<b>Left:</b> throttle (up/down), rudder (left/right).\n<b>Right:</b> elevator (up/down), aileron (left/right).",
                tasks = new[] { "Move the left stick to all four edges.", "Move the right stick to all four edges." } },
            new Slide { check = Check.Throttle, figure = Figure.Bars, lit = Lit.Throttle, radio = left,
                instruction = "<b>Throttle</b> sets the motor power. In VTOL modes it makes the aircraft climb or descend. In FBWA it drives the rear motor: " +
                              "more throttle, more speed. This stick does not spring back.",
                tasks = new[] { "Throttle fully up.", "Throttle fully down.", "Throttle to the middle and let go." } },
            new Slide { check = Check.Rudder, figure = Figure.Bars, lit = Lit.Rudder, radio = left,
                instruction = "<b>Rudder</b> turns the nose left or right (yaw). In VTOL modes the aircraft turns on the spot. " +
                              "In FBWA the rudder on the tail helps to keep turns smooth.",
                tasks = new[] { "Rudder fully left.", "Rudder fully right.", "Rudder centered." } },
            new Slide { check = Check.Elevator, figure = Figure.Bars, lit = Lit.Pitch, radio = right,
                instruction = "<b>Elevator</b> tilts the nose (pitch). In VTOL modes, stick forward flies forward and stick back flies backward. " +
                              "In FBWA, stick forward lowers the nose to descend and stick back raises it to climb.",
                tasks = new[] { "Elevator forward (stick up).", "Elevator back (stick down).", "Elevator centered." } },
            new Slide { check = Check.Aileron, figure = Figure.Bars, lit = Lit.Aileron, radio = right,
                instruction = "<b>Aileron</b> tilts the aircraft left or right (roll). In VTOL modes it slides to that side. In FBWA the wings bank and the aircraft turns.",
                tasks = new[] { "Aileron fully left.", "Aileron fully right.", "Aileron centered." } },
            new Slide { check = Check.Modes, figure = Figure.Modes, radio = art("Radio_Switches"),
                instruction = "Two switches choose the flight mode. <b>SD</b> (two positions) picks the column of the table, <b>SB</b> (three positions) picks the row. " +
                              "Try every mode, then go back to QLOITER.",
                tasks = new[] { "QLOITER (SD up, SB up).", "QHOVER (SD up, SB middle).", "FBWA (SD up, SB down).",
                                "QLAND (SD down, SB up).", "QRTL (SD down, SB middle).", "QSTABILIZE (SD down, SB down).",
                                "Back to QLOITER." } },
            new Slide { check = Check.Arming, figure = Figure.Bars, lit = Lit.Rudder, radio = art("Radio_Arm"),
                instruction = "The motors only run when the aircraft is <b>armed</b>. To arm, hold the left stick in the bottom right corner " +
                              "(throttle down, rudder right) for 2 seconds. To <b>disarm</b>, hold it in the bottom left corner.",
                tasks = new[] { "Throttle fully down.", "Hold rudder right 2 s: armed.", "Hold rudder left 2 s: disarmed." } },
        };
    }
}
