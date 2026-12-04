using System.Collections.Generic;
using TMPro;
using UnityEngine;

// Two-tone letters from the Figma design: the lower part of every letter, from the baseline up to
// `split` x font size, is drawn in a darker shade. Each letter quad is cut in two at that height (UVs are
// interpolated, so the glyph itself is unchanged) and the halves get their own vertex colours.
// Works on any number of lines and with italic shear. Only the main font is processed; characters that come
// from a fallback font (other sub-meshes) stay one colour.
[ExecuteAlways]
[RequireComponent(typeof(TextMeshProUGUI))]
public class TwoToneText : MonoBehaviour
{
    public Color lowerTint = new Color32(58, 58, 58, 255);
    [Range(0f, 1f)] public float lowerAmount = 0.15f;   // 0 = one colour, 1 = the lower part is exactly lowerTint
    public float split = 0.4f;                          // x font size above the baseline

    TextMeshProUGUI tmp;
    Mesh mesh;
    Vector3 lastScale;
    readonly List<Vector3> verts = new List<Vector3>();
    readonly List<Vector4> uv0 = new List<Vector4>();
    readonly List<Vector2> uv2 = new List<Vector2>();
    readonly List<Color32> cols = new List<Color32>();
    readonly List<Vector3> norms = new List<Vector3>();
    readonly List<Vector4> tans = new List<Vector4>();
    readonly List<int> tris = new List<int>();

    public void SetLower(Color tint, float amount)
    {
        if (tint == lowerTint && Mathf.Approximately(amount, lowerAmount)) return;
        lowerTint = tint; lowerAmount = amount;
        Apply();
    }

    void OnEnable()
    {
        tmp = GetComponent<TextMeshProUGUI>();
        TMPro_EventManager.TEXT_CHANGED_EVENT.Add(OnTextChanged);
        if (tmp != null) tmp.SetVerticesDirty();
    }

    void OnDisable()
    {
        TMPro_EventManager.TEXT_CHANGED_EVENT.Remove(OnTextChanged);
        if (tmp != null) tmp.SetVerticesDirty();      // back to TMP's own one-colour mesh
    }

    void OnDestroy()
    {
        if (mesh == null) return;
        if (Application.isPlaying) Destroy(mesh); else DestroyImmediate(mesh);
    }

#if UNITY_EDITOR
    void OnValidate() { if (isActiveAndEnabled && tmp != null) tmp.SetVerticesDirty(); }
#endif

    void OnTextChanged(Object o) { if (o == tmp) Apply(); }

    // TMP re-uploads its own mesh without an event when the world scale changes (SDF scale update).
    void LateUpdate()
    {
        if (transform.lossyScale != lastScale) { lastScale = transform.lossyScale; Apply(); }
    }

    void Apply()
    {
        if (tmp == null || !isActiveAndEnabled) return;
        TMP_TextInfo ti = tmp.textInfo;
        if (ti == null || ti.meshInfo == null || ti.meshInfo.Length == 0) return;
        TMP_MeshInfo mi = ti.meshInfo[0];
        if (mi.vertices == null || mi.uvs0 == null || mi.colors32 == null) return;

        verts.Clear(); uv0.Clear(); uv2.Clear(); cols.Clear(); norms.Clear(); tans.Clear(); tris.Clear();
        bool hasUv2 = mi.uvs2 != null && mi.uvs2.Length >= mi.vertices.Length;
        bool hasN = mi.normals != null && mi.normals.Length >= mi.vertices.Length;
        bool hasT = mi.tangents != null && mi.tangents.Length >= mi.vertices.Length;

        for (int c = 0; c < ti.characterCount; c++)
        {
            TMP_CharacterInfo ch = ti.characterInfo[c];
            if (!ch.isVisible || ch.materialReferenceIndex != 0) continue;
            int v = ch.vertexIndex;                       // quad: 0 bottom-left, 1 top-left, 2 top-right, 3 bottom-right
            if (v + 3 >= mi.vertices.Length) continue;
            float y0 = mi.vertices[v].y, y1 = mi.vertices[v + 1].y;
            float cut = ch.baseLine + split * ch.pointSize;
            Color32 top = mi.colors32[v + 1];
            Color32 low = Lower(mi.colors32[v]);
            if (cut <= y0) { Quad(mi, v, 0f, 1f, top, top, hasUv2, hasN, hasT); continue; }
            if (cut >= y1 || y1 - y0 < 1e-4f) { Quad(mi, v, 0f, 1f, low, low, hasUv2, hasN, hasT); continue; }
            float t = (cut - y0) / (y1 - y0);
            Quad(mi, v, 0f, t, low, low, hasUv2, hasN, hasT);
            Quad(mi, v, t, 1f, top, top, hasUv2, hasN, hasT);
        }

        if (mesh == null) { mesh = new Mesh { name = "TwoToneText" }; mesh.hideFlags = HideFlags.HideAndDontSave; mesh.MarkDynamic(); }
        mesh.Clear();
        mesh.SetVertices(verts);
        mesh.SetUVs(0, uv0);
        if (hasUv2) mesh.SetUVs(1, uv2);
        mesh.SetColors(cols);
        if (hasN) mesh.SetNormals(norms);
        if (hasT) mesh.SetTangents(tans);
        mesh.SetTriangles(tris, 0);
        mesh.RecalculateBounds();
        tmp.canvasRenderer.SetMesh(mesh);
    }

    Color32 Lower(Color32 c)
    {
        Color l = Color.Lerp(c, lowerTint, lowerAmount);
        l.a = c.a / 255f;
        return l;
    }

    // Adds the part of quad v between heights a and b (0 = bottom, 1 = top), interpolating every channel.
    void Quad(TMP_MeshInfo mi, int v, float a, float b, Color32 lowCol, Color32 highCol, bool hasUv2, bool hasN, bool hasT)
    {
        int start = verts.Count;
        // bottom-left, top-left, top-right, bottom-right, like TMP
        Add(mi, v, v + 1, a, lowCol, hasUv2, hasN, hasT);
        Add(mi, v, v + 1, b, highCol, hasUv2, hasN, hasT);
        Add(mi, v + 3, v + 2, b, highCol, hasUv2, hasN, hasT);
        Add(mi, v + 3, v + 2, a, lowCol, hasUv2, hasN, hasT);
        tris.Add(start); tris.Add(start + 1); tris.Add(start + 2);
        tris.Add(start + 2); tris.Add(start + 3); tris.Add(start);
    }

    void Add(TMP_MeshInfo mi, int bottom, int top, float t, Color32 col, bool hasUv2, bool hasN, bool hasT)
    {
        verts.Add(Vector3.LerpUnclamped(mi.vertices[bottom], mi.vertices[top], t));
        uv0.Add(Vector4.LerpUnclamped(mi.uvs0[bottom], mi.uvs0[top], t));
        if (hasUv2) uv2.Add(Vector2.LerpUnclamped(mi.uvs2[bottom], mi.uvs2[top], t));
        if (hasN) norms.Add(mi.normals[bottom]);
        if (hasT) tans.Add(mi.tangents[bottom]);
        cols.Add(col);
    }
}
