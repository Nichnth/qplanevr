using UnityEngine;
using UnityEngine.InputSystem;

// The two Touch controllers (and the keyboard in the Editor) acting as the RadioMaster Pocket:
// sticks in Mode 2, virtual switches SA (arm), SB (3 positions) and SD (2 positions).
// Produces the same 8 PWM channels as Phase 5's RcInput: 1 roll, 2 pitch, 3 throttle, 4 yaw,
// 5 and 6 unused (65535), 7 arm switch (SA), 8 flight-mode slot (SB and SD, Phase 5 step 5.2.3).
public class VirtualRadio : MonoBehaviour
{
    public enum ThrottleStyle { Latched, Sprung }

    [Header("Sticks (Mode 2)")]
    public ThrottleStyle throttleStyle = ThrottleStyle.Latched;
    public float throttleRate = 0.6f;            // latched: throttle change per second at full stick
    [Range(0f, 0.3f)] public float deadband = 0.08f;
    [Range(0f, 1f)] public float expo = 0.3f;
    public bool pitchReversed;                    // tick if pulling back makes the nose go down
    [Header("Switches")]
    public float armHoldSeconds = 0.5f;           // A must be held this long to flip SA
    public float rtlHoldSeconds = 0.6f;           // left grip: tap flips SD, hold this long = QRTL (SD down, SB middle)
    public ushort[] modePwm = { 1165, 1295, 1425, 1555, 1685, 1815 };   // slot centres, Phase 5
    public bool keyboardInEditor = true;

    [Header("Bindings (change only if the Input Debugger shows other paths)")]
    public InputAction leftStick = new InputAction("LeftStick", InputActionType.Value,
        "<XRController>{LeftHand}/{Primary2DAxis}", expectedControlType: "Vector2");
    public InputAction rightStick = new InputAction("RightStick", InputActionType.Value,
        "<XRController>{RightHand}/{Primary2DAxis}", expectedControlType: "Vector2");
    public InputAction buttonA = new InputAction("A", InputActionType.Button, "<XRController>{RightHand}/{PrimaryButton}");
    public InputAction buttonX = new InputAction("X", InputActionType.Button, "<XRController>{LeftHand}/{PrimaryButton}");
    public InputAction buttonY = new InputAction("Y", InputActionType.Button, "<XRController>{LeftHand}/{SecondaryButton}");
    public InputAction leftGrip = new InputAction("LeftGrip", InputActionType.Button, "<XRController>{LeftHand}/{GripButton}");
    public InputAction leftStickClick = new InputAction("LeftStickClick", InputActionType.Button,
        "<XRController>{LeftHand}/{Primary2DAxisClick}");

    public bool SA { get; private set; }         // true = ARM position
    public int SB { get; private set; }          // 0 up, 1 middle, 2 down
    public bool SD { get; private set; }         // false = up ("fly"), true = down ("recover")
    public float Throttle01 { get; private set; }
    public float LastUpdateTime { get; private set; } = -100f;   // Time.unscaledTime of the last channel update
    public string Status { get; private set; } = "";

    readonly ushort[] pwm = { 1500, 1500, 1000, 1500, 65535, 65535, 1000, 1165 };
    float aHeld, nextStatus, gripHeld;
    bool aDone, gripDone;
    static readonly string[] SbName = { "up", "middle", "down" };

    // Same accessor Phase 9 step 9.3.2 adds to RcInput: 0 roll, 1 pitch, 2 throttle, 3 yaw, ... 7 mode.
    public ushort Pwm(int i) { return pwm[i]; }

    InputAction[] All() { return new[] { leftStick, rightStick, buttonA, buttonX, buttonY, leftGrip, leftStickClick }; }
    void OnEnable() { foreach (InputAction a in All()) a.Enable(); }
    void OnDisable() { foreach (InputAction a in All()) a.Disable(); }

    float Shape(float v)
    {
        float m = Mathf.Abs(v);
        if (m < deadband) return 0f;
        float n = Mathf.Clamp01((m - deadband) / (1f - deadband));
        n = (1f - expo) * n + expo * n * n * n;
        return Mathf.Sign(v) * n;
    }

