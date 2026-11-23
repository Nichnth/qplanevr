using UnityEngine;

// GAME TRACK ONLY. Parameters of the simulated autopilot. Names follow the ArduPilot parameters
// they stand for; defaults approximate the ArduPlane SITL QuadPlane defaults named in the phase
// manuals. Values marked "approx." are this manual's estimates, not ArduPilot defaults.
[CreateAssetMenu(menuName = "Game Sim/Airframe", fileName = "SimAirframe")]
public class SimAirframe : ScriptableObject
{
    [Header("Flight mode slots FLTMODE1..6 (Phase 5 step 5.1.3)")]
    public int[] flightModes = { 19, 18, 5, 20, 21, 17 };   // QLOITER, QHOVER, FBWA, QLAND, QRTL, QSTABILIZE

    [Header("VTOL")]
    public float angleMax = 30f;          // Q_A_ANGLE_MAX, deg (approx.)
    public float hoverThrottle = 0.5f;    // Q_M_THST_HOVER
    public float throttleDeadzone = 0.1f; // mid-stick band that holds height in QHOVER/QLOITER (approx.)
    public float climbMax = 2.5f;         // m/s at full throttle (approx.)
    public float descentMax = 1.5f;       // m/s at zero throttle (approx.)
    public float vertAccel = 3f;          // m/s2, how fast the vertical speed follows (approx.)
    public float loiterSpeed = 5f;        // m/s at full stick in QLOITER (approx.)
    public float loiterAccelGain = 1.5f;  // 1/s (approx.)
    public float mcDrag = 0.5f;           // 1/s, drift damping in QSTABILIZE and QHOVER (approx.)
    public float yawRateMax = 60f;        // deg/s at full yaw stick (approx.)
    public float landSpeed = 1.5f;        // m/s QLAND descent above landFinalAlt
    public float landFinalAlt = 6f;       // Q_LAND_FINAL_ALT, m
    public float landFinalSpeed = 0.5f;   // Q_LAND_FINAL_SPD, m/s
    public float wpSpeed = 5f;            // m/s QRTL horizontal speed in hover flight (approx.)
    public float rtlAlt = 15f;            // Q_RTL_ALT, m
    public float qrtlFwDistance = 90f;    // m; farther than this QRTL first returns as a fixed wing

    [Header("Transition")]
    public float airspeedMin = 13f;       // AIRSPEED_MIN, m/s
    public float assistSpeed = 18f;       // Q_ASSIST_SPEED, m/s (0 = assistance off)
    public float transitionSeconds = 5f;  // Q_TRANSITION_MS / 1000
    public float transDecel = 2f;         // Q_TRANS_DECEL, m/s2

    [Header("Fixed wing (FBWA)")]
    public float rollLimit = 45f;         // ROLL_LIMIT_DEG
    public float pitchMax = 20f;          // PTCH_LIM_MAX_DEG
    public float pitchMin = -25f;         // PTCH_LIM_MIN_DEG
    public float rollRate = 60f;          // deg/s (approx.)
    public float pitchRate = 20f;         // deg/s flight-path change (approx.)
    public float rudderRate = 10f;        // deg/s extra yaw from the rudder stick (approx.)
    public float pusherMaxAccel = 4.5f;   // m/s2 at full throttle and zero speed (approx.)
    public float fwDrag = 0.007f;         // speed loss = fwDrag x speed^2 (approx.; about 22 m/s at 75 % throttle)
    public float stallFraction = 0.85f;   // stall speed = AIRSPEED_MIN x this (approx.)
    public float stallSink = 10f;         // m/s extra sink with no wing lift at all (approx.)
    public float bankSink = 0.6f;         // height loss in turns without back stick (approx.)
    public float groundFriction = 0.5f;   // m/s2 rolling friction (approx.)

    [Header("Ground contact")]
    public float crashDescent = 3f;       // m/s; Phase 8 maxTouchdownSpeed
    public float crashGroundSpeed = 5f;   // m/s horizontal (no landing gear assumed)

    [Header("Battery and wind")]
    public float batteryAh = 5f;          // approx.
    public float batteryFullV = 12.6f;    // SIM_BATT_VOLTAGE
    public float windSpeed = 0f;          // SIM_WIND_SPD, m/s (keep 0 until you decide, Phase 8 step 8.10.2)
    public float windFromDeg = 0f;        // SIM_WIND_DIR, direction the wind comes from
}
