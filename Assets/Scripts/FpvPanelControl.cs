using System;
using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;

// Implements IClosable so the panel theme's close X (ClosablePanel on this object) hides and reopens the panel like the grip does.
public class FpvPanelControl : MonoBehaviour, IClosable
{
    public GameObject panel;
    public Transform head;
    public float distance = 1.2f;
    public float dropDeg = 12f;                          // below eye level
    public float[] yawPresetsDeg = { -35f, 0f, 35f };    // left, centre, right of where you look
    public bool startVisible = true;

    // Touch controllers: right grip toggles, left menu button moves (X and Y are switch SB).
    public InputAction toggleAction = new InputAction(binding: "<XRController>{RightHand}/{GripButton}");
    public InputAction moveAction = new InputAction(binding: "<XRController>{LeftHand}/{MenuButton}");

    // Radio: control path of SC (3-position, USB CH7, Phase 5 table) from the Phase 5 axis map. Empty = not used.
    // SC up = hide, middle = show, down = show and move to the next preset. Acts only when SC changes position.
    public string radioNameContains = "";
    public string radioSwitchControl = "";
    public float lowBelow = -0.5f, highAbove = 0.5f;   // from the values Phase 5 recorded for SC
    public bool radioReversed;

    int preset;
    InputDevice radio; AxisControl radioSwitch; float nextFind; int lastPos = -1;

    void OnEnable()
    {
        toggleAction.performed += OnToggle; moveAction.performed += OnMove;
        toggleAction.Enable(); moveAction.Enable();
    }

    void OnDisable()
    {
        toggleAction.performed -= OnToggle; moveAction.performed -= OnMove;
        toggleAction.Disable(); moveAction.Disable();
    }

    IEnumerator Start()
    {
        panel.SetActive(false);
        yield return new WaitForSeconds(0.5f);   // let head tracking start
        Place();
        panel.SetActive(startVisible);
    }

    void OnToggle(InputAction.CallbackContext c) { Toggle(); }
    void OnMove(InputAction.CallbackContext c) { CyclePosition(); }

    public void Toggle() { panel.SetActive(!panel.activeSelf); }

    public bool IsOpen { get { return panel != null && panel.activeSelf; } }
    public void Close() { panel.SetActive(false); }
    public void Reopen() { panel.SetActive(true); }

    public void CyclePosition()
    {
        preset = (preset + 1) % yawPresetsDeg.Length;
        Place();
        panel.SetActive(true);
    }

    // Puts the panel in front of the current gaze direction (yaw only), then leaves it fixed in the world.
    public void Place()
    {
        Vector3 f = head.forward; f.y = 0f;
        if (f.sqrMagnitude < 1e-4f) f = Vector3.forward;
        f.Normalize();
        Vector3 dir = Quaternion.AngleAxis(yawPresetsDeg[preset], Vector3.up) * f;
        dir = Quaternion.AngleAxis(dropDeg, Vector3.Cross(Vector3.up, dir)) * dir;   // positive = down
        panel.transform.position = head.position + dir * distance;
        panel.transform.rotation = Quaternion.LookRotation(dir, Vector3.up);       // canvas front faces the head
    }

    void Update()
    {
        if (radioSwitchControl.Length == 0) return;
        if (radio == null || !radio.added)
        {
            radioSwitch = null;
            if (Time.unscaledTime < nextFind) return;
            nextFind = Time.unscaledTime + 1f;
            radio = FindRadio();
            if (radio == null) return;
            radioSwitch = radio.TryGetChildControl<AxisControl>(radioSwitchControl);
            if (radioSwitch == null) { Debug.LogWarning("FpvPanelControl: control '" + radioSwitchControl + "' not found"); return; }
            lastPos = -1;   // first reading only records the position; it does not act
        }
        if (radioSwitch == null) return;
        float v = radioSwitch.ReadValue();
        int pos = v < lowBelow ? 0 : (v > highAbove ? 2 : 1);
        if (radioReversed) pos = 2 - pos;
        if (pos == lastPos) return;
        bool first = lastPos < 0;
        lastPos = pos;
        if (first) return;
        if (pos == 0) panel.SetActive(false);
        else if (pos == 1) panel.SetActive(true);
        else CyclePosition();
    }

    InputDevice FindRadio()
    {
        foreach (InputDevice d in InputSystem.devices)
        {
            if (!(d is Joystick) && !(d is Gamepad)) continue;
            string n = d.displayName ?? d.name;
            if (radioNameContains.Length > 0 && n.IndexOf(radioNameContains, StringComparison.OrdinalIgnoreCase) < 0) continue;
            return d;
        }
        return null;
    }
}
