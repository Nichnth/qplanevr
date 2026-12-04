using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Swaps the box placeholder under Aircraft/Visual for the Blender model in Assets/Models/Quadplane.glb
// (source: Art/Quadplane.blend). The functional transforms stay: MotorN_Hub and Pusher_Hub keep their
// PropSpinner, the *_Hinge objects keep their ControlSurface, LightL/LightR/Strobe stay for VisibilityAid.
// They are moved to the model's positions and the model's props and surfaces are put under them.
// CrashEffects part groups are rebuilt for the model's parts. One Undo step.
// Not part of the stage guides: added on request with the aircraft model.
public static class InstallQuadplaneModel
{
    const string ModelPath = "Assets/Models/Quadplane.glb";
    const string ModelName = "QuadplaneModel";

    static readonly string[] PlaceholderMeshes =
        { "Fuselage", "Wing", "WingUnderside", "TipMark", "BoomL", "BoomR", "HStab", "VStab" };

    [MenuItem("Tools/Aircraft/Install Quadplane model")]
    public static void Install()
    {
        CrashEffects crash = Object.FindFirstObjectByType<CrashEffects>(FindObjectsInactive.Include);
        Transform visual = crash != null && crash.visual != null ? crash.visual : GameObject.Find("Aircraft/Visual")?.transform;
        if (visual == null) { Debug.LogError("Install Quadplane model: Aircraft/Visual not found in the open scene."); return; }
        if (visual.Find(ModelName) != null) { Debug.LogWarning("Install Quadplane model: already installed."); return; }

        var asset = AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath);
        if (asset == null) { Debug.LogError("Install Quadplane model: " + ModelPath + " not imported (is glTFast installed?)."); return; }

        Undo.IncrementCurrentGroup();
        Undo.SetCurrentGroupName("Install Quadplane model");
        int group = Undo.GetCurrentGroup();

