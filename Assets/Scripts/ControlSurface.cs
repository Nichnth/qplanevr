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
