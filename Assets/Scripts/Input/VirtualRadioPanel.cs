using TMPro;
using UnityEngine;

// Shows the virtual radio state and the controller layout on a world-space text.
public class VirtualRadioPanel : MonoBehaviour
{
    public VirtualRadio radio;
    public TMP_Text text;
    public bool showHelp = true;
    float next;

    public const string Help =
        "Left stick: throttle (up/down, stays put)  yaw (left/right)\n" +
        "Left stick click: throttle to the middle\n" +
        "Right stick: pitch and roll\n" +
        "Arm: throttle down, hold yaw right     Disarm: throttle down, hold yaw left\n" +
        "Y / X: switch SB up / down\n" +
        "Left grip: tap = switch SD, hold = QRTL (go home)\n" +
        "A: flight panel     B: FPV panel     Left menu: move FPV panel\n" +
        "Right stick click: hide/show radio and debug panels     Right grip: recentre";

    void Update()
    {
        if (radio == null || text == null || Time.unscaledTime < next) return;
        next = Time.unscaledTime + 0.2f;
        RcInput rm = RcInput.Current;
        if (rm != null && (rm.Connected || rm.Calibrating)) { text.text = "RADIO (RadioMaster, Touch sticks off)\n" + rm.Status; return; }
        text.text = "RADIO (Touch controllers)\n" + radio.Status + (showHelp ? "\n\n" + Help : "");
    }
}
