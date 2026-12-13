using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

// Touch-controller buttons for the panels, now that the aircraft is flown with the RadioMaster:
//   A (right)                 opens the flight panel (menu board); while the starting guide is open A, B and X are its buttons
//   B (right)                 brings the FPV panel up in front of where you look
//   right stick click         shows the radio and debug panels, or hides them again (hidden at start)
// Each of those two panels also gets a close X (point and pull the trigger), and the flight panel has a
// Show / Hide radio and debug panels button (InfoShown / SetInfo below).
// It also moves the old uses out of the way: B no longer toggles the guide panel (H key still does), the right grip
// no longer toggles the FPV panel, and recentre moves from the right stick click to the right grip.
// Made automatically when the game starts and kept across scene loads; it finds the panels in each scene.
// Each step of the setup runs on its own, so one failure cannot stop the others; the Console shows what it found.
public class HandPanelButtons : MonoBehaviour
{
    public const string RecenterBinding = "<XRController>{RightHand}/{GripButton}";

    readonly InputAction menuAction = new InputAction("OpenFlightPanel", InputActionType.Button, "<XRController>{RightHand}/{PrimaryButton}");
    readonly InputAction fpvAction = new InputAction("OpenFpvPanel", InputActionType.Button, "<XRController>{RightHand}/{SecondaryButton}");
    readonly InputAction infoAction = new InputAction("ToggleRadioDebug", InputActionType.Button, "<XRController>{RightHand}/{Primary2DAxisClick}");

    ClosablePanel menu;
    FpvPanelControl fpv;
    readonly List<GameObject> info = new List<GameObject>();
    readonly List<ClosablePanel> infoPanels = new List<ClosablePanel>();
    static HandPanelButtons instance;
    static bool infoWanted;      // the radio and debug panels start hidden (their data is on the FPV panel); kept across scenes

    // True when the radio or the debug panel is showing.
    public static bool InfoShown
    {
        get
        {
            if (instance == null) return false;
            foreach (ClosablePanel p in instance.infoPanels) if (p != null && p.IsOpen) return true;
            return false;
        }
    }

    public static void SetInfo(bool show)
    {
        infoWanted = show;
        if (instance == null) return;
        foreach (ClosablePanel p in instance.infoPanels)
        {
            if (p == null) continue;
            if (show) p.Open(); else p.Close();
        }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Create()
    {
        if (FindFirstObjectByType<HandPanelButtons>() != null) return;
        var go = new GameObject("HandPanelButtons");
        DontDestroyOnLoad(go);
        go.AddComponent<HandPanelButtons>();
    }

    void Awake() { instance = this; }

    void OnEnable()
    {
        SceneManager.sceneLoaded += OnSceneLoaded;
        menuAction.performed += OnMenu; fpvAction.performed += OnFpv; infoAction.performed += OnInfo;
        menuAction.Enable(); fpvAction.Enable(); infoAction.Enable();
    }

    void OnDisable()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        menuAction.performed -= OnMenu; fpvAction.performed -= OnFpv; infoAction.performed -= OnInfo;
        menuAction.Disable(); fpvAction.Disable(); infoAction.Disable();
    }

    void Start() { Hook(); }

    void OnSceneLoaded(Scene s, LoadSceneMode m) { Hook(); }

