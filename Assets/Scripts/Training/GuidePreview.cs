using TMPro;
using UnityEngine;

// A small live copy of the quadplane next to the starting guide, so a beginner sees what each stick does to the
// aircraft: the matching control surface moves and the whole aircraft reacts as it does in a hover mode (QLOITER):
//   throttle  climbs / holds height / descends, props speed up or slow down
//   rudder    turns on the spot (yaw); let go and the turn stops
//   elevator  nose down and forward, or nose up and back
//   aileron   wings bank and the aircraft slides sideways
// Only the control a slide is about moves the copy; the others stay neutral. A caption underneath says what happens.
// Made at runtime by StartingGuide from the scene aircraft (Aircraft/Visual): a copy with its scripts and colliders off,
// so the real aircraft and SITL are never touched.
public class GuidePreview : MonoBehaviour
{
    public float span = 0.6f;              // wingspan of the copy, metres
    public float maxBank = 25f, maxPitch = 20f, yawRate = 90f;
    public float climbRate = 0.25f, maxClimb = 0.25f, maxSink = 0.18f, drift = 0.12f;

    Transform motion, model;
    TextMeshProUGUI caption;
    ControlSurface[] surfaces;
    Quaternion[] surfaceRest;
    PropSpinner[] props;
    float height, heading, bank, pitch, side, forward, propSpeed;

    // Builds the copy next to `panel` (the home page canvas). Returns null when the scene has no aircraft.
    public static GuidePreview Create(RectTransform panel, TMP_FontAsset font)
    {
        Transform visual = FindVisual();
        if (visual == null || panel == null) { Debug.LogWarning("GuidePreview: no Aircraft/Visual in the scene, no 3D preview."); return null; }

        var root = new GameObject("GuidePreview");
        var p = root.AddComponent<GuidePreview>();
        p.Build(visual, panel, font);
        return p;
    }

    static Transform FindVisual()
    {
        var crash = FindFirstObjectByType<AircraftFollower>(FindObjectsInactive.Include);
        if (crash != null)
        {
            Transform v = crash.transform.Find("Visual");
            if (v != null) return v;
        }
        GameObject go = GameObject.Find("Aircraft/Visual");
        return go != null ? go.transform : null;
    }

    void Build(Transform visual, RectTransform panel, TMP_FontAsset font)
    {
        Transform aircraft = visual.parent != null ? visual.parent : visual;

        // view (placed by the panel) > motion (what the sticks do) > model (the copy, centred and scaled)
        motion = new GameObject("Motion").transform;
        motion.SetParent(transform, false);
        model = Instantiate(visual.gameObject).transform;
        model.name = "QuadplaneCopy";
        foreach (Collider c in model.GetComponentsInChildren<Collider>(true)) Destroy(c);
        foreach (Rigidbody r in model.GetComponentsInChildren<Rigidbody>(true)) Destroy(r);
        foreach (Light l in model.GetComponentsInChildren<Light>(true)) l.enabled = false;
        surfaces = model.GetComponentsInChildren<ControlSurface>(true);
        props = model.GetComponentsInChildren<PropSpinner>(true);
        foreach (MonoBehaviour b in model.GetComponentsInChildren<MonoBehaviour>(true)) b.enabled = false;   // we drive it
        model.gameObject.SetActive(true);

        // Same pose relative to the aircraft body frame (nose +Z, up +Y, right +X), then centre and scale it.
        model.SetParent(motion, false);
        model.localPosition = aircraft.InverseTransformPoint(visual.position);
        model.localRotation = Quaternion.Inverse(aircraft.rotation) * visual.rotation;
        model.localScale = Vector3.Scale(visual.lossyScale, new Vector3(1f / aircraft.lossyScale.x, 1f / aircraft.lossyScale.y, 1f / aircraft.lossyScale.z));
        Bounds b2 = new Bounds(); bool any = false;
        foreach (Renderer r in model.GetComponentsInChildren<Renderer>())
        {
            if (!r.enabled || !r.gameObject.activeInHierarchy) continue;
            if (!any) { b2 = r.bounds; any = true; } else b2.Encapsulate(r.bounds);
        }
        if (any)
        {
            float k = span / Mathf.Max(0.01f, Mathf.Max(b2.size.x, b2.size.z));
            model.localScale *= k;
            model.localPosition = (model.localPosition - b2.center) * k;
        }
        surfaceRest = new Quaternion[surfaces.Length];
        for (int i = 0; i < surfaces.Length; i++) surfaceRest[i] = surfaces[i].transform.localRotation;

        // Beside the panel's right edge, a little towards the viewer, seen from behind and slightly above.
        transform.SetPositionAndRotation(panel.TransformPoint(new Vector3(panel.rect.xMax + 380f, -60f, -300f)),
                                         panel.rotation * Quaternion.Euler(18f, -25f, 0f));

        // Caption: a small world-space canvas under the copy, facing the viewer like the panel.
        var cgo = new GameObject("Caption", typeof(RectTransform));
        cgo.transform.SetParent(transform.parent, false);
        var canvas = cgo.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.WorldSpace;
        var crt = (RectTransform)cgo.transform;
        crt.sizeDelta = new Vector2(760f, 220f);
        crt.localScale = panel.lossyScale;
        crt.SetPositionAndRotation(panel.TransformPoint(new Vector3(panel.rect.xMax + 380f, -400f, -300f)), panel.rotation);
        cgo.transform.SetParent(transform, true);
        caption = new GameObject("Text", typeof(RectTransform)).AddComponent<TextMeshProUGUI>();
        caption.transform.SetParent(crt, false);
        var trt = caption.rectTransform;
        trt.anchorMin = Vector2.zero; trt.anchorMax = Vector2.one; trt.offsetMin = trt.offsetMax = Vector2.zero;
        if (font != null) caption.font = font;
        caption.fontSize = 34f;
        caption.alignment = TextAlignmentOptions.Top;
        caption.textWrappingMode = TextWrappingModes.Normal;
        caption.richText = true;
        caption.raycastTarget = false;
    }

