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