    static ushort P(float v) { return (ushort)Mathf.RoundToInt(1500f + 500f * Mathf.Clamp(v, -1f, 1f)); }

    void Update()
    {
        float dt = Time.unscaledDeltaTime;
        Vector2 l = leftStick.ReadValue<Vector2>(), r = rightStick.ReadValue<Vector2>();
        bool a = buttonA.IsPressed();
        bool sbUp = buttonY.WasPressedThisFrame(), sbDown = buttonX.WasPressedThisFrame();
        bool mid = leftStickClick.WasPressedThisFrame();
        bool sdFlip = false, rtl = false;
        if (leftGrip.IsPressed())                 // acts on release (tap) or after the hold, so no mode in between
        {
            gripHeld += dt;
            if (!gripDone && gripHeld >= rtlHoldSeconds) { rtl = true; gripDone = true; }
        }
        else
        {
            if (gripHeld > 0f && !gripDone) sdFlip = true;
            gripHeld = 0f; gripDone = false;
        }

        Keyboard k = keyboardInEditor && Application.isEditor ? Keyboard.current : null;
        if (k != null)
        {
            if (k.wKey.isPressed) l.y = 1f; else if (k.sKey.isPressed) l.y = -1f;
            if (k.dKey.isPressed) l.x = 1f; else if (k.aKey.isPressed) l.x = -1f;
            if (k.upArrowKey.isPressed) r.y = 1f; else if (k.downArrowKey.isPressed) r.y = -1f;
            if (k.rightArrowKey.isPressed) r.x = 1f; else if (k.leftArrowKey.isPressed) r.x = -1f;
            a |= k.spaceKey.isPressed;
            sbUp |= k.qKey.wasPressedThisFrame; sbDown |= k.eKey.wasPressedThisFrame;
            sdFlip |= k.rKey.wasPressedThisFrame; mid |= k.tKey.wasPressedThisFrame;
            rtl |= k.gKey.wasPressedThisFrame;
        }

        if (sbUp) SB = Mathf.Max(0, SB - 1);
        if (sbDown) SB = Mathf.Min(2, SB + 1);
        if (sdFlip) SD = !SD;
        if (rtl) { SD = true; SB = 1; }           // QRTL in one step
        if (a)
        {
            aHeld += dt;
            if (!aDone && aHeld >= armHoldSeconds) { SA = !SA; aDone = true; }
        }
        else { aHeld = 0f; aDone = false; }

        float ly = Shape(l.y);
        if (throttleStyle == ThrottleStyle.Sprung) Throttle01 = 0.5f + 0.5f * ly;
        else
        {
            Throttle01 = Mathf.Clamp01(Throttle01 + ly * throttleRate * dt);
            if (mid) Throttle01 = 0.5f;
        }

        pwm[0] = P(Shape(r.x));                                   // roll right = high
        pwm[1] = P(pitchReversed ? Shape(r.y) : -Shape(r.y));     // stick back = high = nose up
        pwm[2] = (ushort)Mathf.RoundToInt(1000f + 1000f * Throttle01);
        pwm[3] = P(Shape(l.x));                                   // yaw right = high
        pwm[6] = (ushort)(SA ? 2000 : 1000);
        pwm[7] = modePwm[(SD ? 3 : 0) + SB];
        LastUpdateTime = Time.unscaledTime;

        if (Time.unscaledTime >= nextStatus)                      // 5 Hz, not every frame
        {
            nextStatus = Time.unscaledTime + 0.2f;
            Status = "SA " + (SA ? "ARM" : "DISARM") + "  SB " + SbName[SB] + "  SD " + (SD ? "down (recover)" : "up (fly)") +
                     "\nTHR " + Mathf.RoundToInt(Throttle01 * 100f) + "%  RC " + pwm[0] + " " + pwm[1] + " " + pwm[2] + " " + pwm[3] +
                     "  ch7 " + pwm[6] + "  ch8 " + pwm[7];
        }
    }
}
