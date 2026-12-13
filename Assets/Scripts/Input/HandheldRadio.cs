using UnityEngine;
using UnityEngine.SceneManagement;

// A 3D RadioMaster Pocket held in front of the pilot (Resources/RadioMasterPocket, built by Tools > Radio > Build
// RadioMaster model). Its two sticks move with the real radio (RcInput), mode 2: left stick throttle (up/down) and
// rudder (left/right), right stick pitch and roll. It sits low in the view and turns with the head only when the head
// has turned away by more than followDeg, so it stays steady while looking around.
// Created by itself in every scene that has a main camera; turn it off with `spawn` on the prefab.
public class HandheldRadio : MonoBehaviour
{
    public Transform leftGimbal, rightGimbal;    // pivots in the gimbals; local +z = towards the antenna, +x = right
    public float maxDeg = 25f;                   // stick tilt at full deflection
    public bool pitchHighIsStickBack = true;     // RC channel 2 high PWM = stick pulled back (same as the starting guide)
    public float distance = 0.40f, down = 0.20f; // m in front of and below the eyes (about 27 degrees down)
    public float tiltDeg = 50f;                  // face turned up towards the eyes (0 = face up, 90 = facing the pilot)
    public float followDeg = 30f, followSpeed = 4f;
    public bool spawn = true;

    Transform head;
    float yaw;
    bool placed;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot()
    {
        SceneManager.sceneLoaded += (s, m) => Ensure();
        Ensure();
    }

    static void Ensure()
    {
        if (FindFirstObjectByType<HandheldRadio>(FindObjectsInactive.Include) != null) return;
        var prefab = Resources.Load<HandheldRadio>("RadioMasterPocket");
        if (prefab == null || !prefab.spawn) return;
        Instantiate(prefab).name = "RadioMasterPocket";
    }

    void Awake() { if (GetComponent<RadioCues>() == null) gameObject.AddComponent<RadioCues>(); }   // step arrows on the radio

    void LateUpdate()
    {
        if (head == null) { Camera c = Camera.main; if (c == null) return; head = c.transform; }
        float headYaw = Flat(head.forward);
        if (!placed) { yaw = headYaw; placed = true; }
        float off = Mathf.DeltaAngle(yaw, headYaw);
        if (Mathf.Abs(off) > followDeg) yaw += (off - Mathf.Sign(off) * followDeg);
        yaw = Mathf.LerpAngle(yaw, headYaw, Mathf.Clamp01(Time.unscaledDeltaTime * followSpeed * Mathf.Abs(off) / 90f));
        Quaternion body = Quaternion.Euler(0f, yaw, 0f);
        Vector3 target = head.position + body * new Vector3(0f, -down, distance);
        Quaternion rot = body * Quaternion.Euler(-tiltDeg, 0f, 0f);
        float k = Mathf.Clamp01(Time.unscaledDeltaTime * 12f);
        transform.SetPositionAndRotation(Vector3.Lerp(transform.position == Vector3.zero ? target : transform.position, target, k),
                                         Quaternion.Slerp(transform.rotation, rot, k));
        Sticks();
    }

    void Sticks()
    {
        RcInput rc = RcInput.Current;
        bool ok = rc != null && rc.Connected;
        float thr = ok ? rc.Throttle01 * 2f - 1f : -1f;          // throttle stays where it is left: shown at the bottom when off
        float yawIn = ok ? rc.Yaw : 0f;
        float fwd = ok ? (pitchHighIsStickBack ? -rc.Pitch : rc.Pitch) : 0f;
        float roll = ok ? rc.Roll : 0f;
        if (leftGimbal != null) leftGimbal.localRotation = Tilt(thr, yawIn);
        if (rightGimbal != null) rightGimbal.localRotation = Tilt(fwd, roll);
    }

    // forward: +1 = stick pushed towards the antenna; side: +1 = stick to the right
    Quaternion Tilt(float forward, float side)
    {
        return Quaternion.Euler(Mathf.Clamp(forward, -1f, 1f) * maxDeg, 0f, -Mathf.Clamp(side, -1f, 1f) * maxDeg);
    }

    static float Flat(Vector3 f) { return Mathf.Atan2(f.x, f.z) * Mathf.Rad2Deg; }
}
