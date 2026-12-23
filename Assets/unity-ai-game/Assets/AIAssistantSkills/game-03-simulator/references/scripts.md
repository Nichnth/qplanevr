# Code for game-03-simulator
Every file of this stage, complete. Create each one at exactly the path in its heading, with exactly this content. Do not change, merge or reformat the code.

## `Assets/Scripts/GameSim/SimAirframe.cs`

```csharp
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
```

## `Assets/Scripts/GameSim/SimAutopilot.cs`

```csharp
using System;
using System.Globalization;
using UnityEngine;

// GAME TRACK ONLY. A small kinematic stand-in for ArduPlane SITL (QuadPlane frame). It reads the 8 RC
// channels of VirtualRadio the way ArduPlane does (FLTMODE slots on channel 8, rudder arming:
// throttle down and yaw right for 2 s arms, yaw left disarms on the ground, RC failsafe when channels stop), runs a mode-based motion model, and publishes
// MAVLink-shaped telemetry into the stand-in MavLinkBridge. No Rigidbody, no aerodynamic forces.
// Axes: x East, y Up, z North, metres from home (the pad). Angles in degrees with MAVLink signs:
// roll right wing down +, pitch nose up +, yaw clockwise from North.
public class SimAutopilot : MonoBehaviour
{
    public MavLinkBridge bridge;
    public VirtualRadio radio;
    public SimAirframe airframe;
    [Header("Home = SITL -L CMAC (progress.md)")]
    public double homeLat = -35.363261;
    public double homeLon = 149.165230;
    public float homeAltMsl = 584f;
    public float homeHeadingDeg = 353f;
    [Header("Simulator")]
    public float bootSeconds = 3f;          // arming refused this long after start or reboot
    public float rebootGapSeconds = 2f;     // no telemetry while "rebooting"
    public float rcFailsafeSeconds = 1f;    // RC_FS_TIMEOUT
    public float landDisarmSeconds = 2f;    // QLAND/QRTL disarm after touchdown (approx.)
    public float telemetryHz = 50f;

    public string ModeText { get { return Name(mode); } }
    public bool Armed { get { return armed; } }
    public bool Crashed { get { return crashed; } }
    public Vector3 Position { get { return pos; } }

    const uint FBWA = 5, QSTABILIZE = 17, QHOVER = 18, QLOITER = 19, QLAND = 20, QRTL = 21;
    const float G = 9.81f, StepS = 0.005f;
    enum Vtol : byte { ToFw = 1, ToMc = 2, Mc = 3, Fw = 4 }   // MAV_VTOL_STATE values
    enum Rtl { None, FwReturn, Mc }

    Vector3 pos, vel;
    float yaw, roll, pitch, gamma, speed;     // gamma: flight-path angle; speed: airspeed along the nose (FW)
    bool armed, onGround = true, crashed, failsafe, holding;
    uint mode = QLOITER;
    Vtol vtol = Vtol.Mc;
    Rtl rtl = Rtl.None;
    float assist = 1f, transTimer = -1f, rtlAlt, landTimer, rebootWait, acc, rcAge = 99f;
    float rollCmd, pitchCmd, yawCmd, thr, liftOut, pusherOut, usedAh, currentA;
    Vector3 hold;
    int lastBand = -1, armDir;
    float armTimer;
    bool armDone;
    double simTime, nextTelem;
    long homeLatE7, homeLonE7;
    double mLat, mLon;
    readonly ushort[] rc = { 1500, 1500, 1000, 1500, 65535, 65535, 1000, 1165 };
    readonly ushort[] servo = new ushort[8];
    readonly float[] motor = new float[4];

    void Awake()
    {
        if (airframe == null) airframe = ScriptableObject.CreateInstance<SimAirframe>();
        homeLatE7 = (long)Math.Round(homeLat * 1e7);
        homeLonE7 = (long)Math.Round(homeLon * 1e7);
        const double a = 6378137.0, e2 = 0.00669437999014;      // WGS84, same as AircraftFollower (Phase 4)
        double lat = homeLatE7 * 1e-7 * Math.PI / 180.0;
        double s = Math.Sin(lat), w = 1.0 - e2 * s * s;
        mLat = a * (1.0 - e2) / (w * Math.Sqrt(w)) * Math.PI / 180.0;
        mLon = a / Math.Sqrt(w) * Math.Cos(lat) * Math.PI / 180.0;
        Boot();
    }

    void OnEnable() { if (bridge != null) bridge.SimCommand += OnCommand; }
    void OnDisable() { if (bridge != null) bridge.SimCommand -= OnCommand; }

    void Boot()
    {
        pos = Vector3.zero; vel = Vector3.zero;
        yaw = homeHeadingDeg; roll = pitch = gamma = speed = 0f;
        armed = false; onGround = true; crashed = false; failsafe = false; holding = false;
        vtol = Vtol.Mc; rtl = Rtl.None; assist = 1f; transTimer = -1f; landTimer = 0f;
        lastBand = -1; armDir = 0; armTimer = 0f; armDone = false;
        simTime = 0.0; nextTelem = 0.0; usedAh = 0f; acc = 0f;
        Text(6, "Game simulator started (stand-in for ArduPlane SITL)");
    }

    void Update()
    {
        float dt = Mathf.Min(Time.deltaTime, 0.1f);
        if (rebootWait > 0f)
        {
            rebootWait -= dt;
            if (rebootWait <= 0f) Boot();
            return;
        }
        ReadRc();
        acc += dt;
        while (acc >= StepS) { Integrate(StepS); acc -= StepS; simTime += StepS; }
        Publish();
    }

    // ---------------- RC input, modes, arming ----------------

    void ReadRc()
    {
        rcAge = radio != null && radio.isActiveAndEnabled ? Time.unscaledTime - radio.LastUpdateTime : 99f;
        if (rcAge < rcFailsafeSeconds)
        {
            for (int i = 0; i < 8; i++) { ushort v = radio.Pwm(i); if (v != 65535) rc[i] = v; }
            if (failsafe) { failsafe = false; Text(6, "Radio failsafe cleared"); }
            HandleSwitches();
        }
        else if (armed && !failsafe)
        {
            failsafe = true;
            Text(2, "Radio failsafe");
            SetMode(vtol == Vtol.Fw || vtol == Vtol.ToFw ? QRTL : QLAND);
        }
        rollCmd = failsafe ? 0f : Mathf.Clamp((rc[0] - 1500) / 500f, -1f, 1f);
        pitchCmd = failsafe ? 0f : Mathf.Clamp((rc[1] - 1500) / 500f, -1f, 1f);   // + = nose up
        thr = failsafe ? 0.5f : Mathf.Clamp01((rc[2] - 1000) / 1000f);
        yawCmd = failsafe ? 0f : Mathf.Clamp((rc[3] - 1500) / 500f, -1f, 1f);
    }

    void HandleSwitches()
    {
        int p = rc[7];   // FLTMODE_CH 8, PWM bands from the FLTMODE parameter description (Phase 5)
        int band = (p <= 1230 || p >= 2050) ? 0 : p <= 1360 ? 1 : p <= 1490 ? 2 : p <= 1620 ? 3 : p <= 1749 ? 4 : 5;
        if (band != lastBand) { lastBand = band; SetMode((uint)airframe.flightModes[band]); }

        // Rudder arming: throttle down and yaw fully right for 2 s arms, fully left disarms on the ground.
        int d = rc[2] > 1050 ? 0 : rc[3] > 1900 ? 1 : rc[3] < 1100 ? -1 : 0;
        if (d != armDir) { armDir = d; armTimer = 0f; armDone = false; }
        if (d != 0 && !armDone)
        {
            armTimer += Time.deltaTime;
            if (armTimer >= 2f)
            {
                armDone = true;                               // one attempt per hold
                if (d > 0) TryArm();
                else if (armed && onGround) Disarm("Disarming motors");
            }
        }
    }

    void SetMode(uint m)
    {
        mode = m; holding = false; landTimer = 0f;
        bool fwNow = vtol == Vtol.Fw || vtol == Vtol.ToFw;
        if (m == FBWA)
        {
            rtl = Rtl.None;
            if (onGround) { vtol = Vtol.Fw; assist = 0f; }
            else if (!fwNow)
            {
                vtol = Vtol.ToFw; assist = 1f; transTimer = -1f; gamma = 0f;
                speed = Mathf.Max(0f, Vector3.Dot(AirVel(), Fwd()));
                Text(6, "Transition airspeed wait");
            }
            return;
        }
        rtl = Rtl.None;
        if (m == QRTL)
        {
            rtlAlt = Mathf.Max(pos.y, airframe.rtlAlt);
            rtl = fwNow && !onGround && HorizDist() > airframe.qrtlFwDistance ? Rtl.FwReturn : Rtl.Mc;
        }
        if (fwNow && rtl != Rtl.FwReturn) vtol = onGround || speed < 6f ? Vtol.Mc : Vtol.ToMc;
    }

    void TryArm()
    {
        if (armed) return;
        string why = null;
        if (crashed) why = "PreArm: crash detected, restart the lesson";
        else if (simTime < bootSeconds) why = "PreArm: AHRS: waiting for home";
        else if (!onGround) why = "Arm: not on the ground";
        else if (mode == QLAND || mode == QRTL) why = "Arm: Mode not armable";
        else if (thr > 0.05f) why = "Arm: Throttle too high";
        if (why != null) { Text(4, why); return; }
        armed = true; holding = false; landTimer = 0f;
        Text(6, "Arming motors");
    }

    void Disarm(string why) { armed = false; holding = false; Text(6, why); }

    // COMMAND_LONG stand-in, used by Phase 8 SitlReset (forced disarm 400, reboot 246).
    void OnCommand(ushort cmd, float p1, float p2)
    {
        int result = 3;   // MAV_RESULT_UNSUPPORTED
        if (cmd == MavCodec.CmdComponentArmDisarm)
        {
            if (p1 >= 0.5f) { TryArm(); result = armed ? 0 : 4; }
            else if (p2 == 21196f || onGround || !armed) { if (armed) Disarm("Disarming motors (forced)"); result = 0; }
            else result = 4;
        }
        else if (cmd == MavCodec.CmdPreflightRebootShutdown)
        {
            if (armed) result = 4;   // refused while armed, as in ArduPilot
            else { result = 0; Text(6, "Rebooting"); rebootWait = rebootGapSeconds; }
        }
        else if (cmd == MavCodec.CmdSetMessageInterval || cmd == MavCodec.CmdRequestMessage) result = 0;
        if (bridge != null) bridge.SimAck(cmd, result);
    }

    // ---------------- Motion model ----------------

    void Integrate(float dt)
    {
        if (onGround) GroundStep(dt);
        else if (!armed || crashed) FallStep(dt);
        else if (vtol == Vtol.Fw || vtol == Vtol.ToFw) FwStep(dt);
        else McStep(dt);

        pos += vel * dt;
        if (!onGround && pos.y <= 0f)
        {
            if (vel.y < 0f) Contact(); else pos.y = 0f;
        }
        Outputs();
        currentA = armed ? 1.5f + 45f * liftOut + 25f * pusherOut : 0.3f;
        usedAh += currentA * dt / 3600f;
    }

    void GroundStep(float dt)
    {
        pos.y = 0f; vel.y = 0f;
        if (crashed || !armed) { vel = Vector3.zero; speed = 0f; if (!crashed) { roll = 0f; pitch = 0f; } return; }
        if (mode == FBWA)   // ground roll on the pusher; lifts off above AIRSPEED_MIN with back stick
        {
            speed = Mathf.Max(0f, speed + (airframe.pusherMaxAccel * thr - airframe.groundFriction - airframe.fwDrag * speed * speed) * dt);
            yaw = Mathf.Repeat(yaw + yawCmd * 20f * Mathf.Clamp01(speed / 3f) * dt, 360f);
            vel = Fwd() * speed; roll = 0f; pitch = 0f;
            if (speed > airframe.airspeedMin * 1.05f && pitchCmd > 0.1f) { onGround = false; vtol = Vtol.Fw; gamma = 5f; vel.y = 0.5f; }
            return;
        }
        speed = 0f; vel = Vector3.zero; roll = 0f; pitch = 0f;
        if (WantsUp()) { onGround = false; vel.y = 0.2f; holding = false; }
        else if (mode == QLAND || mode == QRTL)
        {
            landTimer += dt;
            if (landTimer >= landDisarmSeconds) { Text(6, "Land complete"); Disarm("Disarming motors"); }
        }
    }

    bool WantsUp()
    {
        if (mode == QSTABILIZE) return thr > airframe.hoverThrottle * 1.02f;
        if (mode == QHOVER || mode == QLOITER) return ThrottleClimb() > 0.1f;
        return false;
    }

    void FallStep(float dt)   // disarmed or crashed in the air
    {
        vel.y -= G * dt;
        float k = 1f - 0.3f * dt;
        vel.x *= k; vel.z *= k;
        speed = 0f; assist = 0f;
    }

    void McStep(float dt)
    {
        float maxTilt = airframe.angleMax;
        float maxAcc = G * Mathf.Tan(maxTilt * Mathf.Deg2Rad);
        Vector3 vh = new Vector3(vel.x, 0f, vel.z);
        bool posCtl = mode == QLOITER || mode == QLAND || mode == QRTL || vtol == Vtol.ToMc;
        Vector3 accH;

        if (vtol == Vtol.ToMc)   // back-transition: lift motors on, pusher off, slow down at Q_TRANS_DECEL
        {
            Vector3 air = AirVel();
            if (air.magnitude < 2f) { vtol = Vtol.Mc; holding = false; }
            accH = air.magnitude > 0.01f ? -air.normalized * airframe.transDecel : Vector3.zero;
        }
        else if (posCtl)
        {
            Vector3 want;
            if (mode == QRTL)
            {
                Vector3 toHome = new Vector3(-pos.x, 0f, -pos.z);
                float d = toHome.magnitude;
                want = d > 0.05f ? toHome / d * Mathf.Min(airframe.wpSpeed, 0.5f * d) : Vector3.zero;
                if (d > 2f) yaw = TurnTowards(yaw, Bearing(toHome), 45f * dt);
            }
            else
            {
                float fwd = -pitchCmd, right = rollCmd;   // stick forward = nose down = fly forward
                if (mode == QLAND) { fwd *= 0.5f; right *= 0.5f; }
                if (Mathf.Abs(fwd) < 0.05f && Mathf.Abs(right) < 0.05f)
                {
                    if (!holding) { holding = true; hold = pos + vh * 0.6f; }
                    Vector3 e = hold - pos; e.y = 0f;
                    want = Vector3.ClampMagnitude(e * 0.8f, 2f);
                }
                else { holding = false; want = (Fwd() * fwd + Right() * right) * airframe.loiterSpeed; }
            }
            accH = Vector3.ClampMagnitude((want - vh) * airframe.loiterAccelGain, maxAcc);
        }
        else   // QSTABILIZE, QHOVER: the stick sets the lean angle; the aircraft drifts with the air
        {
            roll = Approach(roll, rollCmd * maxTilt, dt, 0.2f);
            pitch = Approach(pitch, pitchCmd * maxTilt, dt, 0.2f);
            float aFwd = -G * Mathf.Tan(pitch * Mathf.Deg2Rad), aRight = G * Mathf.Tan(roll * Mathf.Deg2Rad);
            accH = Fwd() * aFwd + Right() * aRight - AirVel() * airframe.mcDrag;
        }

        if (posCtl)   // attitude follows the commanded acceleration plus the lean against the air
        {
            Vector3 total = accH + AirVel() * airframe.mcDrag;
            float aF = Vector3.Dot(total, Fwd()), aR = Vector3.Dot(total, Right());
            roll = Approach(roll, Mathf.Clamp(Mathf.Atan2(aR, G) * Mathf.Rad2Deg, -maxTilt, maxTilt), dt, 0.2f);
            pitch = Approach(pitch, Mathf.Clamp(-Mathf.Atan2(aF, G) * Mathf.Rad2Deg, -maxTilt, maxTilt), dt, 0.2f);
        }
        vel.x += accH.x * dt; vel.z += accH.z * dt;
        if (mode != QRTL && vtol != Vtol.ToMc) yaw = Mathf.Repeat(yaw + yawCmd * airframe.yawRateMax * dt, 360f);
        vel.y = NewVz(vel.y, dt);
        speed = Mathf.Max(0f, Vector3.Dot(AirVel(), Fwd()));
    }

    float NewVz(float vz, float dt)
    {
        if (mode == QSTABILIZE && vtol == Vtol.Mc)   // direct lift throttle, no height hold
        {
            float tilt = Mathf.Cos(roll * Mathf.Deg2Rad) * Mathf.Cos(pitch * Mathf.Deg2Rad);
            float a = G * (thr / airframe.hoverThrottle * tilt - 1f) - 0.3f * vz;
            return vz + Mathf.Clamp(a, -G, G) * dt;
        }
        float target;
        if (mode == QLAND || (mode == QRTL && rtl == Rtl.Mc && HorizDist() < 3f))
            target = pos.y > airframe.landFinalAlt ? -airframe.landSpeed : -airframe.landFinalSpeed;
        else if (mode == QRTL) target = Mathf.Clamp((rtlAlt - pos.y) * 0.5f, -airframe.descentMax, airframe.climbMax);
        else if (vtol == Vtol.ToMc) target = 0f;
        else target = ThrottleClimb();
        return Mathf.MoveTowards(vz, target, airframe.vertAccel * dt);
    }

    float ThrottleClimb()   // QHOVER and QLOITER: the throttle stick is a climb-rate command
    {
        float d = airframe.throttleDeadzone;
        if (thr > 0.5f + d) return (thr - 0.5f - d) / (0.5f - d) * airframe.climbMax;
        if (thr < 0.5f - d) return -(0.5f - d - thr) / (0.5f - d) * airframe.descentMax;
        return 0f;
    }

    void FwStep(float dt)
    {
        float bankT, gammaT, throttle, rudder = yawCmd;
        if (mode == QRTL && rtl == Rtl.FwReturn)   // QRTL far from home: fly back as a plane first
        {
            Vector3 toHome = new Vector3(-pos.x, 0f, -pos.z);
            float err = Mathf.DeltaAngle(yaw, Bearing(toHome));
            bankT = Mathf.Clamp(err, -30f, 30f);
            gammaT = Mathf.Clamp((rtlAlt - pos.y) * 0.5f, -5f, 8f);
            throttle = 0.75f; rudder = 0f;
            float brake = speed * speed / (2f * airframe.transDecel) + 15f;
            if (toHome.magnitude < brake && Mathf.Abs(err) < 45f) { rtl = Rtl.Mc; vtol = Vtol.ToMc; Text(6, "VTOL approach"); return; }
        }
        else
        {
            bankT = rollCmd * airframe.rollLimit;
            gammaT = pitchCmd >= 0f ? pitchCmd * airframe.pitchMax : -pitchCmd * airframe.pitchMin;
            throttle = thr;
        }
        roll = Mathf.MoveTowards(roll, bankT, airframe.rollRate * dt);
        gamma = Mathf.MoveTowards(gamma, gammaT, airframe.pitchRate * dt);

        float threshold = Mathf.Max(airframe.airspeedMin, airframe.assistSpeed);
        if (vtol == Vtol.ToFw)   // forward transition: lift motors carry it until the threshold, then fade out
        {
            if (transTimer < 0f)
            {
                assist = 1f;
                if (speed >= threshold)
                {
                    transTimer = 0f;
                    Text(6, string.Format(CultureInfo.InvariantCulture, "Transition airspeed reached {0:0.0}", speed));
                }
            }
            else
            {
                transTimer += dt;
                assist = 1f - Mathf.Clamp01(transTimer / airframe.transitionSeconds);
                if (transTimer >= airframe.transitionSeconds) { vtol = Vtol.Fw; assist = 0f; Text(6, "Transition done"); }
            }
        }
        else   // Q_ASSIST_SPEED: lift motors help when the aircraft is too slow
        {
            bool need = airframe.assistSpeed > 0f && speed < airframe.assistSpeed;
            assist = Mathf.MoveTowards(assist, need ? 1f : 0f, dt);
        }

        float s = Mathf.Sin(gamma * Mathf.Deg2Rad);
        speed = Mathf.Max(0f, speed + (airframe.pusherMaxAccel * throttle - airframe.fwDrag * speed * speed - G * s) * dt);
        float stall = airframe.airspeedMin * airframe.stallFraction;
        float liftFrac = stall > 0.1f ? (speed / stall) * (speed / stall) : 1f;
        float bankCos = Mathf.Cos(roll * Mathf.Deg2Rad);
        float deficit = 1f - Mathf.Min(1f, liftFrac * bankCos);
        float wanted = speed * s;
        float wingVz = wanted - deficit * airframe.stallSink - airframe.bankSink * speed * (1f - bankCos);
        vel.y = Mathf.MoveTowards(vel.y, Mathf.Lerp(wingVz, wanted, assist), airframe.vertAccel * 2f * dt);

        float turn = G * Mathf.Tan(roll * Mathf.Deg2Rad) / Mathf.Max(speed, 8f) * Mathf.Rad2Deg;
        yaw = Mathf.Repeat(yaw + (turn + rudder * airframe.rudderRate) * dt, 360f);
        Vector3 h = Fwd() * speed + Wind();
        vel.x = h.x; vel.z = h.z;
        pitch = gamma + Mathf.Clamp(2f + 10f * deficit * (1f - assist), 2f, 14f);   // flight path plus angle of attack
    }

    void Contact()
    {
        float vz = -vel.y, hs = new Vector2(vel.x, vel.z).magnitude;
        pos.y = 0f;
        if (vz > airframe.crashDescent || hs > airframe.crashGroundSpeed || Mathf.Abs(roll) > 35f)
        {
            crashed = true; armed = false; onGround = true;
            Text(2, string.Format(CultureInfo.InvariantCulture, "Crash: hit the ground at {0:0.0} m/s, disarming", Mathf.Max(vz, hs)));
            roll = 75f; pitch = 0f; vel = Vector3.zero; speed = 0f;   // lies on its side (Phase 8 "tipped over")
            return;
        }
        bool fw = vtol == Vtol.Fw || vtol == Vtol.ToFw;
        onGround = true; vel = Vector3.zero; speed = 0f; roll = 0f; pitch = 0f; landTimer = 0f;
        if (fw) vtol = Vtol.Fw;
    }

    void Outputs()   // SERVO_OUTPUT_RAW stand-in: outputs 1-4 surfaces and pusher, 5-8 lift motors (Phase 6 table)
    {
        bool fw = vtol == Vtol.Fw || vtol == Vtol.ToFw;
        float lift = 0f;
        if (armed && !crashed)
        {
            if (onGround) lift = mode == FBWA ? 0f : WantsUp() ? 0.55f : 0.12f;
            else if (mode == QSTABILIZE && !fw) lift = thr;
            else lift = Mathf.Clamp(airframe.hoverThrottle * (1f + 0.15f * vel.y), 0.15f, 1f) * (fw ? assist : 1f);
        }
        pusherOut = armed && !crashed && fw ? (rtl == Rtl.FwReturn ? 0.75f : thr) : 0f;
        liftOut = lift;
        float d = lift > 0f ? 0.1f : 0f, r = rollCmd * d, p = pitchCmd * d, y = yawCmd * d;
        motor[0] = lift - r + p + y;   // motor 1 front right, counter-clockwise
        motor[1] = lift + r - p + y;   // motor 2 rear left, counter-clockwise
        motor[2] = lift + r + p - y;   // motor 3 front left, clockwise
        motor[3] = lift - r - p - y;   // motor 4 rear right, clockwise
        servo[0] = Sym(rollCmd); servo[1] = Sym(pitchCmd); servo[2] = Unit(pusherOut); servo[3] = Sym(yawCmd);
        for (int i = 0; i < 4; i++) servo[4 + i] = lift > 0f ? Unit(motor[i]) : (ushort)1000;
    }

    // ---------------- Telemetry ----------------

    void Publish()
    {
        if (simTime < nextTelem) return;
        nextTelem = Math.Max(nextTelem + 1.0 / telemetryHz, simTime);
        AircraftSignals.SetServo(servo);
        AircraftSignals.SetAirspeed(Airspeed());
        if (bridge == null) return;

        double now = MavLinkBridge.Now;
        uint ms = (uint)(simTime * 1000.0);
        bool fw = vtol == Vtol.Fw || vtol == Vtol.ToFw;
        float soc = Mathf.Clamp01(1f - usedAh / Mathf.Max(0.1f, airframe.batteryAh));
        var st = new MavState
        {
            hasHeartbeat = true, vehicleSys = 1, vehicleComp = 1,
            baseMode = (byte)((armed ? 128 : 0) | 1), customMode = mode,
            systemStatus = (byte)(crashed || failsafe ? 5 : armed ? 4 : 3), lastHeartbeatTime = now,
            hasAttitude = true,
            attitude = new AttitudeSample
            {
                timeBootMs = ms, recvTime = now,
                roll = roll * Mathf.Deg2Rad, pitch = pitch * Mathf.Deg2Rad, yaw = Mathf.DeltaAngle(0f, yaw) * Mathf.Deg2Rad
            },
            hasPosition = true,
            position = new PositionSample
            {
                timeBootMs = ms, recvTime = now,
                latE7 = (int)(homeLatE7 + (long)Math.Round(pos.z / mLat * 1e7)),
                lonE7 = (int)(homeLonE7 + (long)Math.Round(pos.x / mLon * 1e7)),
                relAltMm = Mathf.RoundToInt(pos.y * 1000f)
            },
            airspeed = Airspeed(), groundspeed = new Vector2(vel.x, vel.z).magnitude,
            altMsl = homeAltMsl + pos.y, climb = vel.y,
            heading = (short)Mathf.RoundToInt(Mathf.Repeat(yaw, 360f)),
            throttle = (ushort)Mathf.RoundToInt(100f * (fw ? pusherOut : liftOut)),
            hasBattery = true,
            batteryMv = (ushort)Mathf.RoundToInt((airframe.batteryFullV - 2.2f * (1f - soc) - 0.008f * currentA) * 1000f),
            batteryCa = (short)Mathf.RoundToInt(currentA * 100f),
            batteryPct = (sbyte)Mathf.RoundToInt(soc * 100f),
            hasHome = simTime >= bootSeconds, homeLatE7 = (int)homeLatE7, homeLonE7 = (int)homeLonE7,
            homeAltMm = Mathf.RoundToInt(homeAltMsl * 1000f),
            hasExtState = true, vtolState = (byte)vtol, landedState = (byte)(onGround ? 1 : 2), lastExtTime = now
        };
        bridge.SimPublish(st);
    }

    // ---------------- Helpers ----------------

    float Airspeed() { return vtol == Vtol.Fw || vtol == Vtol.ToFw ? speed : AirVel().magnitude; }
    Vector3 Fwd() { float r = yaw * Mathf.Deg2Rad; return new Vector3(Mathf.Sin(r), 0f, Mathf.Cos(r)); }
    Vector3 Right() { float r = yaw * Mathf.Deg2Rad; return new Vector3(Mathf.Cos(r), 0f, -Mathf.Sin(r)); }
    Vector3 Wind()
    {
        float r = (airframe.windFromDeg + 180f) * Mathf.Deg2Rad;   // the air moves away from where the wind comes from
        return new Vector3(Mathf.Sin(r), 0f, Mathf.Cos(r)) * airframe.windSpeed;
    }
    Vector3 AirVel() { Vector3 v = new Vector3(vel.x, 0f, vel.z) - Wind(); return v; }
    float HorizDist() { return new Vector2(pos.x, pos.z).magnitude; }
    static float Bearing(Vector3 v) { return Mathf.Repeat(Mathf.Atan2(v.x, v.z) * Mathf.Rad2Deg, 360f); }
    static float TurnTowards(float a, float b, float maxStep) { return Mathf.Repeat(a + Mathf.Clamp(Mathf.DeltaAngle(a, b), -maxStep, maxStep), 360f); }
    static float Approach(float cur, float target, float dt, float tau) { return cur + (target - cur) * Mathf.Min(1f, dt / tau); }
    static ushort Sym(float v) { return (ushort)Mathf.RoundToInt(1500f + 500f * Mathf.Clamp(v, -1f, 1f)); }
    static ushort Unit(float v) { return (ushort)Mathf.RoundToInt(1000f + 1000f * Mathf.Clamp01(v)); }

    void Text(byte severity, string s)
    {
        if (bridge != null) bridge.SimText(severity, s);
        Debug.Log("[Sim] " + s);
    }

    static string Name(uint m)
    {
        switch (m)
        {
            case 5: return "FBWA"; case 17: return "QSTABILIZE"; case 18: return "QHOVER";
            case 19: return "QLOITER"; case 20: return "QLAND"; case 21: return "QRTL";
            default: return "MODE " + m;
        }
    }
}
```

