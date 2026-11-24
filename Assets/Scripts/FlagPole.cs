using UnityEngine;

// A flagpole with a waving cloth flag (Indonesia by default: red over white, 2:3), built from code.
// The flag reads the field's live wind from the windsock, so both always agree: it flies straight out
// downwind in a strong wind, ripples faster as the wind rises and hangs down the pole in calm air.
// Built whenever the object is enabled, also in Edit mode (not saved into the scene); FieldColliders
// gives the pole a collider at Play.
// Not part of the stage guides: added on request for the visual polish pass.
[ExecuteAlways, DefaultExecutionOrder(-90)]
public class FlagPole : MonoBehaviour
{
    public WindsockModel wind;            // the field's wind source
    public Material cloth;                // FlagCloth: double-sided Lit
    public Material pole;                 // pole and finial
    public Material footing;              // concrete base
    public Color top = new Color(0.808f, 0.067f, 0.149f);   // Indonesian red (merah)
    public Color bottom = Color.white;
    public float poleHeight = 8f;
    public float flagHeight = 1.2f, flagLength = 1.8f;
    [Range(0f, 1f)] public float editPreviewWind = 0.6f;

    const HideFlags Temp = HideFlags.DontSave | HideFlags.NotEditable;
    const int NU = 16, NV = 9;
    GameObject poleGo, flagGo;
    Transform flagRoot;
    Mesh flagMesh, poleMesh;
    Texture2D tex;
    Vector3[] verts;
    float yaw;

    void OnEnable() { Build(); }
    void OnDisable() { Clear(); }

    void Clear()
    {
        foreach (Object o in new Object[] { poleGo, flagGo, flagMesh, poleMesh, tex })
            if (o != null) { if (Application.isPlaying) Destroy(o); else DestroyImmediate(o); }
        poleGo = flagGo = null; flagMesh = poleMesh = null; tex = null;
    }

    void Build()
    {
        if (poleGo != null) return;
        poleMesh = PoleMesh();
        poleGo = Part("FlagPoleMesh", transform, poleMesh, pole, footing);

        flagGo = new GameObject("Flag") { hideFlags = Temp };
        flagRoot = flagGo.transform;
        flagRoot.SetParent(transform, false);
        flagRoot.localPosition = new Vector3(0f, poleHeight - 0.2f, 0f);
        flagMesh = new Mesh { name = "Flag", hideFlags = Temp };
        flagMesh.MarkDynamic();
        verts = new Vector3[NU * NV];
        var uv = new Vector2[NU * NV];
        var tris = new int[(NU - 1) * (NV - 1) * 6];
        int k = 0;
        for (int j = 0; j < NV; j++)
            for (int i = 0; i < NU; i++) uv[j * NU + i] = new Vector2(i / (float)(NU - 1), j / (float)(NV - 1));
        for (int j = 0; j < NV - 1; j++)
            for (int i = 0; i < NU - 1; i++)
            {
                int a = j * NU + i, b = a + 1, c = a + NU, d = c + 1;
                tris[k++] = a; tris[k++] = c; tris[k++] = d; tris[k++] = a; tris[k++] = d; tris[k++] = b;
            }
        flagMesh.vertices = verts;
        flagMesh.uv = uv;
        flagMesh.triangles = tris;
        flagGo.AddComponent<MeshFilter>().sharedMesh = flagMesh;
        var r = flagGo.AddComponent<MeshRenderer>();
        r.sharedMaterial = cloth;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

        // two-colour flag texture, hard edge across the middle
        tex = new Texture2D(4, 64, TextureFormat.RGBA32, false) { hideFlags = Temp, wrapMode = TextureWrapMode.Clamp, name = "FlagTexture" };
        var px = new Color[4 * 64];
        for (int y = 0; y < 64; y++) for (int x = 0; x < 4; x++) px[y * 4 + x] = y >= 32 ? top : bottom;
        tex.SetPixels(px); tex.Apply(false, false);
        var mpb = new MaterialPropertyBlock();
        mpb.SetTexture("_BaseMap", tex);
        r.SetPropertyBlock(mpb);

        yaw = (wind != null ? wind.windFromDeg : 0f) + 180f;
        Shape(Application.isPlaying ? 0f : editPreviewWind, 0f);
    }

    GameObject Part(string name, Transform parent, Mesh mesh, params Material[] mats)
    {
        var go = new GameObject(name) { hideFlags = Temp };
        go.transform.SetParent(parent, false);
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        var r = go.AddComponent<MeshRenderer>();
        r.sharedMaterials = mats;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        return go;
    }

    void LateUpdate()
    {
        if (!Application.isPlaying || flagRoot == null) return;
        float f = wind != null ? wind.Strength : 0f;
        float from = wind != null ? wind.FromDeg : 0f;
        float t = wind != null ? wind.Time01 : Time.time;
        float dt = Time.deltaTime;
        yaw = Mathf.LerpAngle(yaw, from + 180f, 1f - Mathf.Exp(-(0.4f + 2f * f) * dt));
        Shape(f, t);
    }

