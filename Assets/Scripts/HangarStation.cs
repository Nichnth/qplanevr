using System.Collections.Generic;
using UnityEngine;

// Small military hangar station beside the runway, built from code (no imported or AI-generated model):
// an olive-drab arched (Quonset-type) hangar of corrugated metal with ribs, a door frame and a concrete floor,
// a concrete apron to the runway edge, and a dark green chain-link fence along the field behind it.
// Coordinates are in Field space: x to the right of the runway, z along it, pad at the origin.
// The parts are rebuilt whenever the object is enabled, also in Edit mode (not saved into the scene),
// and FieldColliders gives them colliders at Play, so the aircraft and crash pieces hit them.
// Not part of the stage guides: added on request for the visual polish pass.
[ExecuteAlways, DefaultExecutionOrder(-100)]
public class HangarStation : MonoBehaviour
{
    public Material metal;    // corrugated olive drab, double-sided
    public Material trim;     // dark metal: ribs, door frame, posts, rails
    public Material concrete; // apron and hangar floor
    public Material fence;    // chain link, alpha clipped, double-sided

    [Header("Hangar: opening faces the runway (-x)")]
    public Vector3 front = new Vector3(20f, 0f, 23f);   // centre of the opening at ground level
    public float span = 12f, length = 15f;              // the arch is a half circle: height = span / 2
    public float doorWidth = 9f, doorHeight = 4.2f;
    public float ribSpacing = 3f;

    [Header("Apron (x and z ranges, metres)")]
    public Vector2 apronX = new Vector2(5.5f, 20f), apronZ = new Vector2(15f, 31f);

    [Header("Fence along the runway, behind the hangar")]
    public float fenceX = 40f;
    public Vector2 fenceZ = new Vector2(-40f, 80f);
    public float fenceHeight = 2.2f, postSpacing = 3f;

    const HideFlags Temp = HideFlags.DontSave | HideFlags.NotEditable;
    readonly List<Object> made = new List<Object>();

    void OnEnable() { Build(); }
    void OnDisable() { Clear(); }

    [ContextMenu("Rebuild")]
    void Rebuild() { Clear(); Build(); }

    void Clear()
    {
        foreach (Object o in made) if (o != null) { if (Application.isPlaying) Destroy(o); else DestroyImmediate(o); }
        made.Clear();
    }

    void Build()
    {
        if (made.Count > 0) return;
        BuildHangar();
        BuildApron();
        BuildFence();
    }

    GameObject Part(string name, Mesh mesh, params Material[] mats)
    {
        var go = new GameObject(name);
        go.hideFlags = Temp;
        go.transform.SetParent(transform, false);
        mesh.hideFlags = Temp;
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        var r = go.AddComponent<MeshRenderer>();
        r.sharedMaterials = mats;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        made.Add(go); made.Add(mesh);
        return go;
    }

    // ---------- parts ----------

