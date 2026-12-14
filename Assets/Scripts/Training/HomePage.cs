
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// The home page: the first panel after the game starts, in the free-flight scene (Game.unity), where the menu
// board normally is. Three pages on one panel:
//  - Main: the QPLANEVR logo, a short line of text, and Free flight / Level mode / Starting guide / Exit game.
//  - Level mode: the five levels (locked ones say which level to pass first) and Back.
//  - Starting guide (StartingGuide): 13 slides: the aircraft, its flight modes, then hands-on radio practice.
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
    public StartingGuide guide;             // on the guide page; Previous / Next / Finish guide live there

    // Set before a scene load: open the home page when the free-flight scene starts. True when the game starts.
    public static bool ShowOnLoad = true;
    static HomePage current;

    readonly List<Button> levelButtons = new List<Button>();
    float nextRefresh;

    public bool IsOpen { get { return gameObject.activeSelf; } }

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
            for (int i = 1; i <= LevelSession.TotalLevels; i++)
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
        Wire(guideButton, () => { ShowPage(guidePage); if (guide != null) guide.Begin(); });
        if (guide != null) guide.onFinish = () => ShowPage(mainPage);
        else Debug.LogError("HomePage: the starting guide is not built in this scene. Run Tools > UI > Build home page.");
        Wire(exitButton, Exit);
        Wire(levelsBackButton, () => ShowPage(mainPage));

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
        string mission = "  (" + UserTest.MissionLabel(UserTest.Participant) + ")";     // also locks the levels again for a new participant
        for (int i = 0; i < levelButtons.Count; i++)
        {
            int lvl = i + 1;
            bool open = session == null || session.Unlocked(lvl);
            levelButtons[i].interactable = open;
            levelButtons[i].GetComponentInChildren<TMP_Text>().text = Title(lvl) +
                (lvl == LevelSession.MissionLevel ? mission :
                 LevelSession.Passed(lvl) ? "  (passed)" : open ? "" : "  (pass level " + (lvl - 1) + " first)");
        }
    }
}