## `Assets/Scripts/Mavlink/AircraftFollower.cs`

```csharp
using System;
using System.Collections.Generic;
using UnityEngine;

public class AircraftFollower : MonoBehaviour
{
    public enum TestPose { None, RollRight20, PitchUp20, YawEast90, Climb10m, East10m, North10m }

    public MavLinkBridge bridge;
    public float renderDelay = 0.03f;      // seconds behind the newest data
    public TestPose testPose = TestPose.None;
    public int LateFrames { get; private set; }

    struct TimedRot { public double t; public Quaternion q; }
    struct TimedPos { public double t; public Vector3 p; }

    readonly List<AttitudeSample> tmpAtt = new List<AttitudeSample>();
    readonly List<PositionSample> tmpPos = new List<PositionSample>();
    readonly List<TimedRot> rots = new List<TimedRot>();
    readonly List<TimedPos> poss = new List<TimedPos>();

    bool haveOffset; double offset, lastVehicleTime;
    bool haveOrigin; int lat0E7, lon0E7; double metresPerDegLat, metresPerDegLon;

    // MAVLink roll, pitch, yaw (radians, aeronautical frame) to a Unity rotation.
    public static Quaternion ToUnityRotation(float roll, float pitch, float yaw)
    {
        return Quaternion.Euler(-pitch * Mathf.Rad2Deg, yaw * Mathf.Rad2Deg, -roll * Mathf.Rad2Deg);
    }

    [ContextMenu("Reset Origin")]
    public void ResetOrigin() { haveOrigin = false; poss.Clear(); }

    Vector3 ToUnityPosition(PositionSample s)
    {
        if (!haveOrigin)
        {
            lat0E7 = s.latE7; lon0E7 = s.lonE7; haveOrigin = true;
            const double a = 6378137.0, e2 = 0.00669437999014;      // WGS84
            double lat = lat0E7 * 1e-7 * Math.PI / 180.0;
            double sin = Math.Sin(lat), w = 1.0 - e2 * sin * sin;
            double meridian = a * (1.0 - e2) / (w * Math.Sqrt(w));
            double primeVertical = a / Math.Sqrt(w);
            metresPerDegLat = meridian * Math.PI / 180.0;
            metresPerDegLon = primeVertical * Math.Cos(lat) * Math.PI / 180.0;
        }
        double north = (s.latE7 - lat0E7) * 1e-7 * metresPerDegLat;
        double east = (s.lonE7 - lon0E7) * 1e-7 * metresPerDegLon;
        return new Vector3((float)east, s.relAltMm * 0.001f, (float)north);   // x East, y Up, z North
    }

    // Maps a vehicle timestamp onto the vehicle clock in seconds, and tracks the clock offset.
    double Stamp(uint timeBootMs, double recvTime)
    {
        double vt = timeBootMs * 0.001;
        if (haveOffset && vt < lastVehicleTime - 1.0)      // the simulator restarted
        {
            rots.Clear(); poss.Clear(); haveOffset = false;
        }
        if (vt > lastVehicleTime || !haveOffset) lastVehicleTime = vt;
        double d = recvTime - vt;
        if (!haveOffset || d < offset) { offset = d; haveOffset = true; }   // least-delayed packet wins
        else offset += (d - offset) * 0.001;                                 // slow drift correction
        return vt;
    }

    void Update()
    {
        if (testPose != TestPose.None) { ApplyTestPose(); return; }
        if (bridge == null) return;

        tmpAtt.Clear(); bridge.DrainAttitude(tmpAtt);
        for (int i = 0; i < tmpAtt.Count; i++)
        {
            AttitudeSample s = tmpAtt[i];
            double t = Stamp(s.timeBootMs, s.recvTime);
            rots.Add(new TimedRot { t = t, q = ToUnityRotation(s.roll, s.pitch, s.yaw) });
        }
        tmpPos.Clear(); bridge.DrainPosition(tmpPos);
        for (int i = 0; i < tmpPos.Count; i++)
        {
            PositionSample s = tmpPos[i];
            if (s.latE7 == 0 && s.lonE7 == 0) continue;     // no position yet
            double t = Stamp(s.timeBootMs, s.recvTime);
            poss.Add(new TimedPos { t = t, p = ToUnityPosition(s) });
        }
        if (!haveOffset) return;

        double renderTime = MavLinkBridge.Now - offset - renderDelay;
        bool late = false;
        if (rots.Count > 0) transform.localRotation = SampleRot(renderTime, ref late);
        if (poss.Count > 0) transform.localPosition = SamplePos(renderTime, ref late);
        if (late) LateFrames++;
    }

    Quaternion SampleRot(double t, ref bool late)
    {
        while (rots.Count > 2 && rots[1].t <= t) rots.RemoveAt(0);
        if (rots.Count == 1 || t <= rots[0].t) return rots[0].q;
        TimedRot a = rots[0], b = rots[1];
        if (t >= b.t) { late = true; return b.q; }          // buffer ran dry: hold the newest pose
        return Quaternion.Slerp(a.q, b.q, (float)((t - a.t) / (b.t - a.t)));
    }

    Vector3 SamplePos(double t, ref bool late)
    {
        while (poss.Count > 2 && poss[1].t <= t) poss.RemoveAt(0);
        if (poss.Count == 1 || t <= poss[0].t) return poss[0].p;
        TimedPos a = poss[0], b = poss[1];
        if (t >= b.t) { late = true; return b.p; }
        return Vector3.Lerp(a.p, b.p, (float)((t - a.t) / (b.t - a.t)));
    }

    void ApplyTestPose()
    {
        const float d20 = 20f * Mathf.Deg2Rad, d90 = 90f * Mathf.Deg2Rad;
        Vector3 p = Vector3.zero; float roll = 0, pitch = 0, yaw = 0;
        switch (testPose)
        {
            case TestPose.RollRight20: roll = d20; break;
            case TestPose.PitchUp20: pitch = d20; break;
            case TestPose.YawEast90: yaw = d90; break;
            case TestPose.Climb10m: p = new Vector3(0, 10, 0); break;
            case TestPose.East10m: p = new Vector3(10, 0, 0); break;
            case TestPose.North10m: p = new Vector3(0, 0, 10); break;
        }
        transform.localPosition = p;
        transform.localRotation = ToUnityRotation(roll, pitch, yaw);
    }
}
```

