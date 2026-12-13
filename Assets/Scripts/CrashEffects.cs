using System;
using System.Collections.Generic;
using UnityEngine;

// Crash break-up: on a hard ground contact (from FlightView telemetry) or on hitting an obstacle (hangar, tree,
// pole, hill), the visible aircraft is replaced by copies of its own parts, each a physics body that tumbles,
// bounces and comes to rest. Physics drives only these pieces: the flight itself stays with the autopilot
// (stand-in simulator now, SITL from stage 10), and nothing here moves the XR Origin (stage 8 rule).
// On an obstacle hit a forced disarm is sent, so the autopilot's vehicle stops flying too.
// Not part of the stage guides: added on request for the visual polish pass.
[DefaultExecutionOrder(100)]   // runs after VisibilityAid and AircraftFollower
public class CrashEffects : MonoBehaviour
{
    [Serializable]
    public class PartGroup
    {
        public string name;
        public Transform[] members;   // transforms under Visual that break off together
        public bool splitLeftRight;   // cut into a left and a right piece at the centre line (the wing)
    }

    public FlightView view;
    public MavLinkBridge bridge;          // for the forced disarm after an obstacle hit
    public ScenarioRunner runner;         // optional: a lesson reset restores the aircraft
    public Transform visual;              // Aircraft/Visual
    public PartGroup[] parts;
    public GameObject[] lights;           // LightL, LightR, Strobe: left out of the pieces, off while crashed
    public GameObject[] hideWhileCrashed; // e.g. the blob shadow
    public AudioClip impactClip;          // optional: a recorded CC0 impact sound
    [Range(0f, 1f)] public float impactVolume = 0.9f;
    public float groundY = 0f;            // world height of the ground under the field

    [Header("Impact thresholds (same as SimAirframe)")]
    public float crashDescent = 3f;       // m/s vertical at ground contact
    public float crashGroundSpeed = 5f;   // m/s horizontal at ground contact
    public float crashBankDeg = 35f;      // bank at ground contact
    public float obstacleMinHeight = 0.3f; // colliders lower than this above the ground do not count as obstacles

    [Header("Pieces")]
    public float density = 80f;           // kg per m3 of piece bounds (foam airframe)
    public float minMass = 0.03f, maxMass = 1.5f;
    public float scatterSpeed = 1.5f;     // m/s outward from the centre, added to the aircraft velocity
    public float spinSpeed = 6f;          // rad/s random spin
    public float bounciness = 0.15f, friction = 0.6f;

    public bool Crashed { get; private set; }
    public string LastCause { get; private set; } = "";
    public event Action<string> CrashHappened;   // cause; CrashRecovery fails the run and brings the aircraft back to the pad

    readonly List<GameObject> pieces = new List<GameObject>();
    readonly List<Renderer> hidden = new List<Renderer>();
    readonly List<bool> hiddenWas = new List<bool>();
    readonly Queue<KeyValuePair<float, Vector3>> vels = new Queue<KeyValuePair<float, Vector3>>();
    PhysicsMaterial pieceMat;
    AudioSource audioSrc;
    Vector3 lastPos;
    bool airborne, havePos;
    float peakDescent, peakSpeed, peakBank, peakTime;

    void Awake()
    {
        pieceMat = new PhysicsMaterial("CrashPiece")
        {
            bounciness = bounciness, dynamicFriction = friction, staticFriction = friction,
            bounceCombine = PhysicsMaterialCombine.Average, frictionCombine = PhysicsMaterialCombine.Average
        };
        audioSrc = gameObject.AddComponent<AudioSource>();
        audioSrc.playOnAwake = false;
        audioSrc.spatialBlend = 1f;
        audioSrc.rolloffMode = AudioRolloffMode.Logarithmic;
        audioSrc.minDistance = 5f;
        audioSrc.maxDistance = 400f;

        // Obstacle sensor: a trigger box around the aircraft, moved with it (kinematic, never simulated).
        var rb = gameObject.AddComponent<Rigidbody>();
        rb.isKinematic = true;
        rb.useGravity = false;
        var box = gameObject.AddComponent<BoxCollider>();
        box.isTrigger = true;
        Bounds b = LocalBounds();
        box.center = b.center;
        box.size = b.size;
    }

