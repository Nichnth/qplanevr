using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;

// Toggles the how-to panel from radio button SE, a Touch controller button, or the H key (Editor).
// Also closes panels one by one (ClosablePanel.CloseTopOrReopen) from a second radio switch, or Escape in the
// Editor. On the RadioMaster use a momentary switch (SH on most models), or any free switch: every flip closes one
// panel; with all panels closed, the next flip opens them again. Find the control path the same way as for SE.
public class HowToToggle : MonoBehaviour
{
    public HowToPanel panel;
    public string radioNameContains = "";    // same text as RcInput's Device Name Contains
    public string radioControl = "";         // control path of SE found in step 8.6.4; empty = no radio toggle
    public string radioCloseControl = "";    // control path of the close switch (e.g. SH); empty = no radio close
    public float threshold = 0.5f;
    public string touchBinding = "<XRController>{RightHand}/secondaryButton";   // B on the right Touch controller

    InputAction touch;
    InputDevice dev;
    AxisControl toggleCtl, closeCtl;          // ButtonControl derives from AxisControl, so buttons work too
    bool toggleHigh, closeHigh, primed;

    void OnEnable()
    {
        touch = new InputAction("HowToToggle", InputActionType.Button, touchBinding);
        touch.performed += OnTouch;
        touch.Enable();
    }

    void OnDisable()
    {
        touch.performed -= OnTouch;
        touch.Disable();
        touch.Dispose();
    }

    void OnTouch(InputAction.CallbackContext c) { panel.Toggle(); }

    // HandPanelButtons gives B to the FPV panel; the guide panel keeps the H key and the radio switches.
    public void DisableTouchButton()
    {
        if (touch == null) return;
        touch.performed -= OnTouch;
        touch.Disable();
    }

    void Update()
    {
        if (Keyboard.current != null)
        {
            if (Keyboard.current.hKey.wasPressedThisFrame) panel.Toggle();
            if (Keyboard.current.escapeKey.wasPressedThisFrame) ClosablePanel.CloseTopOrReopen();
        }
        if (radioControl.Length == 0 && radioCloseControl.Length == 0) return;
        if (dev == null || !dev.added)
        {
            dev = null; toggleCtl = closeCtl = null; primed = false;
            foreach (InputDevice d in InputSystem.devices)
            {
                if (!(d is Joystick) && !(d is Gamepad)) continue;
                string n = d.displayName ?? d.name;
                if (radioNameContains.Length > 0 && n.IndexOf(radioNameContains, StringComparison.OrdinalIgnoreCase) < 0) continue;
                dev = d; break;
            }
            if (dev == null) return;
            if (radioControl.Length > 0) toggleCtl = dev.TryGetChildControl<AxisControl>(radioControl);
            if (radioCloseControl.Length > 0) closeCtl = dev.TryGetChildControl<AxisControl>(radioCloseControl);
        }
        bool t = toggleCtl != null && toggleCtl.ReadValue() > threshold;
        bool c = closeCtl != null && closeCtl.ReadValue() > threshold;
        if (primed)                                        // rising edges only; the first reading only records the positions
        {
            if (t && !toggleHigh) panel.Toggle();
            if (c && !closeHigh) ClosablePanel.CloseTopOrReopen();
        }
        toggleHigh = t; closeHigh = c; primed = true;
    }
}
