using UnityEngine;
using UnityEngine.SceneManagement;

// One per scene. Level 0 is free flight (scene "Game"); levels 1 to 5 each have their own scene ("Level1" ...),
// built from the free-flight scene by Tools > Training > Build level scenes. A level scene starts its mission as
// soon as the simulator is connected. A level unlocks when the level before it is passed (report chapter 3.4.2).
// Level 6 is the mission (scene "Mission"): the pre-test and post-test flight, always open, and passing it unlocks nothing.
public class LevelSession : MonoBehaviour
{
    public int level;                       // 0 = free flight, 1..5 = this scene's level
    public ScenarioRunner runner;
    public FlightView view;
    public MavLinkBridge bridge;
    public RcLink rcLink;
    public bool unlockAllLevels;            // testing: every level can be chosen without passing the one before
    public float startDelay = 2f;           // s of steady link before a level starts by itself

    public const int LevelCount = 5;       // training levels, unlocked one after the other
    public const int MissionLevel = 6;     // the pre-test and post-test, never locked
    public const int TotalLevels = 6;
    public const string FreeFlightScene = "Game";

    bool started;
    float linkSince = -1f;

    public static string SceneName(int lvl) { return lvl <= 0 ? FreeFlightScene : lvl == MissionLevel ? "Mission" : "Level" + lvl; }
    public static bool Passed(int lvl) { return PlayerPrefs.GetInt("level_passed_" + lvl, 0) == 1; }
    public bool Unlocked(int lvl) { return unlockAllLevels || lvl <= 1 || lvl == MissionLevel || Passed(lvl - 1); }

    void OnEnable() { if (runner != null) runner.Finished += OnFinished; }
    void OnDisable() { if (runner != null) runner.Finished -= OnFinished; }

    void OnFinished(RunState state, string reason)
    {
        if (state != RunState.Passed || level <= 0 || level == MissionLevel || runner.Active == null || runner.Active.level != level) return;
        PlayerPrefs.SetInt("level_passed_" + level, 1);
        PlayerPrefs.Save();
    }

    void Update()
    {
        if (level <= 0 || started || runner == null || view == null) return;
        if (!view.Current.linkUp) { linkSince = -1f; return; }
        if (linkSince < 0f) linkSince = Time.unscaledTime;
        if (Time.unscaledTime - linkSince >= startDelay) started = runner.Begin(0);
    }

    public void Restart() { if (level > 0 && runner != null) runner.Begin(0); }

    // Closes the UDP socket first, so the next scene's bridge can open port 14551.
    public void Load(int lvl)
    {
        if (lvl > 0 && !Unlocked(lvl)) return;
        if (runner != null) runner.Abort();
        if (rcLink != null) rcLink.enabled = false;
        if (bridge != null) bridge.enabled = false;
        SceneManager.LoadScene(SceneName(lvl));
    }

    [ContextMenu("Forget level progress (testing)")]
    void ForgetProgress() { ForgetAll(); }

    public static void ForgetAll()
    {
        for (int i = 1; i <= LevelCount; i++) PlayerPrefs.DeleteKey("level_passed_" + i);
        PlayerPrefs.Save();
    }
}