    void OnEnable() { if (runner != null) runner.StateChanged += OnRunState; }
    void OnDisable() { if (runner != null) runner.StateChanged -= OnRunState; }
    void OnDestroy() { ClearPieces(); }

    void OnRunState(RunState s) { if (s == RunState.Resetting && Crashed) Restore(); }

    void LateUpdate()
    {
        // Velocity of the rendered aircraft, kept for 0.3 s so the speed just before contact is known.
        float now = Time.time, dt = Mathf.Max(Time.deltaTime, 1e-4f);
        Vector3 pos = transform.position;
        bool jumped = havePos && (pos - lastPos).magnitude > 5f;   // a reset or reboot moved it to the pad
        if (havePos && !jumped) vels.Enqueue(new KeyValuePair<float, Vector3>(now, (pos - lastPos) / dt));
        while (vels.Count > 0 && now - vels.Peek().Key > 0.3f) vels.Dequeue();
        lastPos = pos; havePos = true;

        if (view == null) return;
        FlightSample f = view.Current;

        if (Crashed)
        {
            if (f.armed || !f.linkUp || jumped) { Restore(); return; }
            for (int i = 0; i < hidden.Count; i++) if (hidden[i] != null) hidden[i].enabled = false;
            foreach (GameObject g in lights) if (g != null) g.SetActive(false);
            return;
        }
        if (!f.linkUp || !f.posValid) { airborne = false; return; }

        // Peaks of the last half second, so the values just before contact count.
        if (now - peakTime > 0.5f) { peakDescent = 0f; peakSpeed = 0f; peakBank = 0f; peakTime = now; }
        peakDescent = Mathf.Max(peakDescent, -f.climb);
        peakSpeed = Mathf.Max(peakSpeed, f.groundspeed);
        peakBank = Mathf.Max(peakBank, Mathf.Abs(f.rollDeg));

        if (f.up > 1.0f) airborne = true;
        else if (airborne && f.up < 0.4f)
        {
            airborne = false;
            if (peakDescent > crashDescent || peakSpeed > crashGroundSpeed || peakBank > crashBankDeg)
                Crash("Hit the ground", false);
        }
    }

    void OnTriggerEnter(Collider other)
    {
        if (Crashed || other.isTrigger || other.attachedRigidbody != null) return;   // pieces, sensors, moving things
        if (other.bounds.max.y < groundY + obstacleMinHeight) return;                // ground, pad, runway, markers
        Crash("Hit " + other.name, true);
    }

    void Crash(string cause, bool obstacle)
    {
        Crashed = true;
        LastCause = cause;
        Vector3 v = ImpactVelocity();
        BreakUp(v);
        HideAircraft();
        if (obstacle && bridge != null && view != null && view.Current.armed)
            bridge.SendCommand(MavCodec.CmdComponentArmDisarm, 0f, 21196f);   // 21196 = force, also in flight
        if (impactClip != null) audioSrc.PlayOneShot(impactClip, impactVolume);
        if (CrashHappened != null) CrashHappened(cause);
        Debug.Log("CrashEffects: " + cause + " at " + v.magnitude.ToString("F1") + " m/s, " + pieces.Count + " pieces");
    }

    void Restore()
    {
        Crashed = false;
        ClearPieces();
        for (int i = 0; i < hidden.Count; i++) if (hidden[i] != null) hidden[i].enabled = hiddenWas[i];
        hidden.Clear(); hiddenWas.Clear();
        foreach (GameObject g in lights) if (g != null) g.SetActive(true);   // VisibilityAid takes over again
        foreach (GameObject g in hideWhileCrashed) if (g != null) g.SetActive(true);
        airborne = false;
    }

    [ContextMenu("Test crash here")]
    void TestCrash() { if (Application.isPlaying && !Crashed) Crash("Test", false); }

    [ContextMenu("Test restore")]
    void TestRestore() { if (Application.isPlaying && Crashed) Restore(); }