    void BuildHangar()
    {
        var mb = new MeshB(3);                   // 0 metal, 1 trim, 2 concrete floor
        float R = span * 0.5f, x0 = front.x, x1 = front.x + length, zc = front.z;
        const int N = 24;
        const float tile = 0.6f;                 // 4 corrugations per 0.6 m
        // shell
        for (int i = 0; i < N; i++)
        {
            float a0 = Mathf.PI * i / N, a1 = Mathf.PI * (i + 1) / N, am = (a0 + a1) * 0.5f;
            Vector3 p0 = Arc(a0, R, zc), p1 = Arc(a1, R, zc);
            float v0 = a0 * R / tile, v1 = a1 * R / tile;
            mb.Quad(0, P(x0, p0), P(x1, p0), P(x1, p1), P(x0, p1),
                    new Vector2(x0 / tile, v0), new Vector2(x1 / tile, v0), new Vector2(x1 / tile, v1), new Vector2(x0 / tile, v1),
                    new Vector3(0f, Mathf.Sin(am), Mathf.Cos(am)));
        }
        // ribs: thin bands just outside the shell
        for (float x = x0 + 0.1f; x <= x1 - 0.05f; x += ribSpacing)
            for (int i = 0; i < N; i++)
            {
                float a0 = Mathf.PI * i / N, a1 = Mathf.PI * (i + 1) / N, am = (a0 + a1) * 0.5f;
                Vector3 p0 = Arc(a0, R + 0.05f, zc), p1 = Arc(a1, R + 0.05f, zc);
                mb.Quad(1, P(x - 0.1f, p0), P(x + 0.1f, p0), P(x + 0.1f, p1), P(x - 0.1f, p1),
                        Vector2.zero, Vector2.right, Vector2.one, Vector2.up, new Vector3(0f, Mathf.Sin(am), Mathf.Cos(am)));
            }
        // back wall: a closed half disc, ridges vertical
        Vector3 c = new Vector3(x1, 0f, zc);
        for (int i = 0; i < N; i++)
        {
            Vector3 p0 = P(x1, Arc(Mathf.PI * i / N, R, zc)), p1 = P(x1, Arc(Mathf.PI * (i + 1) / N, R, zc));
            mb.Tri(0, c, p0, p1, UVyz(c, tile), UVyz(p0, tile), UVyz(p1, tile), Vector3.right);
        }
        // front wall around the door: two side pieces and the header above the door
        float hw = Mathf.Min(doorWidth * 0.5f, R - 0.3f), dh = Mathf.Min(doorHeight, R - 0.3f);
        FrontStrip(mb, x0, zc - R, zc - hw, 0f, R, zc, tile, 6);
        FrontStrip(mb, x0, zc + hw, zc + R, 0f, R, zc, tile, 6);
        FrontStrip(mb, x0, zc - hw, zc + hw, dh, R, zc, tile, 10);
        // door frame
        Box(mb, 1, new Vector3(x0 - 0.06f, dh * 0.5f, zc - hw - 0.1f), new Vector3(0.25f, dh, 0.2f), 1f);
        Box(mb, 1, new Vector3(x0 - 0.06f, dh * 0.5f, zc + hw + 0.1f), new Vector3(0.25f, dh, 0.2f), 1f);
        Box(mb, 1, new Vector3(x0 - 0.06f, dh + 0.1f, zc), new Vector3(0.25f, 0.2f, 2f * hw + 0.4f), 1f);
        // floor slab and a low concrete footing along both sides
        Box(mb, 2, new Vector3((x0 + x1) * 0.5f, 0.04f, zc), new Vector3(length, 0.08f, span), 4f);
        Box(mb, 2, new Vector3((x0 + x1) * 0.5f, 0.15f, zc - R), new Vector3(length + 0.2f, 0.3f, 0.3f), 4f);
        Box(mb, 2, new Vector3((x0 + x1) * 0.5f, 0.15f, zc + R), new Vector3(length + 0.2f, 0.3f, 0.3f), 4f);
        Part("Hangar", mb.Build("Hangar"), metal, trim, concrete);
    }

    void BuildApron()
    {
        var mb = new MeshB(1);
        Box(mb, 0, new Vector3((apronX.x + apronX.y) * 0.5f, 0.025f, (apronZ.x + apronZ.y) * 0.5f),
            new Vector3(apronX.y - apronX.x, 0.05f, apronZ.y - apronZ.x), 4f);
        Part("Apron", mb.Build("Apron"), concrete);
    }

    void BuildFence()
    {
        var mb = new MeshB(2);                   // 0 chain link, 1 posts and rails
        const float tile = 0.3f;
        int posts = Mathf.Max(1, Mathf.RoundToInt((fenceZ.y - fenceZ.x) / postSpacing));
        float step = (fenceZ.y - fenceZ.x) / posts, h = fenceHeight;
        for (int i = 0; i <= posts; i++)
            Box(mb, 1, new Vector3(fenceX, (h + 0.1f) * 0.5f, fenceZ.x + i * step), new Vector3(0.07f, h + 0.1f, 0.07f), 1f);
        for (int i = 0; i < posts; i++)
        {
            float za = fenceZ.x + i * step, zb = za + step;
            mb.Quad(0, new Vector3(fenceX, 0.05f, za), new Vector3(fenceX, 0.05f, zb), new Vector3(fenceX, h, zb), new Vector3(fenceX, h, za),
                    new Vector2(za / tile, 0f), new Vector2(zb / tile, 0f), new Vector2(zb / tile, h / tile), new Vector2(za / tile, h / tile),
                    Vector3.left);
        }
        Box(mb, 1, new Vector3(fenceX, h, (fenceZ.x + fenceZ.y) * 0.5f), new Vector3(0.05f, 0.05f, fenceZ.y - fenceZ.x), 1f);
        Part("Fence", mb.Build("Fence"), fence, trim);
    }

    // ---------- geometry helpers ----------

    static Vector3 Arc(float a, float r, float zc) { return new Vector3(0f, Mathf.Sin(a) * r, zc + Mathf.Cos(a) * r); }
    static Vector3 P(float x, Vector3 yz) { return new Vector3(x, yz.y, yz.z); }
    static Vector2 UVyz(Vector3 p, float tile) { return new Vector2(p.z / tile, p.y / tile); }

