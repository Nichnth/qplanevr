using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

// Tools > Radio > Build RadioMaster model: turns the RadioMaster Pocket scan (Assets/Models/RadioMaster_Pocket_LQ.stl,
// one fused mesh, millimetres, tilted) into a prefab with the two sticks as separate parts that pivot in their gimbals:
//   Assets/Models/RadioMaster/*.asset            body, left stick and right stick meshes, and the plastic material
//   Assets/Resources/RadioMasterPocket.prefab    HandheldRadio, loaded at run time and placed in front of the camera
// The frame below was measured from the scan: origin = centre of the face between the sticks, x to the right,
// y out of the face, z towards the antenna. Each stick = every triangle above the face (y > CutY) within StickRadius
// of its gimbal axis; it pivots at PivotY below the face.
public static class RadioModelBuilder
{
    const string Stl = "Assets/Models/RadioMaster_Pocket_LQ.stl";
    const string Folder = "Assets/Models/RadioMaster";
    const string PrefabPath = "Assets/Resources/RadioMasterPocket.prefab";

    static readonly Vector3 Origin = new Vector3(-10.699f, 6.66f, 26.368f);          // mm, scan coordinates
    static readonly Vector3 Right = new Vector3(-0.92168f, -0.38446f, 0.052f);
    static readonly Vector3 Up = new Vector3(-0.17599f, 0.29487f, -0.93919f);
    static readonly Vector3 Fwd = new Vector3(-0.34575f, 0.87478f, 0.33944f);
    const float StickX = 0.04131f, PivotY = -0.006f, CutY = 0.001f, StickRadius = 0.011f;   // m

    [MenuItem("Tools/Radio/Preview step arrows (Play mode)")]
    static void PreviewCues() { RadioCues.Preview = !RadioCues.Preview; Debug.Log("RadioCues preview " + (RadioCues.Preview ? "on" : "off")); }

    [MenuItem("Tools/Radio/Build RadioMaster model")]
    static void Build()
    {
        if (!File.Exists(Stl)) { Debug.LogError("RadioModelBuilder: " + Stl + " not found."); return; }
        byte[] data = File.ReadAllBytes(Stl);
        int n = System.BitConverter.ToInt32(data, 80);
        var body = new Part(); var left = new Part(); var right = new Part();
        var lp = new Vector3(-StickX, PivotY, 0f); var rp = new Vector3(StickX, PivotY, 0f);
        var v = new Vector3[3];
        for (int i = 0; i < n; i++)
        {
            int o = 84 + i * 50 + 12;
            for (int k = 0; k < 3; k++)
            {
                var p = new Vector3(System.BitConverter.ToSingle(data, o + k * 12), System.BitConverter.ToSingle(data, o + k * 12 + 4),
                                    System.BitConverter.ToSingle(data, o + k * 12 + 8)) - Origin;
                v[k] = new Vector3(Vector3.Dot(p, Right), Vector3.Dot(p, Up), Vector3.Dot(p, Fwd)) * 0.001f;
            }
            if (InStick(v, lp)) left.Add(v, lp);
            else if (InStick(v, rp)) right.Add(v, rp);
            else body.Add(v, Vector3.zero);
        }

        if (!AssetDatabase.IsValidFolder(Folder)) AssetDatabase.CreateFolder("Assets/Models", "RadioMaster");
        if (!AssetDatabase.IsValidFolder("Assets/Resources")) AssetDatabase.CreateFolder("Assets", "Resources");
        Mesh bodyMesh = Save(body.ToMesh("RadioMaster_Body"), Folder + "/RadioMaster_Body.asset");
        Mesh leftMesh = Save(left.ToMesh("RadioMaster_LeftStick"), Folder + "/RadioMaster_LeftStick.asset");
        Mesh rightMesh = Save(right.ToMesh("RadioMaster_RightStick"), Folder + "/RadioMaster_RightStick.asset");
        Material plastic = MakeMaterial(Folder + "/RadioMaster_Plastic.mat", new Color(0.13f, 0.135f, 0.15f), 0.35f);
        Material caps = MakeMaterial(Folder + "/RadioMaster_StickCaps.mat", new Color(0.62f, 0.64f, 0.67f), 0.55f);

        var root = new GameObject("RadioMasterPocket");
        var radio = root.AddComponent<HandheldRadio>();
        Renderer(root.transform, "Body", bodyMesh, plastic, Vector3.zero);
        radio.leftGimbal = new GameObject("LeftGimbal").transform;
        radio.leftGimbal.SetParent(root.transform, false);
        radio.leftGimbal.localPosition = lp;
        Renderer(radio.leftGimbal, "LeftStick", leftMesh, caps, Vector3.zero);
        radio.rightGimbal = new GameObject("RightGimbal").transform;
        radio.rightGimbal.SetParent(root.transform, false);
        radio.rightGimbal.localPosition = rp;
        Renderer(radio.rightGimbal, "RightStick", rightMesh, caps, Vector3.zero);
        PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
        Object.DestroyImmediate(root);
        AssetDatabase.SaveAssets();
        Debug.Log(string.Format("RadioModelBuilder: {0} triangles; body {1}, left stick {2}, right stick {3}. Prefab {4}.",
            n, body.Tris, left.Tris, right.Tris, PrefabPath));
    }

