using UnityEngine;

// Generated windsock on the existing Windsock object: a banded cloth sock (orange and white) on a swivel ring.
// It turns downwind, fills out with wind speed (straight at Full Speed, 15 kt by default), hangs limp in
// calm air and flutters in gusts. Wind comes from the stand-in simulator's airframe asset when set, otherwise
// from Wind Speed / Wind From Deg here (set them to SIM_WIND_SPD / SIM_WIND_DIR when SITL runs, stage 9).
// In Edit mode the box placeholder stays visible; press Play to see the sock.
// Not part of the stage guides: added on request for the visual polish pass.
[DefaultExecutionOrder(-100)]
public class WindsockModel : MonoBehaviour
{
    public SimAirframe airframe;           // optional: windSpeed and windFromDeg are read from it
    public float windSpeed = 0f;           // m/s, used when Airframe is empty
    public float windFromDeg = 0f;         // compass degrees the wind comes from
    public float fullSpeed = 7.7f;         // m/s at which the sock is straight (15 kt)
    public Transform pole;                 // WindsockPole: the sock swivels about its axis
    public Material orange, white, frame;  // double-sided cloth materials; metal for the ring
    public float length = 1.5f, mouthRadius = 0.225f, tailRadius = 0.11f;
    public int bands = 5;

    // The field's live wind (gusts included), read by the flag so every cloth on the field agrees.
    public float Speed { get; private set; }      // m/s
    public float FromDeg { get; private set; }    // compass degrees the wind comes from
    public float Strength { get; private set; }   // 0 calm to 1 at Full Speed
    public float Time01 { get { return t; } }     // shared clock for flutter

    const int Rings = 15, Sides = 14;
    Mesh sock;
    Vector3[] verts;
    Vector3[] centres = new Vector3[Rings + 1];
    Vector3[] dirs = new Vector3[Rings + 1];
    float yaw, t;

    void Awake()
    {
        // Pivot on the pole top; the placeholder box's scale is dropped.
        if (pole != null)
        {
            float top = pole.position.y + pole.lossyScale.y;     // Unity cylinder: half height = scale.y
            transform.position = new Vector3(pole.position.x, top - 0.25f, pole.position.z);
        }
        transform.localScale = Vector3.one;
        yaw = windFromDeg + 180f;

        sock = new Mesh { name = "Windsock" };
        sock.MarkDynamic();
        verts = new Vector3[(Rings + 1) * Sides];
        sock.vertices = verts;
        sock.subMeshCount = 2;
        var tri = new[] { new System.Collections.Generic.List<int>(), new System.Collections.Generic.List<int>() };
        for (int k = 0; k < Rings; k++)
        {
            int band = (k * bands / Rings) % 2;                  // 0 orange at the mouth, then white, ...
            for (int j = 0; j < Sides; j++)
            {
                int a = k * Sides + j, b = (k + 1) * Sides + j;
                int c = (k + 1) * Sides + (j + 1) % Sides, d = k * Sides + (j + 1) % Sides;
                tri[band].AddRange(new[] { a, c, b, a, d, c });
            }
        }
        sock.SetTriangles(tri[0], 0);
        sock.SetTriangles(tri[1], 1);
        GetComponent<MeshFilter>().sharedMesh = sock;
        GetComponent<MeshRenderer>().sharedMaterials = new[] { orange, white };
        Shape(0f);

        // Swivel ring at the mouth, an arm to the pivot and a cap on the pole: one static mesh.
        var fr = new GameObject("SockFrame");
        fr.transform.SetParent(transform, false);
        fr.AddComponent<MeshFilter>().sharedMesh = FrameMesh();
        fr.AddComponent<MeshRenderer>().sharedMaterial = frame;
    }

    void LateUpdate()
    {
        float dt = Time.deltaTime;
        t += dt;
        float spd = airframe != null ? airframe.windSpeed : windSpeed;
        float from = airframe != null ? airframe.windFromDeg : windFromDeg;
        float gust = 1f + 0.35f * (Mathf.PerlinNoise(t * 0.35f, 0.5f) - 0.5f);
        float f = Mathf.Clamp01(Mathf.Max(0f, spd * gust) / fullSpeed);
        Speed = Mathf.Max(0f, spd * gust); FromDeg = from; Strength = f;

        // Turn downwind; in calm air it wanders slowly.
        float target = from + 180f + (Mathf.PerlinNoise(t * 0.04f, 3.1f) - 0.5f) * 80f * (1f - f);
        yaw = Mathf.LerpAngle(yaw, target, 1f - Mathf.Exp(-(0.3f + 1.5f * f) * dt));
        transform.rotation = Quaternion.Euler(0f, yaw, 0f);
        Shape(f);
    }