        // 1. Model under Visual, unpacked so its parts can be moved.
        var inst = (GameObject)PrefabUtility.InstantiatePrefab(asset);
        Undo.RegisterCreatedObjectUndo(inst, "model");
        if (PrefabUtility.IsPartOfPrefabInstance(inst))
            PrefabUtility.UnpackPrefabInstance(inst, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
        inst.name = ModelName;
        inst.transform.SetParent(visual, false);
        inst.transform.localPosition = Vector3.zero;
        inst.transform.localRotation = Quaternion.identity;
        inst.transform.localScale = Vector3.one;
        Transform model = inst.transform;

        // Skids on the Aircraft origin (the ground when landed), as the placeholder's fuselage bottom was.
        Transform aircraft = visual.parent != null ? visual.parent : visual;
        float minY = float.MaxValue;
        foreach (MeshFilter mf in model.GetComponentsInChildren<MeshFilter>(true))
        {
            if (mf.sharedMesh == null || mf.name.EndsWith("_Blur")) continue;
            Bounds b = mf.sharedMesh.bounds;
            for (int i = 0; i < 8; i++)
            {
                Vector3 c = b.center + Vector3.Scale(b.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                minY = Mathf.Min(minY, aircraft.InverseTransformPoint(mf.transform.TransformPoint(c)).y);
            }
        }
        model.position += aircraft.TransformVector(new Vector3(0f, -minY, 0f));

        // 2. Props: the old hub moves to the model's hub and takes the model's prop, blur disc and spinner.
        foreach (string hubName in new[] { "Motor1_Hub", "Motor2_Hub", "Motor3_Hub", "Motor4_Hub", "Pusher_Hub" })
        {
            Transform oldHub = visual.Find(hubName), newHub = FindDeep(model, hubName);
            if (oldHub == null || newHub == null) { Debug.LogWarning("Install Quadplane model: " + hubName + " missing."); continue; }
            Adopt(oldHub, newHub);
            var ps = oldHub.GetComponent<PropSpinner>();
            if (ps != null)
            {
                string prefix = hubName.Replace("_Hub", "");
                Undo.RecordObject(ps, "prop");
                ps.blades = oldHub.Find(prefix + "_Prop")?.gameObject;
                ps.blurDisc = oldHub.Find(prefix + "_Blur")?.gameObject;
                if (ps.blurDisc != null) ps.blurDisc.SetActive(false);
                EditorUtility.SetDirty(ps);
            }
        }

        // 3. Control surfaces: the hinge moves onto the model surface's hinge line and takes the surface.
        var hinges = new Dictionary<string, string>
        {
            { "AileronL_Hinge", "AileronL" }, { "AileronR_Hinge", "AileronR" },
            { "Elevator_Hinge", "Elevator" }, { "Rudder_Hinge", "RudderL" },
        };
        foreach (var kv in hinges)
        {
            Transform hinge = visual.Find(kv.Key), surf = FindDeep(model, kv.Value);
            if (hinge == null || surf == null) { Debug.LogWarning("Install Quadplane model: " + kv.Key + " or " + kv.Value + " missing."); continue; }
            AdoptSurface(hinge, surf);
        }
        // Twin tail: a second rudder hinge, a copy of the first (same servo output and settings).
        Transform rudder = visual.Find("Rudder_Hinge"), rudderR = FindDeep(model, "RudderR");
        Transform rudder2 = null;
        if (rudder != null && rudderR != null)
        {
            var go = new GameObject("Rudder2_Hinge");
            Undo.RegisterCreatedObjectUndo(go, "rudder2");
            rudder2 = go.transform;
            rudder2.SetParent(visual, false);
            rudder2.SetSiblingIndex(rudder.GetSiblingIndex() + 1);
            var src = rudder.GetComponent<ControlSurface>();
            if (src != null) EditorUtility.CopySerialized(src, go.AddComponent<ControlSurface>());
            AdoptSurface(rudder2, rudderR);
        }

        // 4. Lights onto the model's anchors (VisibilityAid keeps its references).
        foreach (var kv in new Dictionary<string, string> { { "LightL", "LightL_Anchor" }, { "LightR", "LightR_Anchor" }, { "Strobe", "Strobe_Anchor" } })
        {
            Transform light = visual.Find(kv.Key), anchor = FindDeep(model, kv.Value);
            if (anchor == null) continue;
            if (light != null) { Undo.RecordObject(light, "light"); light.position = anchor.position; }
            Undo.DestroyObjectImmediate(anchor.gameObject);
        }

        // 5. Placeholder boxes go.
        foreach (string n in PlaceholderMeshes)
        {
            Transform t = visual.Find(n);
            if (t != null) Undo.DestroyObjectImmediate(t.gameObject);
        }

        // 6. Crash break-up groups for the model's parts.
        if (crash != null)
        {
            var so = new SerializedObject(crash);
            var parts = so.FindProperty("parts");
            var groups = new List<(string name, bool split, Transform[] members)>
            {
                ("Fuselage", false, new[] { FindDeep(model, "Body"), visual.Find("Pusher_Hub") }),
                ("Wing", true, new[] { FindDeep(model, "WingL"), FindDeep(model, "WingR"), visual.Find("AileronL_Hinge"), visual.Find("AileronR_Hinge") }),
                ("BoomL", false, new[] { FindDeep(model, "BoomAssyL") }),
                ("BoomR", false, new[] { FindDeep(model, "BoomAssyR") }),
                ("Tail", false, new[] { FindDeep(model, "TailAssy"), visual.Find("Elevator_Hinge"), visual.Find("Rudder_Hinge"), rudder2 }),
                ("Motor1", false, new[] { visual.Find("Motor1_Hub") }),
                ("Motor2", false, new[] { visual.Find("Motor2_Hub") }),
                ("Motor3", false, new[] { visual.Find("Motor3_Hub") }),
                ("Motor4", false, new[] { visual.Find("Motor4_Hub") }),
            };
            parts.arraySize = groups.Count;
            for (int i = 0; i < groups.Count; i++)
            {
                var p = parts.GetArrayElementAtIndex(i);
                p.FindPropertyRelative("name").stringValue = groups[i].name;
                p.FindPropertyRelative("splitLeftRight").boolValue = groups[i].split;
                var m = p.FindPropertyRelative("members");
                Transform[] ms = groups[i].members.Where(t => t != null).ToArray();
                m.arraySize = ms.Length;
                for (int j = 0; j < ms.Length; j++) m.GetArrayElementAtIndex(j).objectReferenceValue = ms[j];
            }
            so.ApplyModifiedProperties();
        }

        Undo.CollapseUndoOperations(group);
        EditorSceneManager.MarkSceneDirty(visual.gameObject.scene);
        Selection.activeTransform = model;
        Debug.Log("Install Quadplane model: done. Save the scene to keep it (Ctrl+Z undoes it).");
    }

    // Moves `target` to `source`'s place, deletes target's old children, moves source's children under target
    // and removes the now empty source.
    static void Adopt(Transform target, Transform source)
    {
        Undo.RecordObject(target, "move");
        target.position = source.position;
        foreach (Transform c in target.Cast<Transform>().ToArray()) Undo.DestroyObjectImmediate(c.gameObject);
        foreach (Transform c in source.Cast<Transform>().ToArray()) Undo.SetTransformParent(c, target, "adopt");
        Undo.DestroyObjectImmediate(source.gameObject);
    }

    static void AdoptSurface(Transform hinge, Transform surf)
    {
        Undo.RecordObject(hinge, "move");
        hinge.position = surf.position;
        foreach (Transform c in hinge.Cast<Transform>().ToArray()) Undo.DestroyObjectImmediate(c.gameObject);
        Undo.SetTransformParent(surf, hinge, "adopt");
    }

    // For a scene where the model is already installed: copies the tail logos (Logo_GA on FinL, Logo_IF on FinR)
    // from the re-imported Quadplane.glb onto the installed fins, replacing older copies. One Undo step.
    [MenuItem("Tools/Aircraft/Update tail logos")]
    public static void UpdateLogos()
    {
        CrashEffects crash = Object.FindFirstObjectByType<CrashEffects>(FindObjectsInactive.Include);
        Transform visual = crash != null && crash.visual != null ? crash.visual : GameObject.Find("Aircraft/Visual")?.transform;
        Transform model = visual != null ? visual.Find(ModelName) : null;
        if (model == null) { Debug.LogError("Update tail logos: install the model first (Tools > Aircraft > Install Quadplane model)."); return; }
        var asset = AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath);
        if (asset == null) { Debug.LogError("Update tail logos: " + ModelPath + " not imported."); return; }

        Undo.IncrementCurrentGroup();
        Undo.SetCurrentGroupName("Update tail logos");
        int group = Undo.GetCurrentGroup();
        int done = 0;
        foreach (string logoName in new[] { "Logo_GA", "Logo_IF" })
        {
            Transform src = FindDeep(asset.transform, logoName);
            if (src == null || src.parent == null) { Debug.LogWarning("Update tail logos: " + logoName + " not in " + ModelPath); continue; }
            Transform fin = FindDeep(model, src.parent.name);
            if (fin == null) { Debug.LogWarning("Update tail logos: " + src.parent.name + " not in the scene model."); continue; }
            Transform old = fin.Find(logoName);
            if (old != null) Undo.DestroyObjectImmediate(old.gameObject);
            var copy = Object.Instantiate(src.gameObject, fin, false);
            copy.name = logoName;
            copy.transform.localPosition = src.localPosition;
            copy.transform.localRotation = src.localRotation;
            copy.transform.localScale = src.localScale;
            Undo.RegisterCreatedObjectUndo(copy, "logo");
            done++;
        }
        Undo.CollapseUndoOperations(group);
        EditorSceneManager.MarkSceneDirty(model.gameObject.scene);
        Debug.Log("Update tail logos: " + done + " logos placed. Save the scene to keep them.");
    }

    static Transform FindDeep(Transform root, string name)
    {
        foreach (Transform t in root.GetComponentsInChildren<Transform>(true)) if (t.name == name) return t;
        return null;
    }
}
