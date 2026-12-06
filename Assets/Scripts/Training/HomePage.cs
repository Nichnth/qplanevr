using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// The home page: the first panel after the game starts, in the free-flight scene (Game.unity), where the menu
// board normally is. Three pages on one panel:
//  - Main: the QPLANEVR logo, a short line of text, and Free flight / Level mode / Starting guide / Exit game.
//  - Level mode: the five levels (locked ones say which level to pass first) and Back.
//  - Starting guide: slides (Previous / Next / Finish guide): the radio controls and what each does to the
//    aircraft, then a first flight step by step. Slides can carry an image (set in the Inspector).
// While the home page is open the menu board is hidden. "Free flight" closes the home page and shows the board.
// The board (and each level scene's board) has a Home button that comes back here.
// Built by Tools > UI > Build home page. Level scenes are copies of Game.unity, so there it switches itself off.
public class HomePage : MonoBehaviour
{
    public LevelSession session;
    public ScenarioRunner runner;
    public GameObject menuBoard;            // MenuCanvas
    public GameObject mainPage, levelsPage, guidePage;
    public Button freeFlightButton, levelModeButton, guideButton, exitButton, levelsBackButton;
    public Transform levelList;             // has a Vertical Layout Group
    public Button levelButtonTemplate;      // inactive template inside levelList
    public TMP_Text guideText;

    // Set before a scene load: open the home page when the free-flight scene starts. True when the game starts.
    public static bool ShowOnLoad = true;
    static HomePage current;

    readonly List<Button> levelButtons = new List<Button>();
    float nextRefresh;

    public bool IsOpen { get { return gameObject.activeSelf; } }

    // One slide of the starting guide. Add a picture to any slide in the Inspector (Guide Slides > Image);
    // without one the text uses the whole slide.
    [Serializable]
    public class GuideSlide
    {
        public string title;
        [TextArea(3, 12)] public string body;
        public Sprite image;
    }

    [Header("Starting guide")]
    public TMP_Text guideSlideTitle;         // "3 / 14  Throttle"
    public Image guideImage;                 // hidden on slides without an image
    public Button guidePrevButton, guideNextButton, guideFinishButton;
    public GuideSlide[] guideSlides = DefaultSlides();
    int slide;

    const string Hi = "<color=#ED525A>", End = "</color>";

