using UnityEngine;

// Game stage 10: sends the Touch-controller radio (VirtualRadio) to SITL through RcLink,
// so SITL can be flown with the controllers before (or instead of) the RadioMaster radio.
// While RcInput (the RadioMaster, stage 11) is enabled and plugged in, this stays quiet so only one source feeds RcLink.
public class VirtualRadioLink : MonoBehaviour
{
    public VirtualRadio radio;
    public RcLink link;
    readonly ushort[] pwm = new ushort[8];

    void Update()
    {
        if (radio == null || link == null) return;
        RcInput rm = RcInput.Current;
        if (rm != null && (rm.Connected || rm.Calibrating)) return;   // the RadioMaster has the link
        for (int i = 0; i < 8; i++) pwm[i] = radio.Pwm(i);
        link.SetChannels(pwm);
    }
}
