using System.Collections.Generic;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Changed for the five training levels (report chapter 3.4). In free flight (level 0) the list holds the five
// levels; a locked level shows why. In a level scene the board only explains the mission briefly and has Restart level
// and Home, during the run as well. The flight data (link, arm, mode, radio) is on the FPV panel instead, and the
// current step is on the 3D radio (RadioCues).
public class MainMenu : MonoBehaviour
{
    public ScenarioRunner runner;
    public MavLinkBridge bridge;
    public FlightView view;
    public SitlReset reset;
    public LevelSession session;
    public VirtualRadio rcInput;                // optional, shows the radio status
    public GameObject menuPanel;           // button list; hidden during a run
    public Transform listParent;           // has a Vertical Layout Group
    public Button buttonPrefab;            // a Button with a TMP_Text child, placed inside listParent
    public Button restartButton, abortButton;
    public TMP_Text statusText;            // keep outside menuPanel so it stays visible
    public TMP_Text titleText;             // optional panel title (Figma theme); without it the title is the first status line
    public bool requireLink = true;
    public HomePage home;                  // free-flight scene only; with it the board has a Home button instead of the levels

    readonly List<Button> levelButtons = new List<Button>();
    Button restartLevel, nextLevel, freeFlight, infoButton;
    readonly StringBuilder sb = new StringBuilder();
    float nextText;

    int Level { get { return session != null ? session.level : 0; } }

    // A closed menu board or banner (X button) comes back when a run starts or ends.
    void OnEnable()
    {
        if (runner == null) return;
        runner.ScenarioStarted += OnRunStarted;
        runner.Finished += OnRunFinished;
    }

    void OnDisable()
    {
        if (runner == null) return;
        runner.ScenarioStarted -= OnRunStarted;
        runner.Finished -= OnRunFinished;
    }

    void OnRunStarted(ScenarioDefinition s) { ClosablePanel.ReopenBoards(); }
    void OnRunFinished(RunState state, string reason) { ClosablePanel.ReopenBoards(); }

    void Start()
    {
        if (Level == 0 && home != null)
        {
            Make("Home", () => HomePage.GoHome(session));          // levels are chosen on the home page
        }
        else if (Level == 0)
        {
            for (int i = 1; i <= LevelSession.TotalLevels; i++)
            {
                int lvl = i;
                levelButtons.Add(Make("Level " + lvl, () => { if (session != null) session.Load(lvl); }));
            }
        }
        else
        {
            restartLevel = Make("Restart level", () => { if (session != null) session.Restart(); });
            Make("Home", () => HomePage.GoHome(session));
        }
        buttonPrefab.gameObject.SetActive(false);
        if (restartButton != null) restartButton.gameObject.SetActive(false);
        abortButton.onClick.AddListener(runner.Abort);
        Refresh();
    }

    Button Make(string label, UnityEngine.Events.UnityAction onClick)
    {
        Button b = Instantiate(buttonPrefab, listParent);
        b.gameObject.SetActive(true);
        b.GetComponentInChildren<TMP_Text>().text = label;
        b.onClick.AddListener(onClick);
        return b;
    }

    string Title(int lvl)
    {
        foreach (ScenarioDefinition s in runner.scenarios) if (s != null && s.level == lvl) return s.title;
        return "Level " + lvl;
    }

    // The level's briefing, first paragraph only: what the mission is, not how to fly each step.
    string Brief(int lvl)
    {
        foreach (ScenarioDefinition s in runner.scenarios)
            if (s != null && s.level == lvl && !string.IsNullOrEmpty(s.briefing))
            {
                string b = s.briefing.Trim();
                int cut = b.IndexOf("\n\n");
                return cut > 0 ? b.Substring(0, cut) : b;
            }
        return "";
    }

