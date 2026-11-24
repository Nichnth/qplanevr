using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;

// Toggles the how-to panel from radio button SE, a Touch controller button, or the H key (Editor).
public class HowToToggle : MonoBehaviour
{
    public HowToPanel panel;
    public string radioNameContains = "";    // same text as RcInput's Device Name Contains
    public string radioControl = "";         // control path of SE found in step 8.6.4; empty = no radio toggle
    public float threshold = 0.5f;
    public string touchBinding = "<XRController>{RightHand}/secondaryButton";   // B on the right Touch controller

    InputAction touch;
    InputDevice dev;
    AxisControl ctl;                          // ButtonControl derives from AxisControl, so buttons work too
    bool high, primed;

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

    void Update()
    {
        if (Keyboard.current != null && Keyboard.current.hKey.wasPressedThisFrame) panel.Toggle();
        if (radioControl.Length == 0) return;
        if (dev == null || !dev.added)
        {
            dev = null; ctl = null; primed = false;
            foreach (InputDevice d in InputSystem.devices)
            {
                if (!(d is Joystick) && !(d is Gamepad)) continue;
                string n = d.displayName ?? d.name;
                if (radioNameContains.Length > 0 && n.IndexOf(radioNameContains, StringComparison.OrdinalIgnoreCase) < 0) continue;
                dev = d; break;
            }
            if (dev == null) return;
            ctl = dev.TryGetChildControl<AxisControl>(radioControl);
        }
        if (ctl == null) return;
        bool now = ctl.ReadValue() > threshold;
        if (primed && now && !high) panel.Toggle();      // rising edge only
        high = now; primed = true;                        // the first reading only records the position
    }
}
