using System;
using System.Globalization;
using UnityEngine;

// GAME TRACK ONLY. A small kinematic stand-in for ArduPlane SITL (QuadPlane frame). It reads the 8 RC
// channels of VirtualRadio the way ArduPlane does (FLTMODE slots on channel 8, RC7_OPTION 153 arm switch
// on channel 7, RC failsafe when channels stop), runs a mode-based motion model, and publishes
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
    int lastBand = -1, lastArmPos = -1;
    bool armSeenLow;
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
        lastBand = -1; lastArmPos = -1; armSeenLow = false;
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

        int a = rc[6] > 1800 ? 2 : rc[6] < 1200 ? 0 : 1;   // RC7_OPTION 153: arm above 1800, disarm below 1200
        if (a != lastArmPos)
        {
            bool first = lastArmPos < 0;
            lastArmPos = a;
            if (a == 0) { armSeenLow = true; if (armed) Disarm("Disarming motors"); }
            else if (a == 2 && !first && armSeenLow) TryArm();   // the switch must be seen low once after boot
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