    // Renders the prefab to <project>/Temp/RadioPreview_*.png: at rest, and with both sticks deflected, to check the cut.
    [MenuItem("Tools/Radio/Render RadioMaster preview")]
    static void Preview()
    {
        var prefab = AssetDatabase.LoadAssetAtPath<HandheldRadio>(PrefabPath);
        if (prefab == null) { Debug.LogError("RadioModelBuilder: build the model first."); return; }
        var radio = (HandheldRadio)PrefabUtility.InstantiatePrefab(prefab);
        radio.transform.position = new Vector3(0f, -500f, 0f);
        var cues = radio.gameObject.AddComponent<RadioCues>();      // sample step arrows on the "moved" renders
        cues.Build();
        bool wasPreview = RadioCues.Preview;
        var camGo = new GameObject("RadioPreviewCam");
        var cam = camGo.AddComponent<Camera>();
        cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(0.35f, 0.37f, 0.4f);
        cam.fieldOfView = 30f; cam.nearClipPlane = 0.01f; cam.farClipPlane = 5f; cam.enabled = false;
        var lightGo = new GameObject("RadioPreviewLight");
        var light = lightGo.AddComponent<Light>(); light.type = LightType.Directional; light.intensity = 1.3f;
        lightGo.transform.rotation = Quaternion.Euler(50f, -30f, 0f);
        string dir = Path.GetFullPath(Path.Combine(Application.dataPath, "../Temp"));
        Vector3 c = radio.transform.position;
        var views = new[] { new Vector3(0f, 0.32f, -0.32f), new Vector3(0.28f, 0.2f, -0.3f) };
        for (int s = 0; s < 2; s++)
        {
            radio.leftGimbal.localRotation = s == 0 ? Quaternion.identity : Quaternion.Euler(25f, 0f, -25f);
            radio.rightGimbal.localRotation = s == 0 ? Quaternion.identity : Quaternion.Euler(-25f, 0f, 25f);
            RadioCues.Preview = s == 1;
            cues.Tick();
            Canvas.ForceUpdateCanvases();
            for (int k = 0; k < views.Length; k++)
            {
                // the "moved" renders also show the step card above the radio: step back and aim between the two
                cam.transform.position = c + (s == 1 ? views[k] * 1.7f + new Vector3(0f, 0.05f, 0f) : views[k]);
                cam.transform.LookAt(c + (s == 1 ? new Vector3(0f, 0.04f, 0.05f) : new Vector3(0f, 0.01f, 0.005f)));
                RadioCues.FaceTarget = cam.transform;
                cues.Tick();
                Canvas.ForceUpdateCanvases();
                var rt = new RenderTexture(1200, 900, 24) { antiAliasing = 4 };
                cam.targetTexture = rt; cam.aspect = 1200f / 900f;
                var req = new RenderPipeline.StandardRequest { destination = rt };
                if (RenderPipeline.SupportsRenderRequest(cam, req)) RenderPipeline.SubmitRenderRequest(cam, req); else cam.Render();
                RenderTexture.active = rt;
                var tex = new Texture2D(1200, 900, TextureFormat.RGB24, false);
                tex.ReadPixels(new Rect(0, 0, 1200, 900), 0, 0); tex.Apply();
                RenderTexture.active = null;
                File.WriteAllBytes(Path.Combine(dir, "RadioPreview_" + (s == 0 ? "rest" : "moved") + "_" + k + ".png"), tex.EncodeToPNG());
                Object.DestroyImmediate(tex); cam.targetTexture = null; rt.Release(); Object.DestroyImmediate(rt);
            }
        }
        RadioCues.Preview = wasPreview;
        RadioCues.FaceTarget = null;
        Object.DestroyImmediate(radio.gameObject); Object.DestroyImmediate(camGo); Object.DestroyImmediate(lightGo);
        Debug.Log("RadioModelBuilder: preview saved to " + dir);
    }

