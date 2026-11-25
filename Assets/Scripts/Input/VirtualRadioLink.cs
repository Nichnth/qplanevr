using UnityEngine;

// Game stage 10: sends the Touch-controller radio (VirtualRadio) to SITL through RcLink,
// so SITL can be flown with the controllers before (or instead of) the RadioMaster radio.
// Disable this component when RcInput (the real radio) is used, so only one source feeds RcLink.
public class VirtualRadioLink : MonoBehaviour
{
    public VirtualRadio radio;
    public RcLink link;
    readonly ushort[] pwm = new ushort[8];

    void Update()
    {
        if (radio == null || link == null) return;
        for (int i = 0; i < 8; i++) pwm[i] = radio.Pwm(i);
        link.SetChannels(pwm);
    }
}
