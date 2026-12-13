using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

// After a crash the SITL aircraft cannot be flown back: it lies wrecked or tipped in the field (or, after an
// obstacle hit that SITL does not know about, it was force-disarmed in the air and fell). So a crash:
//   1. fails the running level ("Crash: ..."; the debrief shows the result),
//   2. waits a moment so the break-up can be seen,
//   3. returns the aircraft to the pad with SitlReset: forced disarm, then a SITL reboot, which restarts the
//      simulator at its home (-L CMAC), disarmed on the pad. The pieces disappear when the aircraft jumps back.
// Works in free flight too. Restart level is held back until the aircraft is on the pad.
// Made automatically in every scene that has a SitlReset.
public class CrashRecovery : MonoBehaviour
{
    public float settleSeconds = 3f;      // s to watch the pieces before the reset starts

    public static CrashRecovery Instance { get; private set; }
    public bool Busy { get; private set; }
    public string Cause { get; private set; } = "";
    public string Status { get { return reset != null && reset.Busy ? reset.Status : status; } }

    CrashEffects crash;
    ScenarioRunner runner;
    SitlReset reset;
    string status = "";

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Init()
    {
        SceneManager.sceneLoaded -= OnLoaded;
        SceneManager.sceneLoaded += OnLoaded;
        Attach();
    }

    static void OnLoaded(Scene s, LoadSceneMode m) { Attach(); }

    static void Attach()
    {
        SitlReset r = FindFirstObjectByType<SitlReset>();
        if (r != null && r.GetComponent<CrashRecovery>() == null) r.gameObject.AddComponent<CrashRecovery>();
    }

    void OnEnable()
    {
        Instance = this;
        reset = GetComponent<SitlReset>();
        crash = FindFirstObjectByType<CrashEffects>(FindObjectsInactive.Include);
        runner = FindFirstObjectByType<ScenarioRunner>(FindObjectsInactive.Include);
        if (crash != null) crash.CrashHappened += OnCrash;
        if (runner != null) runner.Finished += OnFinished;
        Debug.Log("CrashRecovery: " + (crash != null ? "crash effects found" : "no CrashEffects (SITL crashes only)") +
                  (runner != null ? ", runner found" : ", no runner"));
    }

    void OnDisable()
    {
        if (crash != null) crash.CrashHappened -= OnCrash;
        if (runner != null) runner.Finished -= OnFinished;
        if (Instance == this) Instance = null;
    }

    void OnCrash(string cause)
    {
        if (runner != null && runner.State == RunState.Running) runner.FailFromCrash(cause);   // also starts the recovery
        Recover(cause);
    }

    // The runner's own crash checks (hard touchdown, tipped over) end with the code "crash".
    void OnFinished(RunState state, string reason)
    {
        if (state == RunState.Failed && runner.ReasonCode == "crash") Recover(reason);
    }

    void Recover(string cause)
    {
        if (Busy || reset == null) return;
        Cause = cause;
        StartCoroutine(Run());
    }

    IEnumerator Run()
    {
        Busy = true;
        status = "Crashed. Returning the aircraft to the pad...";
        Debug.Log("CrashRecovery: " + Cause + ". Resetting the simulator to the pad.");
        float end = Time.unscaledTime + settleSeconds;
        while (Time.unscaledTime < end) yield return null;
        while (reset.Busy) yield return null;              // a reset already running does the job
        bool ok = true;
        if (!reset.OnPadAndSafe())
        {
            bool done = false;
            StartCoroutine(reset.Run(r => { ok = r; done = true; }));
            while (!done) yield return null;
        }
        status = ok ? "The aircraft is back on the pad." : "Could not return the aircraft: " + reset.Status;
        Debug.Log("CrashRecovery: " + status);
        Busy = false;
    }
}