## `Assets/Scripts/Mavlink/MavDebugPanel.cs`

```csharp
using System.Text;
using TMPro;
using UnityEngine;

public class MavDebugPanel : MonoBehaviour
{
    public MavLinkBridge bridge;
    public AircraftFollower follower;
    public TMP_Text text;

    MavStats prev;
    double prevTime;
    readonly StringBuilder sb = new StringBuilder(512);

    void Update()
    {
        double now = MavLinkBridge.Now;
        double dt = now - prevTime;
        if (dt < 1.0 || bridge == null || text == null) return;
        MavStats s = bridge.GetStats();
        MavState st = bridge.GetState();
        double age = s.lastFrameTime > 0 ? now - s.lastFrameTime : -1;

        sb.Length = 0;
        sb.Append("codec self-test: ").Append(s.selfTestPassed ? "PASS" : "FAIL").Append('\n');
        sb.Append("remote: ").Append(s.remote ?? "none").Append('\n');
        if (age < 0) sb.Append("link: NO PACKETS YET\n");
        else if (age > 2.0) sb.Append("link: LOST, age ").Append(age.ToString("F1")).Append(" s\n");
        else sb.Append("link age: ").Append((age * 1000).ToString("F0")).Append(" ms\n");
        sb.Append("Hz  HB ").Append(((s.nHeartbeat - prev.nHeartbeat) / dt).ToString("F1"))
          .Append("  ATT ").Append(((s.nAttitude - prev.nAttitude) / dt).ToString("F1"))
          .Append("  POS ").Append(((s.nPosition - prev.nPosition) / dt).ToString("F1"))
          .Append("  HUD ").Append(((s.nVfrHud - prev.nVfrHud) / dt).ToString("F1")).Append('\n');
        sb.Append("ok ").Append(s.ok).Append("  badCRC ").Append(s.badCrc).Append("  unknown ").Append(s.unknown)
          .Append("  v1 ").Append(s.v1).Append("  lost ").Append(s.seqLost).Append('\n');
        sb.Append("unsupported ").Append(s.unsupported).Append("  truncated ").Append(s.truncated)
          .Append("  garbage ").Append(s.garbage).Append('\n');
        sb.Append("vehicle ").Append(st.vehicleSys).Append('/').Append(st.vehicleComp)
          .Append("  mode ").Append(st.customMode).Append(st.Armed ? "  ARMED" : "  disarmed").Append('\n');
        const float r2d = Mathf.Rad2Deg;
        sb.Append("roll ").Append((st.attitude.roll * r2d).ToString("F1"))
          .Append("  pitch ").Append((st.attitude.pitch * r2d).ToString("F1"))
          .Append("  yaw ").Append((st.attitude.yaw * r2d).ToString("F1")).Append(" deg\n");
        if (follower != null)
        {
            Vector3 p = follower.transform.localPosition;
            sb.Append("east ").Append(p.x.ToString("F1")).Append("  up ").Append(p.y.ToString("F1"))
              .Append("  north ").Append(p.z.ToString("F1")).Append(" m\n");
            sb.Append("late frames ").Append(follower.LateFrames)
              .Append("  delay ").Append((follower.renderDelay * 1000).ToString("F0")).Append(" ms\n");
        }
        sb.Append("BAT ").Append(st.hasBattery ? st.batteryMv : 0).Append(" mV ").Append(st.batteryPct)
          .Append(" %  HOME ").Append(st.hasHome ? "yes" : "no").Append('\n');
        sb.Append("ext ").Append(st.hasExtState ? (st.vtolState + "/" + st.landedState) : "none")
          .Append("  sys ").Append(st.systemStatus).Append('\n');
        sb.Append("ack cmd ").Append(st.ackCommand).Append(" result ").Append(st.ackResult).Append('\n');
        sb.Append("text: ").Append(st.statusText ?? "").Append('\n');
        if (!string.IsNullOrEmpty(s.lastError)) sb.Append("error: ").Append(s.lastError);
        text.SetText(sb);

        prev = s; prevTime = now;
    }
}
```
