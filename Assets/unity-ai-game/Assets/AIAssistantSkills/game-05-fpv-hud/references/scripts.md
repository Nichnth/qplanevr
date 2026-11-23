# Code for game-05-fpv-hud
Every file of this stage, complete. Create each one at exactly the path in its heading, with exactly this content. Do not change, merge or reformat the code.

## `Assets/Scripts/FpvCamera.cs`

```csharp
using System.Collections;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

// Renders the nose camera to a small RenderTexture, mono, every N frames, only while the panel is visible.
[RequireComponent(typeof(Camera))]
public class FpvCamera : MonoBehaviour
{
    public enum Mode { RenderRequest, ToggleEnabled }
    public Mode mode = Mode.RenderRequest;
    public GameObject panel;            // FpvPanel root; nothing is rendered while it is hidden
    public RawImage target;             // RawImage on the panel
    public int width = 480, height = 360;
    public int everyNFrames = 2;        // 2 = 36 Hz at 72 fps
    public float verticalFov = 60f;
    public int Rendered { get; private set; }

    static readonly ProfilerMarker Marker = new ProfilerMarker("FPV.Render");
    Camera cam;
    RenderTexture rt;
    UniversalRenderPipeline.SingleCameraRequest request;

    void Awake()
    {
        cam = GetComponent<Camera>();
        rt = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32);
        rt.name = "FpvRT";
        rt.antiAliasing = 1;
        rt.useMipMap = false;
        rt.Create();

        cam.targetTexture = rt;                       // a camera with a target texture renders mono
        cam.stereoTargetEye = StereoTargetEyeMask.None;
        cam.fieldOfView = verticalFov;
        cam.nearClipPlane = 0.05f;
        cam.farClipPlane = 2000f;
        cam.clearFlags = CameraClearFlags.Skybox;     // full clear every render
        cam.depth = -10f;
        int ui = LayerMask.NameToLayer("UI");
        if (ui >= 0) cam.cullingMask &= ~(1 << ui);   // never draw the panel into its own image

        var d = cam.GetUniversalAdditionalCameraData();
        d.renderType = CameraRenderType.Base;
        d.allowXRRendering = false;
        d.renderShadows = false;
        d.renderPostProcessing = false;
        d.antialiasing = AntialiasingMode.None;
        d.requiresDepthTexture = false;
        d.requiresColorTexture = false;

        cam.enabled = false;                          // rendered manually below
        if (target != null) target.texture = rt;
        request = new UniversalRenderPipeline.SingleCameraRequest { destination = rt };
    }

    void OnEnable() { StartCoroutine(RenderLoop()); }
    void OnDisable() { StopAllCoroutines(); }       // avoids a second loop after disable/enable

    bool Due()
    {
        bool visible = panel == null || panel.activeInHierarchy;
        return visible && Time.frameCount % Mathf.Max(1, everyNFrames) == 0;
    }

    IEnumerator RenderLoop()
    {
        var eof = new WaitForEndOfFrame();
        while (true)
        {
            yield return eof;
            if (mode != Mode.RenderRequest || !Due()) continue;
            if (!RenderPipeline.SupportsRenderRequest(cam, request))
            {
                Debug.LogWarning("FpvCamera: render request not supported, switching to ToggleEnabled");
                mode = Mode.ToggleEnabled;
                continue;
            }
            using (Marker.Auto()) RenderPipeline.SubmitRenderRequest(cam, request);
            Rendered++;
        }
    }

    // Fallback mode: let URP render the camera in its normal loop on the frames that are due.
    void LateUpdate()
    {
        if (mode != Mode.ToggleEnabled) return;
        cam.enabled = Due();
        if (cam.enabled) Rendered++;
    }

    void OnDestroy()
    {
        if (cam != null) cam.targetTexture = null;
        if (rt != null) { rt.Release(); Destroy(rt); }
    }
}
```

## `Assets/Scripts/FpvHud.cs`

