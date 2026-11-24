using System.Collections.Generic;
using UnityEngine;

// Places the imported tree prefab (Dream Tree 2, materials converted to URP) on every child of TreeLine.
// Each child is an empty spot on the ground; the tree gets a random rotation and size. There is no fallback:
// if the prefab is missing, nothing is placed and a warning is logged.
// The prefab's LOD group would hide the whole tree below 10 % screen height (about 120 m for this tree),
// so the switch heights are lowered and the last LOD stays visible to the edge of the field.
// Runs before FieldColliders; the prefab brings its own trunk collider and gets a canopy sphere here.
// Not part of the stage guides: added on request for the visual polish pass.
[DefaultExecutionOrder(-100)]
public class TreeLinePlacer : MonoBehaviour
{
    public GameObject treePrefab;                         // Assets/DreamTree2/Prefab/DreamTree
    public Vector2 scaleRange = new Vector2(0.85f, 1.2f); // random size per tree
    public float[] lodHeights = { 0.25f, 0.08f, 0.003f }; // screen-height switch points, LOD0 to last
    public int seed = 12;

    void Awake()
    {
        if (treePrefab == null) { Debug.LogWarning("TreeLinePlacer: no tree prefab set; no trees placed", this); return; }
        var rnd = new System.Random(seed);
        var spots = new List<Transform>();
        foreach (Transform c in transform) spots.Add(c);
        int placed = 0;
        foreach (Transform spot in spots)
        {
            GameObject tree = Instantiate(treePrefab, spot, false);
            tree.name = treePrefab.name;
            tree.transform.localPosition = Vector3.zero;
            tree.transform.localRotation = Quaternion.Euler(0f, (float)rnd.NextDouble() * 360f, 0f);
            tree.transform.localScale = Vector3.one * Mathf.Lerp(scaleRange.x, scaleRange.y, (float)rnd.NextDouble());
            foreach (Renderer r in tree.GetComponentsInChildren<Renderer>(true))
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            FixLods(tree);
            AddCanopy(tree);
            placed++;
        }
        Debug.Log("TreeLinePlacer: " + placed + " " + treePrefab.name + " trees placed", this);
    }

    void FixLods(GameObject tree)
    {
        LODGroup g = tree.GetComponentInChildren<LODGroup>();
        if (g == null || lodHeights == null || lodHeights.Length == 0) return;
        LOD[] lods = g.GetLODs();
        for (int i = 0; i < lods.Length; i++)
        {
            float h = lodHeights[Mathf.Min(i, lodHeights.Length - 1)];
            if (i > 0) h = Mathf.Min(h, lods[i - 1].screenRelativeTransitionHeight * 0.9f);   // must decrease
            lods[i].screenRelativeTransitionHeight = h;
        }
        g.SetLODs(lods);
    }

    // A sphere around the leaves, so crash pieces and the aircraft hit the crown, not only the trunk.
    void AddCanopy(GameObject tree)
    {
        Renderer[] rs = tree.GetComponentsInChildren<Renderer>(true);
        if (rs.Length == 0) return;
        Bounds b = rs[0].bounds;
        foreach (Renderer r in rs) b.Encapsulate(r.bounds);
        var s = tree.AddComponent<SphereCollider>();
        float scale = Mathf.Max(tree.transform.lossyScale.x, 1e-4f);
        float w = Mathf.Max(b.size.x, b.size.z);
        s.radius = 0.32f * w / scale;
        s.center = tree.transform.InverseTransformPoint(new Vector3(b.center.x, b.min.y + 0.65f * b.size.y, b.center.z));
    }
}
