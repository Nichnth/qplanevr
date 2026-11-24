using UnityEngine;

// Gives every mesh under this object (hangar, trees, windsock, hill, pad, runway, markers) a static mesh
// collider at start, so crash pieces bounce off them and the aircraft's obstacle sensor sees them.
// Works the same for a later, more detailed airfield model dropped under Field.
// Not part of the stage guides: added on request for the visual polish pass.
public class FieldColliders : MonoBehaviour
{
    public Transform[] skip;   // objects (and their children) that get no collider

    void Awake()
    {
        foreach (MeshFilter mf in GetComponentsInChildren<MeshFilter>(true))
        {
            // skip meshes whose object, or a parent such as a placed tree prefab, already has a collider
            if (mf.sharedMesh == null || mf.GetComponentInParent<Collider>() != null || Skipped(mf.transform)) continue;
            var mc = mf.gameObject.AddComponent<MeshCollider>();
            mc.sharedMesh = mf.sharedMesh;
        }
    }

    bool Skipped(Transform t)
    {
        if (skip == null) return false;
        foreach (Transform s in skip) if (s != null && (t == s || t.IsChildOf(s))) return true;
        return false;
    }
}
