using System;
using System.Collections;
using UnityEngine;

// Brings SITL back to "disarmed on the pad": soft reset, else forced disarm + reboot, else wait for a manual restart.
public class SitlReset : MonoBehaviour
{
    public MavLinkBridge bridge;
    public FlightView view;
    public float padRadius = 3f;          // m from the pad centre that counts as "on the pad"
    public int rebootAttempts = 2;        // 0 = never send a reboot, go straight to the manual restart
    public float restartWait = 15f;       // s to see the vehicle clock restart after the reboot command
    public float bootTimeout = 90f;       // s for the rebooted SITL to report a position on the pad
    public float manualTimeout = 600f;    // s to wait for a manual restart of sim_vehicle.py

    public string Status { get; private set; } = "";
    public bool Busy { get; private set; }

    public bool OnPadAndSafe()
    {
        FlightSample f = view.Current;
        return f.linkUp && f.posValid && !f.armed && f.distance < padRadius && f.up < 1.0f && f.groundspeed < 0.5f
            && Mathf.Abs(f.rollDeg) < 30f && Mathf.Abs(f.pitchDeg) < 30f;   // upright: a crash on the pad still needs the reboot
    }

    public void Cancel() { Busy = false; Status = "Cancelled"; }

    public IEnumerator Run(Action<bool> done)
    {
        Busy = true;
        if (OnPadAndSafe()) { Status = "On the pad. No reset needed."; Busy = false; done(true); yield break; }

        for (int i = 0; i < 3 && view.Current.armed; i++)
        {
            Status = "Disarming";
            bridge.SendCommand(MavCodec.CmdComponentArmDisarm, 0f, 21196f);   // 21196 = force, also in flight
            yield return Wait(2f, () => !view.Current.armed);
        }
        if (view.Current.armed)
        {
            Status = "Disarm refused. Hold the throttle fully down and the rudder fully left.";
            yield return Wait(30f, () => !view.Current.armed);
        }

        for (int attempt = 1; attempt <= rebootAttempts && !view.Current.armed; attempt++)
        {
            Status = "Restarting the simulator (attempt " + attempt + ")";
            uint before = bridge.GetState().attitude.timeBootMs;
            bridge.SendCommand(MavCodec.CmdPreflightRebootShutdown, 1f, 0f);
            yield return Wait(restartWait, () => bridge.GetState().attitude.timeBootMs < before);
            if (bridge.GetState().attitude.timeBootMs >= before)
            {
                MavState s = bridge.GetState();
                Status = s.ackCommand == MavCodec.CmdPreflightRebootShutdown
                    ? "Restart refused (result " + s.ackResult + ")" : "No restart seen";
                continue;
            }
            Status = "Waiting for the simulator to be ready on the pad";
            yield return Wait(bootTimeout, OnPadAndSafe);
            if (OnPadAndSafe()) { Status = "Reset done"; Busy = false; done(true); yield break; }
        }

        Status = "Automatic reset failed. On the laptop: stop the simulator with Ctrl+C and start it again. Waiting...";
        yield return Wait(manualTimeout, OnPadAndSafe);
        bool ok = OnPadAndSafe();
        Status = ok ? "Reset done (manual restart)" : "Reset failed";
        Busy = false;
        done(ok);
    }

    static IEnumerator Wait(float seconds, Func<bool> until)
    {
        float end = Time.unscaledTime + seconds;
        while (Time.unscaledTime < end && !until()) yield return null;
    }

    [ContextMenu("Reset now")]
    void ResetNow()
    {
        if (Application.isPlaying && !Busy) StartCoroutine(Run(ok => Debug.Log("Reset " + (ok ? "ok" : "failed") + ": " + Status)));
    }
}