    // The radio first (each control and what it does to the aircraft), then a first flight step by step.
    public static GuideSlide[] DefaultSlides()
    {
        return new[]
        {
            new GuideSlide { title = "Meet your radio", body =
                "You fly with the " + Hi + "RadioMaster Pocket" + End + " in Mode 2: two sticks and four switches.\n\n" +
                "Left stick: " + Hi + "throttle" + End + " (up / down) and " + Hi + "rudder" + End + " (left / right).\n" +
                "Right stick: " + Hi + "elevator" + End + " (up / down) and " + Hi + "aileron" + End + " (left / right).\n" +
                "Switches " + Hi + "SB" + End + " and " + Hi + "SD" + End + " choose the flight mode.\n\n" +
                "Hold the radio with both thumbs resting on the sticks." },
            new GuideSlide { title = "Throttle: left stick up / down", body =
                "Throttle sets how much the aircraft climbs.\n\n" +
                Hi + "Hover modes" + End + " (QLOITER, QHOVER): stick in the middle holds the height, above the middle " +
                "climbs, below the middle descends.\n\n" +
                Hi + "Plane mode" + End + " (FBWA): throttle sets the pusher motor, so the airspeed.\n\n" +
                "The throttle stick does not spring back: it stays where you leave it." },
            new GuideSlide { title = "Rudder: left stick left / right", body =
                "Rudder turns the nose (yaw).\n\n" +
                Hi + "Hover" + End + ": the aircraft turns on the spot, left or right. Let go and it stops turning.\n\n" +
                Hi + "Plane" + End + ": rudder only helps a turn; the turning itself is done with the aileron.\n\n" +
                "Rudder is also how you arm and disarm the motors (see Arming)." },
            new GuideSlide { title = "Elevator: right stick up / down", body =
                "Elevator tilts the nose (pitch).\n\n" +
                Hi + "Hover" + End + ": push forward and the aircraft tilts forward and flies forward. " +
                "Pull back and it flies backwards. Let go and it slows down.\n\n" +
                Hi + "Plane" + End + ": pull back to climb, push forward to dive." },
            new GuideSlide { title = "Aileron: right stick left / right", body =
                "Aileron tilts the wings (roll).\n\n" +
                Hi + "Hover" + End + ": the aircraft leans and slides sideways, left or right.\n\n" +
                Hi + "Plane" + End + ": the aircraft banks and turns. Centre the stick to stop the bank, " +
                "push the other way to level the wings." },
            new GuideSlide { title = "Flight modes: SD and SB", body =
                Hi + "SD up" + End + " (fly):\n" +
                "  SB up  QLOITER: hover, holds height and position (easiest)\n" +
                "  SB middle  QHOVER: hover, holds height only\n" +
                "  SB down  FBWA: plane flight\n\n" +
                Hi + "SD down" + End + " (recover):\n" +
                "  SB up  QLAND: lands straight down\n" +
                "  SB middle  QRTL: flies home and lands\n" +
                "  SB down  QSTABILIZE: hover, you hold the height yourself" },
            new GuideSlide { title = "Arming and disarming", body =
                "The motors only spin when the aircraft is " + Hi + "armed" + End + ".\n\n" +
                Hi + "Arm" + End + ": throttle fully down, then hold rudder fully " + Hi + "right" + End + " for about 2 seconds.\n\n" +
                Hi + "Disarm" + End + " (on the ground only): throttle fully down, hold rudder fully " + Hi + "left" + End +
                " for about 2 seconds.\n\n" +
                "The menu board shows ARMED or DISARMED." },
            new GuideSlide { title = "First flight: get ready", body =
                "1. Check the menu board says " + Hi + "SIMULATOR: connected" + End + ".\n" +
                "2. Set " + Hi + "SD up" + End + " and " + Hi + "SB up" + End + ": QLOITER, the easiest mode.\n" +
                "3. Throttle " + Hi + "fully down" + End + ".\n" +
                "4. Stand behind the aircraft so its nose points away from you: then left is left and right is right." },
            new GuideSlide { title = "Step 1: arm", body =
                "Throttle fully down, hold rudder fully right for about 2 seconds.\n\n" +
                "Let go of the rudder when the board shows " + Hi + "ARMED" + End + ".\n\n" +
                "Nothing happens? Check the throttle is all the way down and the mode is QLOITER." },
            new GuideSlide { title = "Step 2: take off", body =
                "Raise the throttle slowly " + Hi + "above the middle" + End + ". The aircraft lifts off and climbs.\n\n" +
                "At about 5 metres bring the throttle " + Hi + "back to the middle" + End + ": it stops and holds that height.\n\n" +
                "Keep the right stick centred while you climb." },
            new GuideSlide { title = "Step 3: hover and turn", body =
                "Hands off the right stick: in QLOITER the aircraft holds its place by itself.\n\n" +
                "Give a little rudder to turn the nose, then let go. Turn it all the way round and back.\n\n" +
                "Small, slow inputs. Watch the aircraft, not the sticks." },
            new GuideSlide { title = "Step 4: move around", body =
                "Push the right stick a little " + Hi + "forward" + End + ": the aircraft flies forward. Let go: it stops.\n\n" +
                "Try backwards, left and right the same way.\n\n" +
                "When the nose points at you, left and right are swapped: turn it back with the rudder if that confuses you." },
            new GuideSlide { title = "Step 5: land", body =
                "Fly back over the pad and let go of the right stick.\n\n" +
                "Lower the throttle " + Hi + "a little below the middle" + End + ": the aircraft comes down slowly. " +
                "Or switch " + Hi + "SD down, SB up" + End + " (QLAND) and it lands by itself.\n\n" +
                "On the ground: throttle fully down, then rudder left for 2 seconds to disarm." },
            new GuideSlide { title = "If something goes wrong", body =
                Hi + "Lost or scared?" + End + " Switch SD down, SB middle (QRTL): the aircraft flies home and lands by itself.\n\n" +
                "Going down too fast? Throttle back to the middle.\n\n" +
                "Ready for more? Press Finish guide and choose " + Hi + "Level mode" + End + ": level 1 starts with this flight." },
        };
    }

