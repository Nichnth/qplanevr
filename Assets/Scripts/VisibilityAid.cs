using UnityEngine;

public class VisibilityAid : MonoBehaviour
{
    public enum Mode { None, Lights, LightsAndScale, Marker }

    public Mode mode = Mode.Lights;
    public Transform viewer;          // Main Camera
    public Transform visual;          // the Visual child
    public Transform[] lights;        // LightL, LightR, Strobe
    public Renderer strobe;           // renderer of Strobe
    public Transform marker;          // optional

    public float lightRealSize = 0.05f;  // metres
    public float minLightDeg = 0.1f;     // about 2 px on Quest 2
    public float strobePeriod = 1f, strobeOnTime = 0.1f;
    public float scaleStart = 100f;      // metres; scale is 1 up to here
    public float maxScale = 2f;
    public float markerDeg = 1.5f;       // angular size of the marker

    Vector3 baseScale;

    void Start() { baseScale = visual.localScale; }

    void LateUpdate()
    {
        float d = Vector3.Distance(viewer.position, transform.position);
        bool lightsOn = mode == Mode.Lights || mode == Mode.LightsAndScale;

        float s = mode == Mode.LightsAndScale ? Mathf.Clamp(d / scaleStart, 1f, maxScale) : 1f;
        visual.localScale = baseScale * s;

        float size = Mathf.Max(lightRealSize, d * Mathf.Tan(minLightDeg * Mathf.Deg2Rad));
        for (int i = 0; i < lights.Length; i++)
        {
            lights[i].gameObject.SetActive(lightsOn);
            float parentScale = lights[i].parent.lossyScale.x;
            lights[i].localScale = Vector3.one * (size / Mathf.Max(parentScale, 0.0001f));
        }
        if (strobe != null)
            strobe.enabled = lightsOn && (Time.time % strobePeriod) < strobeOnTime;

        if (marker != null)
        {
            bool show = mode == Mode.Marker;
            marker.gameObject.SetActive(show);
            if (show)
            {
                marker.position = transform.position;
                marker.rotation = Quaternion.LookRotation(transform.position - viewer.position);
                marker.localScale = Vector3.one * (d * Mathf.Tan(markerDeg * Mathf.Deg2Rad));
            }
        }
    }
}