    void Hook()
    {
        Step("radio/debug panels", FindInfoPanels);
        Step("flight panel", FindMenu);
        Step("FPV panel", () =>
        {
            fpv = FindFirstObjectByType<FpvPanelControl>(FindObjectsInactive.Include);
            if (fpv != null) Rebind(fpv.toggleAction, "");                       // right grip no longer toggles it
        });
        Step("recentre", () =>
        {
            var r = FindFirstObjectByType<PilotStationRecenter>(FindObjectsInactive.Include);
            if (r != null) Rebind(r.recenterAction, RecenterBinding);
        });
        Step("guide B button", () =>
        {
            foreach (HowToToggle h in FindObjectsByType<HowToToggle>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                h.DisableTouchButton();
        });
        Debug.Log("HandPanelButtons: flight panel " + (menu != null ? menu.name : "NOT FOUND") +
                  ", FPV panel " + (fpv != null ? "found" : "NOT FOUND") +
                  ", radio/debug panels " + (info.Count > 0 ? string.Join(", ", info.ConvertAll(g => g.name)) : "NOT FOUND"));
    }

    static void Step(string what, Action a)
    {
        try { a(); }
        catch (Exception e) { Debug.LogWarning("HandPanelButtons: setting up " + what + " failed: " + e.Message); }
    }

    // An empty path switches the binding off. The action is disabled while its binding changes.
    static void Rebind(InputAction action, string path)
    {
        if (action == null || action.bindings.Count == 0) return;
        bool was = action.enabled;
        if (was) action.Disable();
        action.ApplyBindingOverride(0, path);
        if (was) action.Enable();
    }

    void FindMenu()
    {
        menu = null;
        foreach (ClosablePanel p in FindObjectsByType<ClosablePanel>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (p.owner == null && p.GetComponentInParent<MainMenu>(true) != null) { menu = p; break; }
    }

    // The top object (canvas) of each panel; hiding it hides everything on it.
    void FindInfoPanels()
    {
        info.Clear();
        infoPanels.Clear();
        var r = FindFirstObjectByType<VirtualRadioPanel>(FindObjectsInactive.Include);
        var d = FindFirstObjectByType<MavDebugPanel>(FindObjectsInactive.Include);
        if (r != null) AddRoot(r.text != null ? r.text.transform : r.transform);
        if (d != null) AddRoot(d.text != null ? d.text.transform : d.transform);
        foreach (GameObject g in info) infoPanels.Add(MakeClosable(g));
        StartCoroutine(ApplyInfo());
    }

    // A close X in the panel's top-right corner, styled like the other panels; the panel hides with a CanvasGroup so its
    // text keeps updating. It gets the menu board's pointer raycaster so the controller ray can click the X.
    ClosablePanel MakeClosable(GameObject root)
    {
        root.SetActive(true);                        // older builds hid the panel with SetActive
        var c = root.GetComponent<ClosablePanel>();
        if (c == null)
        {
            c = root.AddComponent<ClosablePanel>();
            c.owner = null;
            c.reopenWithBoards = false;
            ClosablePanel other = null;
            foreach (ClosablePanel p in FindObjectsByType<ClosablePanel>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (p != c && p.theme != null) { other = p; break; }
            if (other != null)
            {
                c.theme = other.theme;
                foreach (Component rc in other.GetComponentInParent<Canvas>(true).rootCanvas.GetComponents<Component>())
                    if (rc != null && rc.GetType().Name.Contains("GraphicRaycaster") && root.GetComponent(rc.GetType()) == null)
                    { root.AddComponent(rc.GetType()); break; }
            }
        }
        return c;
    }

    System.Collections.IEnumerator ApplyInfo()
    {
        yield return null;                           // after the panels' own Start
        foreach (ClosablePanel p in infoPanels)
        {
            if (p == null) continue;
            if (infoWanted) p.Open(); else p.Close();
        }
    }

    void AddRoot(Transform t)
    {
        Canvas c = t.GetComponentInParent<Canvas>(true);
        GameObject root = c != null ? c.rootCanvas.gameObject : t.root.gameObject;
        if (!info.Contains(root)) info.Add(root);
    }

    void OnMenu(InputAction.CallbackContext c)
    {
        if (StartingGuide.IsActive) return;          // A is Previous while the starting guide is open
        if (menu == null) { Debug.LogWarning("HandPanelButtons: A pressed, no flight panel"); return; }
        menu.Open();
    }

    void OnFpv(InputAction.CallbackContext c)
    {
        if (StartingGuide.IsActive) return;          // B is Next while the starting guide is open
        if (fpv == null) { Debug.LogWarning("HandPanelButtons: B pressed, no FPV panel"); return; }
        fpv.Place();      // in front of where you look now, so it is never open somewhere out of view
        fpv.Reopen();
    }

    void OnInfo(InputAction.CallbackContext c)
    {
        if (info.Count == 0) { Debug.LogWarning("HandPanelButtons: right stick click, no radio/debug panels"); return; }
        SetInfo(!InfoShown);
    }
}