```csharp
using System;
using System.Globalization;
using TMPro;
using UnityEngine;

public class FpvHud : MonoBehaviour
{
    public MavLinkBridge bridge;
    public TMP_Text modeText, armText, batteryText, bottomText, banner;
    public float updateHz = 10f;
    public float linkTimeoutSeconds = 2f;
    public int lowBatteryPercent = 30;

    static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
    static readonly Color ArmedColor = new Color(1f, 0.45f, 0.2f), SafeColor = new Color(0.6f, 1f, 0.6f);
    float next;
    bool haveFirst; int firstLatE7, firstLonE7;

    public static string ModeName(uint m)
    {
        switch (m)
        {
            case 0: return "MANUAL"; case 1: return "CIRCLE"; case 2: return "STABILIZE";
            case 3: return "TRAINING"; case 4: return "ACRO"; case 5: return "FBWA";
            case 6: return "FBWB"; case 7: return "CRUISE"; case 8: return "AUTOTUNE";
            case 10: return "AUTO"; case 11: return "RTL"; case 12: return "LOITER";
            case 13: return "TAKEOFF"; case 14: return "AVOID_ADSB"; case 15: return "GUIDED";
            case 16: return "INITIALISING"; case 17: return "QSTABILIZE"; case 18: return "QHOVER";
            case 19: return "QLOITER"; case 20: return "QLAND"; case 21: return "QRTL";
            case 22: return "QAUTOTUNE"; case 23: return "QACRO"; case 24: return "THERMAL";
            case 25: return "LOITER_ALT_QLAND"; case 26: return "AUTOLAND";
            default: return "MODE " + m;
        }
    }

    // Flat-earth distance, fine for the few kilometres of a training field.
    public static double DistanceM(int latAE7, int lonAE7, int latBE7, int lonBE7)
    {
        const double R = 6371000.0, k = 1e-7 * Math.PI / 180.0;
        double dLat = (latBE7 - latAE7) * k;
        double dLon = (lonBE7 - lonAE7) * k * Math.Cos(latAE7 * k);
        return R * Math.Sqrt(dLat * dLat + dLon * dLon);
    }

    void Update()
    {
        if (bridge == null || Time.unscaledTime < next) return;
        next = Time.unscaledTime + 1f / Mathf.Max(1f, updateHz);

        MavState s = bridge.GetState();
        MavStats st = bridge.GetStats();
        bool link = s.hasHeartbeat && MavLinkBridge.Now - st.lastFrameTime < linkTimeoutSeconds;
        banner.text = link ? "" : "NO LINK";
        if (!s.hasHeartbeat) { modeText.text = "--"; armText.text = ""; batteryText.text = ""; bottomText.text = ""; return; }

        modeText.text = ModeName(s.customMode);
        armText.text = s.Armed ? "ARMED" : "DISARMED";
        armText.color = s.Armed ? ArmedColor : SafeColor;

        if (!s.hasBattery) { batteryText.text = "BAT --"; batteryText.color = Color.white; }
        else if (s.batteryMv == 0 || s.batteryMv == ushort.MaxValue) { batteryText.text = "BAT n/a"; batteryText.color = Color.white; }
        else
        {
            string v = (s.batteryMv / 1000f).ToString("0.0", Inv) + "V";
            batteryText.text = s.batteryPct >= 0 ? v + " " + s.batteryPct + "%" : v;
            batteryText.color = s.batteryPct >= 0 && s.batteryPct < lowBatteryPercent ? Color.red : Color.white;
        }

        string alt = s.hasPosition ? (s.position.relAltMm / 1000f).ToString("0.0", Inv) : "--";
        string home = "--";
        if (s.hasPosition)
        {
            if (!haveFirst) { haveFirst = true; firstLatE7 = s.position.latE7; firstLonE7 = s.position.lonE7; }
            if (s.hasHome) home = DistanceM(s.homeLatE7, s.homeLonE7, s.position.latE7, s.position.lonE7).ToString("0", Inv) + "m";
            else home = DistanceM(firstLatE7, firstLonE7, s.position.latE7, s.position.lonE7).ToString("0", Inv) + "m*";
        }
        bottomText.text =
            "ALT " + alt + "m  VS " + s.climb.ToString("+0.0;-0.0", Inv) + "  HDG " + ((s.heading % 360 + 360) % 360).ToString("000", Inv) + "\n" +
            "AS " + s.airspeed.ToString("0.0", Inv) + "  GS " + s.groundspeed.ToString("0.0", Inv) + " m/s  HOME " + home;
    }
}
```

## `Assets/Scripts/ArtificialHorizon.cs`

```csharp
using UnityEngine;

public class ArtificialHorizon : MonoBehaviour
{
    public MavLinkBridge bridge;
    public RectTransform rollFrame, pitchLadder;
    public float unitsPerDegree = 3f;    // 3 mm per degree of pitch on the panel
    public float pitchClampDeg = 45f;    // keeps sky and ground covering the mask
    public bool useTestPose;
    public float testRollDeg, testPitchDeg;

    // Roll and pitch in degrees, MAVLink signs. Returns UI Z rotation and ladder Y offset.
    public static void Compute(float rollDeg, float pitchDeg, float unitsPerDeg, float clampDeg,
                               out float zDeg, out float yOffset)
    {
        zDeg = rollDeg;
        yOffset = -Mathf.Clamp(pitchDeg, -clampDeg, clampDeg) * unitsPerDeg;
    }

    void LateUpdate()
    {
        float r, p;
        if (useTestPose) { r = testRollDeg; p = testPitchDeg; }
        else
        {
            if (bridge == null) return;
            MavState s = bridge.GetState();
            if (!s.hasAttitude) return;
            r = s.attitude.roll * Mathf.Rad2Deg;
            p = s.attitude.pitch * Mathf.Rad2Deg;
        }
        Compute(r, p, unitsPerDegree, pitchClampDeg, out float z, out float y);
        rollFrame.localRotation = Quaternion.Euler(0f, 0f, z);
        pitchLadder.anchoredPosition = new Vector2(0f, y);
    }

    [ContextMenu("Self Test")]
    public void SelfTest()
    {
        Compute(20f, 0f, unitsPerDegree, pitchClampDeg, out float z, out float y);
        Vector3 rightEnd = Quaternion.Euler(0f, 0f, z) * Vector3.right;
        bool rollOk = rightEnd.y > 0.3f && Mathf.Abs(y) < 1e-4f;   // right bank: right end of horizon up
        Compute(0f, 10f, unitsPerDegree, pitchClampDeg, out z, out y);
        bool pitchOk = y < 0f && Mathf.Abs(z) < 1e-4f;             // nose up: horizon below the symbol
        Compute(-20f, -10f, unitsPerDegree, pitchClampDeg, out z, out y);
        bool mirrorOk = (Quaternion.Euler(0f, 0f, z) * Vector3.right).y < -0.3f && y > 0f;
        Debug.Log("ArtificialHorizon self test: roll " + (rollOk ? "PASS" : "FAIL") +
                  ", pitch " + (pitchOk ? "PASS" : "FAIL") + ", mirror " + (mirrorOk ? "PASS" : "FAIL"));
    }
}
```

## `Assets/Scripts/FpvPanelControl.cs`

```csharp
using System;
using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;

public class FpvPanelControl : MonoBehaviour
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
```