    // Builds the sock along a bending centre line: droops toward vertical as the wind drops.
    void Shape(float f)
    {
        float seg = length / Rings;
        Vector3 c = new Vector3(0f, 0f, mouthRadius + 0.06f);   // mouth just clear of the pole
        float limp = 1f - f;
        for (int k = 0; k <= Rings; k++)
        {
            float s = k / (float)Rings;
            float pitch = limp * 85f * Mathf.Pow(s, 0.9f);                     // degrees below horizontal; mouth held by the ring
            float flap = Mathf.Sin(t * (5f + 7f * f) - k * 0.8f) * (2f + 6f * f) * s;
            Quaternion q = Quaternion.Euler(pitch, flap, 0f);
            dirs[k] = q * Vector3.forward;
            centres[k] = c;
            Vector3 right = q * Vector3.right, up = Vector3.Cross(dirs[k], right);
            right = Vector3.Cross(up, dirs[k]);
            float r = Mathf.Lerp(mouthRadius, tailRadius, s);
            if (k > 0) r *= Mathf.Lerp(0.5f, 1f, f) * (1f + 0.05f * Mathf.Sin(t * 11f - k * 1.3f) * f);
            float squash = k > 0 ? Mathf.Lerp(0.55f, 1f, f) : 1f;               // a limp sock flattens
            for (int j = 0; j < Sides; j++)
            {
                float a = j * Mathf.PI * 2f / Sides;
                verts[k * Sides + j] = c + (right * Mathf.Cos(a) + up * Mathf.Sin(a) * squash) * r;
            }
            c += dirs[k] * seg;
        }
        sock.vertices = verts;
        sock.RecalculateNormals();
        sock.RecalculateBounds();
    }

    Mesh FrameMesh()
    {
        var vs = new System.Collections.Generic.List<Vector3>();
        var ts = new System.Collections.Generic.List<int>();
        Vector3 ringC = new Vector3(0f, 0f, mouthRadius + 0.06f);
        const int U = 20, V = 6;
        float rt = 0.012f;
        for (int i = 0; i < U; i++)                                // torus around the mouth
        {
            float u = i * Mathf.PI * 2f / U;
            Vector3 radial = new Vector3(Mathf.Cos(u), Mathf.Sin(u), 0f);
            Vector3 tangent = new Vector3(-Mathf.Sin(u), Mathf.Cos(u), 0f);
            Vector3 up = Vector3.Cross(tangent, radial);
            for (int j = 0; j < V; j++)
            {
                float w = j * Mathf.PI * 2f / V;
                vs.Add(ringC + radial * mouthRadius + (radial * Mathf.Cos(w) + up * Mathf.Sin(w)) * rt);
            }
        }
        for (int i = 0; i < U; i++)
            for (int j = 0; j < V; j++)
            {
                int a = i * V + j, b = ((i + 1) % U) * V + j, c = ((i + 1) % U) * V + (j + 1) % V, d = i * V + (j + 1) % V;
                ts.AddRange(new[] { a, c, b, a, d, c });
            }
        Box(vs, ts, new Vector3(0f, mouthRadius, (mouthRadius + 0.06f) * 0.5f), new Vector3(0.02f, 0.02f, mouthRadius + 0.06f));   // arm
        Box(vs, ts, new Vector3(0f, mouthRadius * 0.5f, 0f), new Vector3(0.05f, mouthRadius + 0.1f, 0.05f));                       // swivel
        var m = new Mesh { name = "WindsockFrame" };
        m.SetVertices(vs);
        m.SetTriangles(ts, 0);
        m.RecalculateNormals();
        return m;
    }

    static void Box(System.Collections.Generic.List<Vector3> vs, System.Collections.Generic.List<int> ts, Vector3 c, Vector3 size)
    {
        Vector3 h = size * 0.5f;
        // each face its own 4 vertices so normals stay flat; faces wound for Unity (normal = cross(b - a, c - a))
        Vector3[] n = { Vector3.right, Vector3.left, Vector3.up, Vector3.down, Vector3.forward, Vector3.back };
        foreach (Vector3 d in n)
        {
            Vector3 u = Mathf.Abs(d.y) > 0.5f ? Vector3.right : Vector3.up;
            Vector3 w = Vector3.Cross(d, u);
            int b = vs.Count;
            vs.Add(c + Vector3.Scale(d - u - w, h)); vs.Add(c + Vector3.Scale(d + u - w, h));
            vs.Add(c + Vector3.Scale(d + u + w, h)); vs.Add(c + Vector3.Scale(d - u + w, h));
            ts.AddRange(new[] { b, b + 1, b + 2, b, b + 2, b + 3 });
        }
    }
}
