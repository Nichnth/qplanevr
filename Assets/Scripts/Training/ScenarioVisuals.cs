using System.Collections.Generic;
using UnityEngine;

// Builds gates, hover boxes, the pad ring and heading poles for the active scenario.
public class ScenarioVisuals : MonoBehaviour
{
    public ScenarioRunner runner;
    public FlightView view;
    public Material material;                                  // TrainingUnlit
    public Color current = new Color(1f, 0.85f, 0.1f);        // yellow: the step in progress
    public Color done = new Color(0.2f, 0.9f, 0.3f);
    public Color later = new Color(0.55f, 0.55f, 0.55f);
    public float barWidth = 1.0f;                              // gate bars, m; must stay visible at 200 m
    public float lineWidth = 0.12f;                            // box and ring lines, m
    public float poleDistance = 40f;

    static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
    Transform root;
    readonly List<GameObject> items = new List<GameObject>();

    void OnEnable()
    {
        runner.ScenarioStarted += Build;
        runner.ObjectiveStarted += OnStep;
    }

    void OnDisable()
    {
        runner.ScenarioStarted -= Build;
        runner.ObjectiveStarted -= OnStep;
    }

    void Build(ScenarioDefinition s)
    {
        if (root != null) Destroy(root.gameObject);
        items.Clear();
        root = new GameObject("ScenarioVisuals").transform;
        // Root at the pad, turned to the take-off heading: local x = right, y = up, z = along.
        root.SetPositionAndRotation(Vector3.zero, Quaternion.Euler(0f, view.takeoffHeadingDeg, 0f));
        foreach (ScenarioObjective o in s.objectives) items.Add(o.showVisual ? Make(o) : null);
    }

    void OnStep(int index, ScenarioObjective o)
    {
        for (int i = 0; i < items.Count; i++)
            Paint(items[i], i < index ? done : i == index ? current : later);
    }

    GameObject Make(ScenarioObjective o)
    {
        Vector3 c = new Vector3(o.center.y, o.center.z, o.center.x);      // (right, up, along)
        Vector3 h = new Vector3(o.halfSize.y, o.halfSize.z, o.halfSize.x);
        var go = new GameObject(o.kind + " " + o.title);
        go.transform.SetParent(root, false);
        switch (o.kind)
        {
            case ObjectiveKind.HoldBox:
                go.transform.localPosition = c;
                Line(go, false,
                    new Vector3(-h.x, -h.y, -h.z), new Vector3(h.x, -h.y, -h.z), new Vector3(h.x, -h.y, h.z), new Vector3(-h.x, -h.y, h.z),
                    new Vector3(-h.x, -h.y, -h.z), new Vector3(-h.x, h.y, -h.z), new Vector3(h.x, h.y, -h.z), new Vector3(h.x, h.y, h.z),
                    new Vector3(-h.x, h.y, h.z), new Vector3(-h.x, h.y, -h.z), new Vector3(h.x, h.y, -h.z), new Vector3(h.x, -h.y, -h.z),
                    new Vector3(h.x, -h.y, h.z), new Vector3(h.x, h.y, h.z), new Vector3(-h.x, h.y, h.z), new Vector3(-h.x, -h.y, h.z));
                break;
            case ObjectiveKind.Gate:
                go.transform.localPosition = c;
                Bar(go, new Vector3(-h.x, 0f, 0f), new Vector3(barWidth, 2f * h.y + barWidth, barWidth));
                Bar(go, new Vector3(h.x, 0f, 0f), new Vector3(barWidth, 2f * h.y + barWidth, barWidth));
                Bar(go, new Vector3(0f, h.y, 0f), new Vector3(2f * h.x + barWidth, barWidth, barWidth));
                Bar(go, new Vector3(0f, -h.y, 0f), new Vector3(2f * h.x + barWidth, barWidth, barWidth));
                break;
            case ObjectiveKind.Land:
                go.transform.localPosition = new Vector3(c.x, 0.05f, c.z);
                var pts = new Vector3[48];
                for (int i = 0; i < pts.Length; i++)
                {
                    float a = i * Mathf.PI * 2f / pts.Length;
                    pts[i] = new Vector3(Mathf.Cos(a) * o.value, 0f, Mathf.Sin(a) * o.value);
                }
                Line(go, true, pts);
                break;
            case ObjectiveKind.Heading:
                go.transform.localPosition = Quaternion.Euler(0f, o.value, 0f) * Vector3.forward * poleDistance;
                Bar(go, new Vector3(0f, 7.5f, 0f), new Vector3(0.6f, 15f, 0.6f));
                break;
            default:
                Destroy(go);
                return null;
        }
        return go;
    }

    void Bar(GameObject parent, Vector3 localPos, Vector3 size)
    {
        GameObject b = GameObject.CreatePrimitive(PrimitiveType.Cube);
        Destroy(b.GetComponent<Collider>());              // keep XR rays and physics unaffected
        b.transform.SetParent(parent.transform, false);
        b.transform.localPosition = localPos;
        b.transform.localScale = size;
        b.GetComponent<Renderer>().sharedMaterial = material;
    }

    void Line(GameObject go, bool loop, params Vector3[] pts)
    {
        var lr = go.AddComponent<LineRenderer>();
        lr.useWorldSpace = false;
        lr.loop = loop;
        lr.positionCount = pts.Length;
        lr.SetPositions(pts);
        lr.widthMultiplier = lineWidth;
        lr.sharedMaterial = material;
    }

    void Paint(GameObject go, Color colour)
    {
        if (go == null) return;
        var mpb = new MaterialPropertyBlock();
        mpb.SetColor(BaseColor, colour);
        foreach (Renderer r in go.GetComponentsInChildren<Renderer>()) r.SetPropertyBlock(mpb);
    }
}
