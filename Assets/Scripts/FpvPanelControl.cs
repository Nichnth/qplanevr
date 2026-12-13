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

    // Locked to the left: the panel sits leftYawDeg left of the pilot station's forward (towards the pad) and dropDeg
    // below eye level, so looking right or down at the other panels leaves it where it is. Looking further left or up
    // pushes it along: its right edge (or its top edge) never comes past the centre of the view.
    public bool lockLeft = true;
    public float leftYawDeg = 32f;
    public Transform anchor;                             // PilotStationRecenter when empty; else the head yaw at start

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
    float anchorYaw; bool haveAnchor;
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
        if (anchor == null) { var ps = FindFirstObjectByType<PilotStationRecenter>(); if (ps != null) anchor = ps.transform; }
        Place();
        panel.SetActive(startVisible);
    }

    // Yaw and pitch (down positive) of the panel, seen from the head, in degrees.
    void LateUpdate()
    {
        if (!lockLeft || head == null || panel == null || !panel.activeInHierarchy) return;
        float baseYaw = anchor != null ? anchor.eulerAngles.y : (haveAnchor ? anchorYaw : (anchorYaw = head.eulerAngles.y));
        haveAnchor = true;
        Vector3 hf = head.forward;
        float headYaw = Mathf.Atan2(hf.x, hf.z) * Mathf.Rad2Deg;
        float headPitch = -Mathf.Asin(Mathf.Clamp(hf.y, -1f, 1f)) * Mathf.Rad2Deg;   // down positive
        Vector2 half = HalfSizeDeg();
        float yaw = baseYaw - leftYawDeg;
        float dYaw = Mathf.DeltaAngle(yaw, headYaw - half.x);           // negative: gaze is left of the locked place
        if (dYaw < 0f) yaw += dYaw;
        float pitch = Mathf.Min(dropDeg, headPitch + half.y);            // looking up lifts it, looking down does not
        Vector3 dir = Quaternion.Euler(pitch, yaw, 0f) * Vector3.forward;
        Vector3 target = head.position + dir * distance;
        Transform p = panel.transform;
        float k = 1f - Mathf.Exp(-8f * Time.unscaledDeltaTime);
        p.position = Vector3.Lerp(p.position, target, k);
        p.rotation = Quaternion.LookRotation(p.position - head.position, Vector3.up);
    }

    // Half the panel's width and height as angles at the panel distance.
    Vector2 HalfSizeDeg()
    {
        var rt = panel.transform as RectTransform;
        if (rt == null) return new Vector2(12f, 9f);
        Vector2 size = Vector2.Scale(rt.rect.size, new Vector2(rt.lossyScale.x, rt.lossyScale.y));
        var back = rt.Find("Back") as RectTransform;                     // the themed background covers everything
        if (back != null) size = Vector2.Scale(back.rect.size, new Vector2(back.lossyScale.x, back.lossyScale.y));
        float d = Mathf.Max(0.1f, distance);
        return new Vector2(Mathf.Atan2(size.x * 0.5f, d), Mathf.Atan2(size.y * 0.5f, d)) * Mathf.Rad2Deg;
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