    void Refresh()
    {
        bool ready = !requireLink || view.Current.linkUp;
        for (int i = 0; i < levelButtons.Count; i++)
        {
            int lvl = i + 1;
            bool open = session == null || session.Unlocked(lvl);
            levelButtons[i].interactable = open;
            levelButtons[i].GetComponentInChildren<TMP_Text>().text = Title(lvl) +
                (lvl == LevelSession.MissionLevel ? "  (pre-test / post-test)" :
                 LevelSession.Passed(lvl) ? "  (passed)" : open ? "" : "  (pass level " + (lvl - 1) + " first)");
        }
        if (infoButton != null)
        {
            string label = HandPanelButtons.InfoShown ? "Hide radio and debug panels" : "Show radio and debug panels";
            TMP_Text tx = infoButton.GetComponentInChildren<TMP_Text>();
            if (tx.text != label) tx.text = label;
        }
        bool returning = CrashRecovery.Instance != null && CrashRecovery.Instance.Busy;   // wait until it is back on the pad
        if (restartLevel != null) restartLevel.interactable = ready && !returning;
        if (nextLevel != null)
        {
            bool show = Level < LevelSession.LevelCount && session != null && session.Unlocked(Level + 1);
            nextLevel.gameObject.SetActive(show);
            if (show) nextLevel.GetComponentInChildren<TMP_Text>().text = "Next: " + Title(Level + 1);
        }
    }

    void Update()
    {
        bool busy = runner.State == RunState.Running || runner.State == RunState.Resetting;
        FlightSample f = view.Current;
        menuPanel.SetActive(Level > 0 || !busy);          // a level keeps Restart and Home on the board
        abortButton.gameObject.SetActive(busy && Level == 0);

        if (Time.unscaledTime < nextText) return;
        nextText = Time.unscaledTime + 0.25f;
        Refresh();
        sb.Length = 0;
        if (Level > 0)
        {
            string lt = Title(Level);
            if (titleText != null && titleText.text != lt) titleText.text = lt;
            if (titleText == null) sb.Append(lt).Append('\n');
            sb.Append(Brief(Level));
            statusText.text = sb.ToString();
            return;
        }
        MavStats st = bridge.GetStats();
        string title = Level == 0 ? "Free flight" : Title(Level);
        if (titleText != null)
        {
            if (titleText.text != title) titleText.text = title;
            if (Level == 0) sb.Append(home != null ? "Fly as you like. Levels are on the home page.\n" : "Fly as you like, or choose a level.\n");
        }
        else if (Level == 0) sb.Append("FREE FLIGHT. Fly as you like, or choose a level.\n");
        else sb.Append(title).Append('\n');
        if (f.linkUp) sb.Append("SIMULATOR: connected");
        else if (st.ok == 0) sb.Append("SIMULATOR: no data yet. Is SITL running?");
        else sb.Append("SIMULATOR: lost ").Append((MavLinkBridge.Now - st.lastFrameTime).ToString("F0")).Append(" s ago");
        sb.Append('\n');
        if (f.linkUp)
        {
            sb.Append(f.armed ? "ARMED  " : "DISARMED  ").Append(FlightView.ModeName(f.mode)).Append('\n');
            if (!f.posValid) sb.Append("No position yet\n");
            else if (f.distance > 1000f) sb.Append("Aircraft ").Append((f.distance / 1000f).ToString("F1"))
                                           .Append(" km from the pad: check Pad Lat/Lon in FlightView and -L in the start command\n");
            else sb.Append("Distance from the pad ").Append(f.distance.ToString("F0")).Append(" m\n");
        }
        RcInput radio = RcInput.Current;           // the RadioMaster when plugged in, else the Touch controllers
        if (radio != null && (radio.Connected || radio.Calibrating)) sb.Append(radio.Status).Append('\n');
        else if (rcInput != null) sb.Append(rcInput.Status).Append('\n');
        if (runner.State == RunState.Resetting) sb.Append("Reset: ").Append(reset.Status).Append('\n');
        if (runner.State == RunState.Running) sb.Append(runner.Live).Append('\n');
        if (Level > 0 && runner.State == RunState.Idle && !f.linkUp) sb.Append("The level starts when the simulator is connected.\n");
        if (!busy && runner.Reason.Length > 0) sb.Append("Last result: ").Append(runner.State).Append(". ").Append(runner.Reason);
        statusText.text = sb.ToString();
    }
}
