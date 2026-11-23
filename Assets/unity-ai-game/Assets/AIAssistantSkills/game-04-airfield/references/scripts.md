# Code for game-04-airfield
Every file of this stage, complete. Create each one at exactly the path in its heading, with exactly this content. Do not change, merge or reformat the code.

## `Assets/Scripts/FpsLogger.cs`

```csharp
using UnityEngine;

public class FpsLogger : MonoBehaviour
{
    float t, worst;
    int frames;

    void Update()
    {
        float dt = Time.unscaledDeltaTime;
        t += dt;
        frames++;
        if (dt > worst) worst = dt;
        if (t >= 5f)
        {
            Debug.Log($"FPS avg {frames / t:F1}, worst frame {worst * 1000f:F1} ms");
            t = 0f; frames = 0; worst = 0f;
        }
    }
}
```

## `Assets/Scripts/FoveationStarter.cs`

```csharp
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR;

public class FoveationStarter : MonoBehaviour
{
    [Range(0f, 1f)] public float level = 0.5f;

    IEnumerator Start()
    {
        // The display subsystem can need a few frames before it accepts values.
        yield return null; yield return null; yield return null;

        var displays = new List<XRDisplaySubsystem>();
        SubsystemManager.GetSubsystems(displays);
        if (displays.Count == 0)
        {
            Debug.LogWarning("Foveation: no XRDisplaySubsystem");
            yield break;
        }
        displays[0].foveatedRenderingLevel = level;
        Debug.Log($"Foveation level set to {displays[0].foveatedRenderingLevel}");
    }
}
```

## `Assets/Scripts/BlobShadow.cs`

```csharp
using UnityEngine;

public class BlobShadow : MonoBehaviour
{
    public Transform aircraft;
    public float size = 2f;          // about the wingspan, metres
    public float fadeHeight = 40f;   // shadow gone above this height

    Material mat;   // instance created once; no per-frame allocation

    void Start() { mat = GetComponent<Renderer>().material; }

    void LateUpdate()
    {
        Vector3 p = aircraft.position;
        float k = Mathf.Clamp01(1f - p.y / fadeHeight);
        transform.position = new Vector3(p.x, 0.03f, p.z);
        transform.rotation = Quaternion.Euler(90f, aircraft.eulerAngles.y, 0f);
        transform.localScale = Vector3.one * size;
        Color c = mat.color;
        c.a = 0.6f * k;
        mat.color = c;
    }
}
```

## `Assets/Scripts/PilotStationRecenter.cs`

```csharp
using System.Collections;
using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.InputSystem;

public class PilotStationRecenter : MonoBehaviour
{
    public XROrigin origin;
    public bool forceEyeHeight = false;   // true for seated use, see 6.3.3
    public float eyeHeight = 1.65f;       // metres, used only when forced
    public InputAction recenterAction =
        new InputAction(binding: "<XRController>{RightHand}/{Primary2DAxisClick}");

    void OnEnable()
    {
        recenterAction.performed += OnRecenter;
        recenterAction.Enable();
    }

    void OnDisable()
    {
        recenterAction.performed -= OnRecenter;
        recenterAction.Disable();
    }

    IEnumerator Start()
    {
        yield return new WaitForSeconds(1f);   // let tracking settle
        Recenter();
    }

    void OnRecenter(InputAction.CallbackContext ctx) { Recenter(); }

    public void Recenter()
    {
        float h = forceEyeHeight ? eyeHeight : origin.CameraInOriginSpaceHeight;
        Vector3 target = transform.position + Vector3.up * h;
        origin.MatchOriginUpCameraForward(Vector3.up, transform.forward);
        origin.MoveCameraToWorldLocation(target);
    }
}
```

## `Assets/Scripts/PropSpinner.cs`

```csharp
using UnityEngine;

public class PropSpinner : MonoBehaviour
{
    public int output = 5;                 // SERVOn number
    public Vector3 axis = Vector3.up;      // shaft axis in local space
    public float direction = 1f;           // +1 or -1
    public float maxDegPerSec = 2160f;     // visual speed at full throttle
    public GameObject blades;              // optional: solid blades
    public GameObject blurDisc;            // optional: translucent disc

    float speed;                           // 0..1, smoothed

    void Update()
    {
        float target = AircraftSignals.ServoFresh ? AircraftSignals.Norm(output) : 0f;
        speed = Mathf.MoveTowards(speed, target, 2f * Time.deltaTime);
        transform.Rotate(axis, direction * speed * maxDegPerSec * Time.deltaTime, Space.Self);

        if (blurDisc != null)
        {
            bool fast = speed > 0.15f;
            blurDisc.SetActive(fast);
            if (blades != null) blades.SetActive(!fast);
        }
    }
}
```

## `Assets/Scripts/ControlSurface.cs`