    static bool InStick(Vector3[] v, Vector3 pivot)
    {
        foreach (Vector3 p in v)
        {
            if (p.y <= CutY) return false;
            if (new Vector2(p.x - pivot.x, p.z - pivot.z).magnitude > StickRadius) return false;
        }
        return true;
    }

    static void Renderer(Transform parent, string name, Mesh mesh, Material mat, Vector3 pos)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = pos;
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        var r = go.AddComponent<MeshRenderer>();
        r.sharedMaterial = mat;
        r.shadowCastingMode = ShadowCastingMode.Off;
    }

    static Mesh Save(Mesh m, string path)
    {
        var old = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        if (old == null) { AssetDatabase.CreateAsset(m, path); return m; }
        EditorUtility.CopySerialized(m, old);
        Object.DestroyImmediate(m);
        return old;
    }

    static Material MakeMaterial(string path, Color c, float smooth)
    {
        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat == null)
        {
            Shader s = Shader.Find("Universal Render Pipeline/Lit");
            mat = new Material(s != null ? s : Shader.Find("Standard"));
            AssetDatabase.CreateAsset(mat, path);
        }
        mat.SetColor("_BaseColor", c);
        mat.SetFloat("_Smoothness", smooth);
        EditorUtility.SetDirty(mat);
        return mat;
    }

    // Welds the scan's loose triangles (same position = same vertex) so the normals come out smooth.
    class Part
    {
        readonly List<Vector3> verts = new List<Vector3>();
        readonly List<int> tris = new List<int>();
        readonly Dictionary<Vector3Int, int> index = new Dictionary<Vector3Int, int>();
        public int Tris { get { return tris.Count / 3; } }

        public void Add(Vector3[] v, Vector3 offset)
        {
            // the frame is mirrored relative to the scan (left-handed Unity), so the winding is swapped to keep faces outward
            tris.Add(Index(v[0] - offset)); tris.Add(Index(v[2] - offset)); tris.Add(Index(v[1] - offset));
        }

        int Index(Vector3 p)
        {
            var k = new Vector3Int(Mathf.RoundToInt(p.x * 1e5f), Mathf.RoundToInt(p.y * 1e5f), Mathf.RoundToInt(p.z * 1e5f));
            int i;
            if (index.TryGetValue(k, out i)) return i;
            i = verts.Count;
            verts.Add(p);
            index[k] = i;
            return i;
        }

        public Mesh ToMesh(string name)
        {
            var m = new Mesh { name = name, indexFormat = verts.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
            m.SetVertices(verts);
            m.SetTriangles(tris, 0);
            m.RecalculateNormals();
            m.RecalculateBounds();
            return m;
        }
    }
}
