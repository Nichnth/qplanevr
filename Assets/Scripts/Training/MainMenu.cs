using System.Collections.Generic;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class MainMenu : MonoBehaviour
{
    public ScenarioRunner runner;
    public MavLinkBridge bridge;
    public FlightView view;
    public SitlReset reset;
    public VirtualRadio rcInput;                // optional, shows the radio status
    public GameObject menuPanel;           // scenario list; hidden during a run
    public Transform listParent;           // has a Vertical Layout Group
    public Button buttonPrefab;            // a Button with a TMP_Text child, placed inside listParent
    public Button restartButton, abortButton;
    public TMP_Text statusText;            // keep outside menuPanel so it stays visible
    public bool requireLink = true;

    readonly List<Button> buttons = new List<Button>();
    readonly StringBuilder sb = new StringBuilder();
    int lastIndex = -1;
    float nextText;

    void Start()
    {
        for (int i = 0; i < runner.scenarios.Length; i++)
        {
            int index = i;
            Button b = Instantiate(buttonPrefab, listParent);
            b.gameObject.SetActive(true);
            b.GetComponentInChildren<TMP_Text>().text = runner.scenarios[i].title;
            b.onClick.AddListener(() => { lastIndex = index; runner.Begin(index); });
            buttons.Add(b);
        }
        buttonPrefab.gameObject.SetActive(false);
        restartButton.onClick.AddListener(() => { if (lastIndex >= 0) runner.Begin(lastIndex); });
        abortButton.onClick.AddListener(runner.Abort);
    }

    void Update()
    {
        bool busy = runner.State == RunState.Running || runner.State == RunState.Resetting;
        FlightSample f = view.Current;
        bool ready = !requireLink || f.linkUp;
        menuPanel.SetActive(!busy);
        abortButton.gameObject.SetActive(busy);
        restartButton.gameObject.SetActive(!busy && lastIndex >= 0);
        restartButton.interactable = ready;
        foreach (Button b in buttons) b.interactable = ready;

        if (Time.unscaledTime < nextText) return;
        nextText = Time.unscaledTime + 0.25f;
        MavStats st = bridge.GetStats();
        sb.Length = 0;
        if (f.linkUp) sb.Append("SIMULATOR: connected");
        else if (st.ok == 0) sb.Append("SIMULATOR: no data yet. Is SITL running?");
        else sb.Append("SIMULATOR: lost ").Append((MavLinkBridge.Now - st.lastFrameTime).ToString("F0")).Append(" s ago");
        sb.Append('\n');
        if (f.linkUp)
        {
            sb.Append(f.armed ? "ARMED  " : "DISARMED  ").Append(FlightView.ModeName(f.mode))
              .Append("  status ").Append(f.systemStatus).Append("  ext ").Append(f.hasExtState ? "yes" : "no").Append('\n');
            if (!f.posValid) sb.Append("No position yet\n");
            else if (f.distance > 1000f) sb.Append("Aircraft ").Append((f.distance / 1000f).ToString("F1"))
                                           .Append(" km from the pad: check Pad Lat/Lon in FlightView and -L in the start command\n");
            else sb.Append("Distance from the pad ").Append(f.distance.ToString("F0")).Append(" m\n");
        }
        if (rcInput != null) sb.Append(rcInput.Status).Append('\n');
        if (runner.State == RunState.Resetting) sb.Append("Reset: ").Append(reset.Status).Append('\n');
        if (runner.State == RunState.Running) sb.Append(runner.Live).Append('\n');
        if (!busy && runner.Reason.Length > 0) sb.Append("Last result: ").Append(runner.State).Append(". ").Append(runner.Reason);
        statusText.text = sb.ToString();
    }
}