    public void ResetPose() { height = heading = bank = pitch = side = forward = 0f; }

    // Called every frame by the guide. Sticks: ail/rud -1 left..+1 right, up +1 = right stick forward, thr 0..1.
    // pitchPwm is the elevator in RC-channel sense, for the elevator surface. lit = which controls this slide shows.
    public void Drive(StartingGuide.Lit lit, float ail, float up, float rud, float thr, float pitchPwm, bool armPractice, bool armed, string text)
    {
        bool showAil = (lit & StartingGuide.Lit.Aileron) != 0, showPitch = (lit & StartingGuide.Lit.Pitch) != 0;
        bool showRud = (lit & StartingGuide.Lit.Rudder) != 0, showThr = (lit & StartingGuide.Lit.Throttle) != 0;
        if (armPractice) { showAil = showPitch = showThr = false; showRud = true; }
        float a = showAil ? ail : 0f, u = showPitch ? up : 0f, r = showRud ? rud : 0f;
        float dt = Time.unscaledDeltaTime;

        // Whole-aircraft response (hover mode). In the arming practice the aircraft stays on the ground.
        if (!armPractice)
        {
            float climb = showThr ? Mathf.Clamp((thr - 0.5f) * 2f, -1f, 1f) : 0f;
            if (Mathf.Abs(climb) < 0.1f) climb = 0f;
            height = Mathf.Clamp(height + climb * climbRate * dt, -maxSink, maxClimb);
            heading += r * yawRate * dt;
        }
        bank = Mathf.Lerp(bank, a * maxBank, 4f * dt);
        pitch = Mathf.Lerp(pitch, u * maxPitch, 4f * dt);
        side = Mathf.Lerp(side, a * drift, 2f * dt);
        forward = Mathf.Lerp(forward, u * drift, 2f * dt);

        Quaternion yaw = Quaternion.Euler(0f, heading, 0f);
        motion.localPosition = new Vector3(0f, height, 0f) + yaw * new Vector3(side, 0f, forward);
        motion.localRotation = yaw * Quaternion.Euler(pitch, 0f, -bank);   // stick forward: nose down; stick right: right wing down

        // Control surfaces: SERVO1 aileron, SERVO2 elevator, SERVO4 rudder (ArduPlane), same sense as the RC channels.
        for (int i = 0; i < surfaces.Length; i++)
        {
            ControlSurface s = surfaces[i];
            float n = s.output == 1 ? a : s.output == 2 ? (showPitch ? pitchPwm : 0f) : s.output == 4 ? r : 0f;
            s.transform.localRotation = surfaceRest[i] * Quaternion.AngleAxis(s.sign * n * s.maxDeflectionDeg, s.hingeAxis);
        }

        // Lift motors (SERVO5-8): speed follows the throttle; in the arming practice they idle only while armed.
        float target = armPractice ? (armed ? 0.25f : 0f) : showThr ? 0.2f + 0.8f * thr : 0.45f;
        propSpeed = Mathf.MoveTowards(propSpeed, target, 2f * dt);
        foreach (PropSpinner p in props)
        {
            if (p.output < 5) continue;              // pusher (SERVO3) stays still in hover modes
            p.transform.Rotate(p.axis, p.direction * propSpeed * p.maxDegPerSec * dt, Space.Self);
            bool fast = propSpeed > 0.15f;
            if (p.blurDisc != null) p.blurDisc.SetActive(fast);
            if (p.blades != null) p.blades.SetActive(!fast);
        }

        if (caption != null && caption.text != text) caption.text = text;
    }
}
