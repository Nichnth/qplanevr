using System;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

// The starting guide on the home page (Figma Design-Page, frames starting-guide-1 to 8).
// Part 1 (slides 1-8) is hands-on: each slide tells the pilot what to do with the RadioMaster, the bars around the
// radio drawing follow the sticks live, and the tasks tick (struck through) as the radio meets them. Next stays grey
// until every task of the slide is done; a done slide stays unlocked. Part 2 (first flight) is text only for now.
// Buttons: Previous / Next / Finish guide, or A / B / X on the Touch controllers while the guide is open.
// While the guide is open the rudder goes to SITL centred (RcInput.CentreYawForGuide): the arming practice only
// happens here, the real aircraft never arms.
// Built by Tools > UI > Build home page (HomePageBuilder), which fills the references below.
public class StartingGuide : MonoBehaviour
{
    public enum Check { None, Edges, Throttle, Rudder, Elevator, Aileron, Targets, Modes, Arming }
    public enum Figure { None, Bars, Modes }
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
        public Sprite image;                // optional picture for a text-only slide (Part 2)
    }

    [Serializable]
    public class Bar
    {
        public RectTransform fill;          // anchored at the left (horizontal) or bottom (vertical) of the frame
        public Graphic[] parts;             // frame lines, fill and label: coloured together
        public bool vertical;
        public RectTransform target;        // red mark for the both-sticks slide (inactive when unused)
    }

    public Slide[] slides = DefaultSlides(null, null, null, null, null);

    [Header("Layout (filled by the builder)")]
    public TMP_Text counter;                // "3 / 15"
    public RectTransform progressFill;
    public TMP_Text instruction, tasks, note;
    public GameObject barsFigure, modesFigure;
    public Image radioImage, modesRadio, picture;
    public Bar aileron, pitch, rudder, throttle;
    public TMP_Text modeLabel;
    public Image[] modeCells = new Image[6];       // index = (SD ? 3 : 0) + SB, the same order as the flight modes
    public Button prevButton, nextButton, finishButton;

    [Header("Look")]
    public Color red = new Color32(237, 82, 90, 255);        // #ED525A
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

    public const string Hi = "<color=#ED525A>", End = "</color>";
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
        if (instruction != null) instruction.text = s.instruction;

        if (barsFigure != null) barsFigure.SetActive(s.figure == Figure.Bars);
        if (modesFigure != null) modesFigure.SetActive(s.figure == Figure.Modes);
        if (radioImage != null && s.figure == Figure.Bars && s.radio != null) radioImage.sprite = s.radio;
        if (modesRadio != null && s.figure == Figure.Modes && s.radio != null) modesRadio.sprite = s.radio;
        if (picture != null)
        {
            picture.sprite = s.image;
            picture.gameObject.SetActive(s.figure == Figure.None && s.image != null);
        }
        Colour(aileron, (s.lit & Lit.Aileron) != 0);
        Colour(pitch, (s.lit & Lit.Pitch) != 0);
        Colour(rudder, (s.lit & Lit.Rudder) != 0);
        Colour(throttle, (s.lit & Lit.Throttle) != 0);
        foreach (Bar b in new[] { aileron, pitch, rudder, throttle })
            if (b != null && b.target != null) b.target.gameObject.SetActive(false);

        if (showPreview && !previewTried)
        {
            previewTried = true;
            Canvas c = GetComponentInParent<Canvas>();
            if (c != null) preview = GuidePreview.Create((RectTransform)c.rootCanvas.transform, instruction != null ? instruction.font : null);
        }
        if (preview != null)
        {
            preview.gameObject.SetActive(s.figure != Figure.None);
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
            case Check.Targets:
                ShowTargets();
                bool t = step == 0 ? mid && up > 0.7f
                       : step == 1 ? rud > 0.7f && ail < -0.7f
                       : mid && Mathf.Abs(ail) < 0.15f && Mathf.Abs(up) < 0.15f && Mathf.Abs(rud) < 0.15f;
                Seq(t, 0.5f);
                if (step >= ticked.Length) ShowTargets();
                break;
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

    // Red marks on the bars for the current target of the both-sticks slide.
    void ShowTargets()
    {
        Mark(throttle, step == 0 || step == 2 ? 0.5f : -1f);
        Mark(pitch, step == 0 ? 1f : step == 2 ? 0.5f : -1f);
        Mark(rudder, step == 1 ? 1f : step == 2 ? 0.5f : -1f);
        Mark(aileron, step == 1 ? 0f : step == 2 ? 0.5f : -1f);
    }

    void Mark(Bar b, float v01)
    {
        if (b == null || b.target == null) return;
        bool on = v01 >= 0f && step < ticked.Length;
        b.target.gameObject.SetActive(on);
        if (!on) return;
        b.target.anchorMin = b.vertical ? new Vector2(0f, v01) : new Vector2(v01, 0f);
        b.target.anchorMax = b.vertical ? new Vector2(1f, v01) : new Vector2(v01, 1f);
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
                if (unlocked[Index] && s.check != Check.None) t += "\n\n" + Hi + "Well done. Press Next (B)." + End;
            }
            if (tasks.text != t) tasks.text = t;
        }
        if (prevButton != null) prevButton.interactable = Index > 0;
        if (nextButton != null) nextButton.interactable = Index < slides.Length - 1 && unlocked[Index];
    }

    // Part 1 follows the Figma frames starting-guide-1 to 8; Part 2 keeps the first-flight text until it is redone.
    public static Slide[] DefaultSlides(Sprite both, Sprite left, Sprite right, Sprite arm, Sprite switches)
    {
        return new[]
        {
            new Slide { check = Check.Edges, figure = Figure.Bars, lit = Lit.All, radio = both,
                instruction = "This is the RadioMaster Pocket. It has two sticks, and each stick moves in two directions:\nup/down and left/right.",
                tasks = new[] { "Move the left stick to all four edges.", "Move the right stick to all four edges." } },
            new Slide { check = Check.Throttle, figure = Figure.Bars, lit = Lit.Throttle, radio = left,
                instruction = "Throttle sets the power. Push the left stick fully up, then pull it fully down. Notice it does not spring back.",
                tasks = new[] { "Throttle fully up.", "Throttle fully down.", "Throttle to the middle and let go." } },
            new Slide { check = Check.Rudder, figure = Figure.Bars, lit = Lit.Rudder, radio = left,
                instruction = "Rudder turns the nose. Push the left stick fully left, then fully right, then let it come back to the center.",
                tasks = new[] { "Rudder fully left.", "Rudder fully right.", "Rudder centered." } },
            new Slide { check = Check.Elevator, figure = Figure.Bars, lit = Lit.Pitch, radio = right,
                instruction = "Elevator tilts the nose. Push the right stick fully forward, then pull it fully back, then let it center.",
                tasks = new[] { "Elevator forward (stick up).", "Elevator back (stick down).", "Elevator centered." } },
            new Slide { check = Check.Aileron, figure = Figure.Bars, lit = Lit.Aileron, radio = right,
                instruction = "Aileron tilts the wings. Push the right stick fully left, then fully right, then let it center.",
                tasks = new[] { "Aileron fully left.", "Aileron fully right.", "Aileron centered." } },
            new Slide { check = Check.Targets, figure = Figure.Bars, lit = Lit.All, radio = both,
                instruction = "Pilots use both sticks at once. Follow the targets: move each bar to its red mark.",
                tasks = new[] { "Target 1: throttle middle, right stick forward.", "Target 2: rudder right, right stick left.",
                                "Target 3: both sticks centered, throttle middle." } },
            new Slide { check = Check.Modes, figure = Figure.Modes, radio = switches,
                instruction = "SD chooses fly (up) or recover (down). SB picks one of three modes in each. Try every mode, then come back to SD up, SB up: QLOITER, the easiest mode.",
                tasks = new[] { "QLOITER (SD up, SB up).", "QHOVER (SD up, SB middle).", "FBWA (SD up, SB down).",
                                "QLAND (SD down, SB up).", "QRTL (SD down, SB middle).", "QSTABILIZE (SD down, SB down).",
                                "Back to QLOITER." } },
            new Slide { check = Check.Arming, figure = Figure.Bars, lit = Lit.Rudder, radio = arm,
                instruction = "The motors only spin when the aircraft is armed. Throttle fully down, then hold the left stick fully right for 2 seconds to arm. Then hold it fully left for 2 seconds to disarm.",
                tasks = new[] { "Throttle fully down.", "Hold rudder right 2 s: armed.", "Hold rudder left 2 s: disarmed." } },

            new Slide { instruction = "<b>First flight: get ready</b>\n\n" +
                "1. Check the menu board says " + Hi + "SIMULATOR: connected" + End + ".\n" +
                "2. Set " + Hi + "SD up" + End + " and " + Hi + "SB up" + End + ": QLOITER, the easiest mode.\n" +
                "3. Throttle " + Hi + "fully down" + End + ".\n" +
                "4. Stand behind the aircraft so its nose points away from you: then left is left and right is right." },
            new Slide { instruction = "<b>Step 1: arm</b>\n\n" +
                "Throttle fully down, hold rudder fully right for about 2 seconds.\n\n" +
                "Let go of the rudder when the board shows " + Hi + "ARMED" + End + ".\n\n" +
                "Nothing happens? Check the throttle is all the way down and the mode is QLOITER." },
            new Slide { instruction = "<b>Step 2: take off</b>\n\n" +
                "Raise the throttle slowly " + Hi + "above the middle" + End + ". The aircraft lifts off and climbs.\n\n" +
                "At about 5 metres bring the throttle " + Hi + "back to the middle" + End + ": it stops and holds that height.\n\n" +
                "Keep the right stick centred while you climb." },
            new Slide { instruction = "<b>Step 3: hover and turn</b>\n\n" +
                "Hands off the right stick: in QLOITER the aircraft holds its place by itself.\n\n" +
                "Give a little rudder to turn the nose, then let go. Turn it all the way round and back.\n\n" +
                "Small, slow inputs. Watch the aircraft, not the sticks." },
            new Slide { instruction = "<b>Step 4: move around</b>\n\n" +
                "Push the right stick a little " + Hi + "forward" + End + ": the aircraft flies forward. Let go: it stops.\n\n" +
                "Try backwards, left and right the same way.\n\n" +
                "When the nose points at you, left and right are swapped: turn it back with the rudder if that confuses you." },
            new Slide { instruction = "<b>Step 5: land</b>\n\n" +
                "Fly back over the pad and let go of the right stick.\n\n" +
                "Lower the throttle " + Hi + "a little below the middle" + End + ": the aircraft comes down slowly. " +
                "Or switch " + Hi + "SD down, SB up" + End + " (QLAND) and it lands by itself.\n\n" +
                "On the ground: throttle fully down, then rudder left for 2 seconds to disarm." },
            new Slide { instruction = "<b>If something goes wrong</b>\n\n" +
                Hi + "Lost or scared?" + End + " Switch SD down, SB middle (QRTL): the aircraft flies home and lands by itself.\n\n" +
                "Going down too fast? Throttle back to the middle.\n\n" +
                "Ready for more? Press Finish guide and choose " + Hi + "Level mode" + End + ": level 1 starts with this flight." },
        };
    }
}