    // ---------- break-up ----------

    Vector3 ImpactVelocity()
    {
        Vector3 best = Vector3.zero;
        foreach (var kv in vels) if (kv.Value.sqrMagnitude > best.sqrMagnitude) best = kv.Value;
        return best;
    }

    void HideAircraft()
    {
        hidden.Clear(); hiddenWas.Clear();
        foreach (Renderer r in visual.GetComponentsInChildren<Renderer>(true)) { hidden.Add(r); hiddenWas.Add(r.enabled); r.enabled = false; }
        foreach (GameObject g in lights) if (g != null) g.SetActive(false);
        foreach (GameObject g in hideWhileCrashed) if (g != null) g.SetActive(false);
    }

    void BreakUp(Vector3 aircraftVel)
    {
        ClearPieces();
        if (visual == null || parts == null) return;
        var otherMembers = new HashSet<Transform>();
        foreach (PartGroup g in parts) foreach (Transform m in g.members) if (m != null) otherMembers.Add(m);
        foreach (GameObject l in lights) if (l != null) otherMembers.Add(l.transform);

        Vector3 centre = visual.position;
        foreach (PartGroup g in parts)
        {
            if (g.members == null || g.members.Length == 0) continue;
            if (g.splitLeftRight) { MakePiece(g, -1, otherMembers, centre, aircraftVel); MakePiece(g, 1, otherMembers, centre, aircraftVel); }
            else MakePiece(g, 0, otherMembers, centre, aircraftVel);
        }
    }

    void MakePiece(PartGroup g, int side, HashSet<Transform> otherMembers, Vector3 centre, Vector3 aircraftVel)
    {
        var root = new GameObject("CrashPiece_" + g.name + (side < 0 ? "_L" : side > 0 ? "_R" : ""));
        root.transform.SetPositionAndRotation(visual.position, visual.rotation);
        foreach (Transform m in g.members)
        {
            if (m == null) continue;
            Transform c = Instantiate(m.gameObject, m.position, m.rotation).transform;
            c.localScale = m.lossyScale;
            c.SetParent(root.transform, true);
            CleanCopy(m, c, g.members, otherMembers);
            if (side != 0) CutToSide(c, side);
        }
        var filters = root.GetComponentsInChildren<MeshFilter>();
        if (filters.Length == 0) { Destroy(root); return; }

        float volume = 0f;
        foreach (MeshFilter mf in filters)
        {
            var bc = mf.gameObject.AddComponent<BoxCollider>();   // fits the mesh bounds
            bc.sharedMaterial = pieceMat;
            Vector3 s = Vector3.Scale(bc.size, mf.transform.lossyScale);
            volume += Mathf.Abs(s.x * s.y * s.z);
            var r = mf.GetComponent<Renderer>();
            if (r != null) r.enabled = true;
        }
        var rb = root.AddComponent<Rigidbody>();
        rb.mass = Mathf.Clamp(volume * density, minMass, maxMass);
        rb.linearDamping = 0.05f;
        rb.angularDamping = 0.3f;
        rb.interpolation = RigidbodyInterpolation.Interpolate;
        rb.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
        rb.maxDepenetrationVelocity = 2f;

        Vector3 out_ = rb.worldCenterOfMass - centre;
        out_ = out_.sqrMagnitude > 1e-4f ? out_.normalized : UnityEngine.Random.onUnitSphere;
        rb.linearVelocity = aircraftVel + out_ * scatterSpeed + UnityEngine.Random.insideUnitSphere * 0.5f;
        rb.angularVelocity = UnityEngine.Random.insideUnitSphere * spinSpeed;
        pieces.Add(root);
    }

