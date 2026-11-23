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