    void Awake()
    {
        if (session != null && session.level != 0) { gameObject.SetActive(false); return; }
        current = this;
    }

    void OnDestroy() { if (current == this) current = null; }

    void Start()
    {
        if (session != null && session.level != 0) return;
        if (levelButtonTemplate != null)
        {
            for (int i = 1; i <= LevelSession.LevelCount; i++)
            {
                int lvl = i;
                Button b = Instantiate(levelButtonTemplate, levelList);
                b.gameObject.SetActive(true);
                b.onClick.AddListener(() => { ShowOnLoad = false; if (session != null) session.Load(lvl); });
                levelButtons.Add(b);
            }
            levelButtonTemplate.gameObject.SetActive(false);
        }
        Wire(freeFlightButton, FreeFlight);
        Wire(levelModeButton, () => ShowPage(levelsPage));
        Wire(guideButton, () => { ShowPage(guidePage); ShowSlide(0); });
        Wire(exitButton, Exit);
        Wire(levelsBackButton, () => ShowPage(mainPage));
        Wire(guidePrevButton, () => ShowSlide(slide - 1));
        Wire(guideNextButton, () => ShowSlide(slide + 1));
        Wire(guideFinishButton, () => ShowPage(mainPage));

        if (ShowOnLoad) Open();
        else Close();
    }

    static void Wire(Button b, UnityEngine.Events.UnityAction a) { if (b != null) b.onClick.AddListener(a); }

    void ShowPage(GameObject page)
    {
        if (mainPage != null) mainPage.SetActive(page == mainPage);
        if (levelsPage != null) levelsPage.SetActive(page == levelsPage);
        if (guidePage != null) guidePage.SetActive(page == guidePage);
        nextRefresh = 0f;
    }

    void ShowSlide(int i)
    {
        if (guideSlides == null || guideSlides.Length == 0) return;
        slide = Mathf.Clamp(i, 0, guideSlides.Length - 1);
        GuideSlide s = guideSlides[slide];
        if (guideSlideTitle != null) guideSlideTitle.text = (slide + 1) + " / " + guideSlides.Length + "   " + s.title;
        if (guideText != null) guideText.text = s.body;
        if (guideImage != null)
        {
            guideImage.sprite = s.image;
            guideImage.gameObject.SetActive(s.image != null);   // the layout gives the text the room
        }
        if (guidePrevButton != null) guidePrevButton.interactable = slide > 0;
        if (guideNextButton != null) guideNextButton.interactable = slide < guideSlides.Length - 1;
    }

    public void Open()
    {
        gameObject.SetActive(true);
        ShowPage(mainPage);
        if (runner != null && runner.State == RunState.Running) runner.Abort();
        if (menuBoard != null) menuBoard.SetActive(false);
    }

    public void Close()
    {
        if (menuBoard != null) menuBoard.SetActive(true);
        gameObject.SetActive(false);
    }

    void FreeFlight() { ShowOnLoad = false; Close(); }

    // From any scene's menu board: back to the home page.
    public static void GoHome(LevelSession session)
    {
        if (current != null) { current.Open(); return; }
        ShowOnLoad = true;
        if (session != null) session.Load(0);
    }

    void Exit()
    {
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

    string Title(int lvl)
    {
        if (runner != null)
            foreach (ScenarioDefinition s in runner.scenarios) if (s != null && s.level == lvl) return s.title;
        return "Level " + lvl;
    }

    void Update()
    {
        if (levelsPage == null || !levelsPage.activeSelf || Time.unscaledTime < nextRefresh) return;
        nextRefresh = Time.unscaledTime + 0.5f;
        for (int i = 0; i < levelButtons.Count; i++)
        {
            int lvl = i + 1;
            bool open = session == null || session.Unlocked(lvl);
            levelButtons[i].interactable = open;
            levelButtons[i].GetComponentInChildren<TMP_Text>().text = Title(lvl) +
                (LevelSession.Passed(lvl) ? "  (passed)" : open ? "" : "  (pass level " + (lvl - 1) + " first)");
        }
    }
}
