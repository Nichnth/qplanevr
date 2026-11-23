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