    // Removes from a copy: other groups' members, lights, cameras, audio and all scripts; shows solid prop blades.
    void CleanCopy(Transform original, Transform copy, Transform[] ownMembers, HashSet<Transform> otherMembers)
    {
        Transform[] o = original.GetComponentsInChildren<Transform>(true);
        Transform[] c = copy.GetComponentsInChildren<Transform>(true);
        var map = new Dictionary<Transform, Transform>();
        for (int i = 0; i < o.Length && i < c.Length; i++) map[o[i]] = c[i];

        // Removed at once (not at the end of the frame), so the piece's colliders and mass see only what is left.
        foreach (PropSpinner ps in original.GetComponentsInChildren<PropSpinner>(true))
        {
            if (ps.blades != null && map.TryGetValue(ps.blades.transform, out Transform bl)) bl.gameObject.SetActive(true);
            if (ps.blurDisc != null && map.TryGetValue(ps.blurDisc.transform, out Transform bd) && bd != null) DestroyImmediate(bd.gameObject);
        }
        for (int i = 1; i < o.Length; i++)   // index 0 is the member itself
        {
            if (c[i] == null) continue;      // already gone with a removed parent
            bool foreign = otherMembers.Contains(o[i]) && Array.IndexOf(ownMembers, o[i]) < 0;
            if (foreign || o[i].GetComponent<Camera>() != null) DestroyImmediate(c[i].gameObject);
        }
        foreach (MonoBehaviour mb in copy.GetComponentsInChildren<MonoBehaviour>(true)) DestroyImmediate(mb);
        foreach (AudioSource a in copy.GetComponentsInChildren<AudioSource>(true)) DestroyImmediate(a);
        foreach (Collider col in copy.GetComponentsInChildren<Collider>(true)) DestroyImmediate(col);
    }

    // Keeps the part of a copy on one side of the aircraft centre line (Visual local x): parts wholly on the
    // other side are removed, parts across the line are shortened. Exact for box parts; a real wing mesh that is
    // one object is squeezed instead of cut, so turn Split Left Right off or split the mesh in the model.
    void CutToSide(Transform copy, int side)
    {
        foreach (MeshFilter mf in copy.GetComponentsInChildren<MeshFilter>(true))
        {
            Bounds mb = mf.sharedMesh != null ? mf.sharedMesh.bounds : new Bounds(Vector3.zero, Vector3.one);
            float minX = float.MaxValue, maxX = float.MinValue;
            for (int i = 0; i < 8; i++)
            {
                Vector3 corner = mb.center + Vector3.Scale(mb.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                float x = visual.InverseTransformPoint(mf.transform.TransformPoint(corner)).x;
                minX = Mathf.Min(minX, x); maxX = Mathf.Max(maxX, x);
            }
            float keepMin = side > 0 ? Mathf.Max(minX, 0f) : minX;
            float keepMax = side > 0 ? maxX : Mathf.Min(maxX, 0f);
            if (keepMax - keepMin <= 1e-4f) { DestroyImmediate(mf.gameObject); continue; }
            float frac = (keepMax - keepMin) / Mathf.Max(maxX - minX, 1e-4f);
            if (frac >= 0.999f) continue;
            Vector3 ls = mf.transform.localScale; ls.x *= frac; mf.transform.localScale = ls;
            float shift = (keepMin + keepMax) * 0.5f - (minX + maxX) * 0.5f;
            mf.transform.position += visual.TransformVector(new Vector3(shift, 0f, 0f));
        }
    }

    void ClearPieces()
    {
        foreach (GameObject p in pieces) if (p != null) Destroy(p);
        pieces.Clear();
    }

    // Aircraft bounds in its own local space, from the Visual meshes (for the obstacle sensor).
    Bounds LocalBounds()
    {
        bool any = false;
        var b = new Bounds();
        if (visual != null)
            foreach (MeshFilter mf in visual.GetComponentsInChildren<MeshFilter>(true))
            {
                if (mf.sharedMesh == null) continue;
                Bounds mb = mf.sharedMesh.bounds;
                for (int i = 0; i < 8; i++)
                {
                    Vector3 corner = mb.center + Vector3.Scale(mb.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                    Vector3 p = transform.InverseTransformPoint(mf.transform.TransformPoint(corner));
                    if (!any) { b = new Bounds(p, Vector3.zero); any = true; } else b.Encapsulate(p);
                }
            }
        if (!any) b = new Bounds(Vector3.zero, new Vector3(2f, 0.3f, 1.3f));
        return b;
    }
}