```csharp
using UnityEngine;

public class ControlSurface : MonoBehaviour
{
    public int output = 1;                     // SERVOn number
    public Vector3 hingeAxis = Vector3.right;  // hinge line in local space
    public float maxDeflectionDeg = 25f;       // at 500 us from trim
    public float sign = 1f;                    // +1 or -1
    public float trimPwm = 1500f;

    Quaternion rest;

    void Start() { rest = transform.localRotation; }

    void Update()
    {
        if (!AircraftSignals.ServoFresh) return;
        int pwm = AircraftSignals.Pwm(output);
        if (pwm < 800) return;                 // output unused or not yet received
        float n = Mathf.Clamp((pwm - trimPwm) / 500f, -1f, 1f);
        transform.localRotation = rest * Quaternion.AngleAxis(sign * n * maxDeflectionDeg, hingeAxis);
    }
}
```

## `Assets/Scripts/AircraftAudio.cs`

```csharp
using UnityEngine;

public class AircraftAudio : MonoBehaviour
{
    public AudioClip liftClip;      // optional, seamless loop
    public AudioClip pusherClip;    // optional, seamless loop
    public AudioClip windClip;      // optional, seamless loop
    public int pusherOutput = 3;            // SERVO3 = throttle by default, see 6.5.1
    public int[] liftOutputs = { 5, 6, 7, 8 };
    public float maxAirspeed = 30f; // m/s at which wind is loudest
    public float liftVolume = 1f, pusherVolume = 0.8f, windVolume = 0.4f;

    AudioSource lift, pusher, wind;

    void Start()
    {
        lift = Make(liftClip != null ? liftClip : Tone(110));
        pusher = Make(pusherClip != null ? pusherClip : Tone(160));
        wind = Make(windClip != null ? windClip : Noise());
    }

    AudioSource Make(AudioClip clip)
    {
        var s = gameObject.AddComponent<AudioSource>();
        s.clip = clip;
        s.loop = true;
        s.playOnAwake = false;
        s.spatialBlend = 1f;                 // fully 3D
        s.dopplerLevel = 0f;                 // see 6.6.2
        s.rolloffMode = AudioRolloffMode.Logarithmic;
        s.minDistance = 5f;
        s.maxDistance = 600f;
        s.volume = 0f;
        s.Play();
        return s;
    }

    void Update()
    {
        bool ok = AircraftSignals.ServoFresh;
        float liftN = 0f;
        if (ok)
        {
            for (int i = 0; i < liftOutputs.Length; i++) liftN += AircraftSignals.Norm(liftOutputs[i]);
            liftN /= liftOutputs.Length;
        }
        float pushN = ok ? AircraftSignals.Norm(pusherOutput) : 0f;
        float airN = Mathf.Clamp01(AircraftSignals.Airspeed / maxAirspeed);

        Drive(lift, liftN, 0.6f, 1.8f, liftVolume);
        Drive(pusher, pushN, 0.6f, 2.0f, pusherVolume);
        Drive(wind, airN * airN, 0.8f, 1.4f, windVolume);
    }

    static void Drive(AudioSource s, float n, float minPitch, float maxPitch, float maxVolume)
    {
        float k = 1f - Mathf.Exp(-8f * Time.deltaTime);   // smooth, no clicks
        float targetVolume = n > 0.02f ? Mathf.Lerp(0.25f, 1f, n) * maxVolume : 0f;
        s.pitch = Mathf.Lerp(s.pitch, Mathf.Lerp(minPitch, maxPitch, n), k);
        s.volume = Mathf.Lerp(s.volume, targetVolume, k);
    }

    // One second of a buzzy tone. A whole number of cycles makes the loop seamless.
    static AudioClip Tone(int hz)
    {
        int rate = AudioSettings.outputSampleRate;
        var data = new float[rate];
        for (int i = 0; i < rate; i++)
        {
            float t = (float)i / rate;
            float w = 2f * Mathf.PI * hz * t;
            data[i] = 0.40f * Mathf.Sin(w) + 0.25f * Mathf.Sin(2f * w)
                    + 0.15f * Mathf.Sin(3f * w) + 0.08f * Mathf.Sin(5f * w);
        }
        var clip = AudioClip.Create("tone" + hz, rate, 1, rate, false);
        clip.SetData(data, 0);
        return clip;
    }

    // Two seconds of low-passed noise, cross-faded at the seam so the loop does not click.
    static AudioClip Noise()
    {
        int rate = AudioSettings.outputSampleRate;
        int n = rate * 2, fade = rate / 10;
        var raw = new float[n + fade];
        var rng = new System.Random(1);
        float y = 0f;
        for (int i = 0; i < raw.Length; i++)
        {
            float x = (float)(rng.NextDouble() * 2.0 - 1.0);
            y += 0.05f * (x - y);
            raw[i] = y * 4f;
        }
        var data = new float[n];
        for (int i = 0; i < n; i++)
        {
            if (i < fade)
            {
                float w = (float)i / fade;
                data[i] = raw[i] * w + raw[n + i] * (1f - w);
            }
            else data[i] = raw[i];
        }
        var clip = AudioClip.Create("wind", n, 1, rate, false);
        clip.SetData(data, 0);
        return clip;
    }
}
```

## `Assets/Scripts/VisibilityAid.cs`

```csharp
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
```