    // Front wall columns between z0 and z1, from height bottom up to the arch.
    static void FrontStrip(MeshB mb, float x, float z0, float z1, float bottom, float R, float zc, float tile, int cols)
    {
        for (int i = 0; i < cols; i++)
        {
            float za = Mathf.Lerp(z0, z1, i / (float)cols), zb = Mathf.Lerp(z0, z1, (i + 1) / (float)cols);
            float ya = Mathf.Sqrt(Mathf.Max(0f, R * R - (za - zc) * (za - zc)));
            float yb = Mathf.Sqrt(Mathf.Max(0f, R * R - (zb - zc) * (zb - zc)));
            if (ya <= bottom && yb <= bottom) continue;
            ya = Mathf.Max(ya, bottom); yb = Mathf.Max(yb, bottom);
            mb.Quad(0, new Vector3(x, bottom, za), new Vector3(x, bottom, zb), new Vector3(x, yb, zb), new Vector3(x, ya, za),
                    new Vector2(za / tile, bottom / tile), new Vector2(zb / tile, bottom / tile), new Vector2(zb / tile, yb / tile), new Vector2(za / tile, ya / tile),
                    Vector3.left);
        }
    }

    // Axis-aligned box, texture coordinates in metres divided by tile.
    static void Box(MeshB mb, int sub, Vector3 c, Vector3 s, float tile)
    {
        Vector3 h = s * 0.5f;
        Vector3[] n = { Vector3.right, Vector3.left, Vector3.up, Vector3.down, Vector3.forward, Vector3.back };
        foreach (Vector3 d in n)
        {
            Vector3 u = Mathf.Abs(d.y) > 0.5f ? Vector3.right : Vector3.up;
            Vector3 w = Vector3.Cross(d, u);
            Vector3 a = c + Vector3.Scale(d - u - w, h), b = c + Vector3.Scale(d + u - w, h);
            Vector3 cc = c + Vector3.Scale(d + u + w, h), e = c + Vector3.Scale(d - u + w, h);
            float su = Vector3.Scale(u, s).magnitude / tile, sw = Vector3.Scale(w, s).magnitude / tile;
            mb.Quad(sub, a, b, cc, e, new Vector2(0f, 0f), new Vector2(su, 0f), new Vector2(su, sw), new Vector2(0f, sw), d);
        }
    }

    class MeshB
    {
        readonly List<Vector3> v = new List<Vector3>();
        readonly List<Vector2> uv = new List<Vector2>();
        readonly List<int>[] t;
        public MeshB(int subs) { t = new List<int>[subs]; for (int i = 0; i < subs; i++) t[i] = new List<int>(); }

        // a, b, c, d go round the quad; the winding is chosen so the face looks along "outward"
        public void Quad(int s, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector2 ua, Vector2 ub, Vector2 uc, Vector2 ud, Vector3 outward)
        {
            int i = v.Count;
            v.Add(a); v.Add(b); v.Add(c); v.Add(d);
            uv.Add(ua); uv.Add(ub); uv.Add(uc); uv.Add(ud);
            if (Vector3.Dot(Vector3.Cross(b - a, c - a), outward) >= 0f) t[s].AddRange(new[] { i, i + 1, i + 2, i, i + 2, i + 3 });
            else t[s].AddRange(new[] { i, i + 2, i + 1, i, i + 3, i + 2 });
        }

        public void Tri(int s, Vector3 a, Vector3 b, Vector3 c, Vector2 ua, Vector2 ub, Vector2 uc, Vector3 outward)
        {
            int i = v.Count;
            v.Add(a); v.Add(b); v.Add(c);
            uv.Add(ua); uv.Add(ub); uv.Add(uc);
            if (Vector3.Dot(Vector3.Cross(b - a, c - a), outward) >= 0f) t[s].AddRange(new[] { i, i + 1, i + 2 });
            else t[s].AddRange(new[] { i, i + 2, i + 1 });
        }

        public Mesh Build(string name)
        {
            var m = new Mesh { name = name };
            m.SetVertices(v);
            m.SetUVs(0, uv);
            m.subMeshCount = t.Length;
            for (int i = 0; i < t.Length; i++) m.SetTriangles(t[i], i);
            m.RecalculateNormals();
            m.RecalculateTangents();
            m.RecalculateBounds();
            return m;
        }
    }
}
