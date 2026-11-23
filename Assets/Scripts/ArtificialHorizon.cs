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