    // f: 0 calm (hangs down the pole) to 1 (flies straight out); t: time for the ripple
    void Shape(float f, float t)
    {
        flagRoot.rotation = Quaternion.Euler(0f, yaw - 90f, 0f);      // local +x points downwind
        float droop = Mathf.Lerp(6f, 88f, Mathf.Pow(f, 0.6f)) * Mathf.Deg2Rad;   // angle of the cloth from vertical
        float amp = 0.04f + 0.11f * f, speed = 3f + 9f * f, wave = 2.6f;
        for (int j = 0; j < NV; j++)
            for (int i = 0; i < NU; i++)
            {
                float u = i / (float)(NU - 1), v = j / (float)(NV - 1);
                float s = u * flagLength;                               // distance from the hoist
                float yTop = (v - 1f) * flagHeight;                     // hoist edge hangs below the top of the pole
                float sag = s * (1f - f) * 0.12f;                       // the free end drops a little more
                Vector3 p = new Vector3(0.07f + s * Mathf.Sin(droop), yTop - s * Mathf.Cos(droop) - sag, 0f);
                float ripple = Mathf.Sin(wave * s - speed * t + v * 0.6f) * amp * u
                             + Mathf.Sin(wave * 2.3f * s - speed * 1.7f * t) * amp * 0.3f * u;
                p.z += ripple;
                p.x -= Mathf.Abs(ripple) * 0.3f;                        // ripples shorten the flag a little
                verts[j * NU + i] = p;
            }
        flagMesh.vertices = verts;
        flagMesh.RecalculateNormals();
        flagMesh.RecalculateBounds();
    }

    Mesh PoleMesh()
    {
        var v = new System.Collections.Generic.List<Vector3>();
        var t0 = new System.Collections.Generic.List<int>();
        var t1 = new System.Collections.Generic.List<int>();
        const int S = 10;
        float r0 = 0.065f, r1 = 0.04f;
        int b = v.Count;
        for (int i = 0; i < S; i++)                                   // tapered tube
        {
            float a = i * Mathf.PI * 2f / S;
            Vector3 d = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
            v.Add(d * r0); v.Add(d * r1 + Vector3.up * poleHeight);
        }
        for (int i = 0; i < S; i++)
        {
            int a0 = b + 2 * i, a1 = b + 2 * ((i + 1) % S);
            t0.AddRange(new[] { a0, a0 + 1, a1 + 1, a0, a1 + 1, a1 });  // faces outward (normal = cross(b - a, c - a))
        }
        // finial: a small octahedron on top
        Vector3 c = Vector3.up * (poleHeight + 0.08f);
        float fr = 0.08f;
        Vector3[] o = { c + Vector3.up * fr, c + Vector3.down * fr, c + Vector3.right * fr, c + Vector3.left * fr, c + Vector3.forward * fr, c + Vector3.back * fr };
        int[][] faces = { new[] { 0, 2, 4 }, new[] { 0, 4, 3 }, new[] { 0, 3, 5 }, new[] { 0, 5, 2 }, new[] { 1, 4, 2 }, new[] { 1, 3, 4 }, new[] { 1, 5, 3 }, new[] { 1, 2, 5 } };
        foreach (int[] fc in faces)
        {
            Vector3 p0 = o[fc[0]], p1 = o[fc[1]], p2 = o[fc[2]];
            int i0 = v.Count; v.Add(p0); v.Add(p1); v.Add(p2);
            if (Vector3.Dot(Vector3.Cross(p1 - p0, p2 - p0), (p0 + p1 + p2) / 3f - c) >= 0f) t0.AddRange(new[] { i0, i0 + 1, i0 + 2 });
            else t0.AddRange(new[] { i0, i0 + 2, i0 + 1 });
        }
        // concrete footing 0.6 x 0.25 x 0.6
        Vector3 h = new Vector3(0.3f, 0.125f, 0.3f), cc = new Vector3(0f, 0.125f, 0f);
        Vector3[] n = { Vector3.right, Vector3.left, Vector3.up, Vector3.forward, Vector3.back };
        foreach (Vector3 d in n)
        {
            Vector3 u = Mathf.Abs(d.y) > 0.5f ? Vector3.right : Vector3.up, w = Vector3.Cross(d, u);
            int i0 = v.Count;
            v.Add(cc + Vector3.Scale(d - u - w, h)); v.Add(cc + Vector3.Scale(d + u - w, h));
            v.Add(cc + Vector3.Scale(d + u + w, h)); v.Add(cc + Vector3.Scale(d - u + w, h));
            t1.AddRange(new[] { i0, i0 + 1, i0 + 2, i0, i0 + 2, i0 + 3 });
        }
        var m = new Mesh { name = "FlagPole", hideFlags = Temp };
        m.SetVertices(v);
        m.subMeshCount = 2;
        m.SetTriangles(t0, 0);
        m.SetTriangles(t1, 1);
        m.RecalculateNormals();
        m.RecalculateBounds();
        return m;
    }
}
