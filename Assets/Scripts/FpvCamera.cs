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
    public float maxHz = 24f;           // upper limit as well, so a fast headset does not spend extra frame time here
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

    float nextDue;

    bool Due()     // called once per frame
    {
        bool visible = panel == null || panel.activeInHierarchy;
        if (!visible || Time.frameCount % Mathf.Max(1, everyNFrames) != 0) return false;
        float now = Time.unscaledTime, period = 1f / Mathf.Max(1f, maxHz);
        if (now < nextDue - 0.002f) return false;       // 2 ms of slack for frame-time jitter
        nextDue = Mathf.Max(nextDue + period, now);     // keeps the average rate, no catching up after a stall
        return true;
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
