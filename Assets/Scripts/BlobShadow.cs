using UnityEngine;

public class BlobShadow : MonoBehaviour
{
    public Transform aircraft;
    public float size = 2f;          // about the wingspan, metres
    public float fadeHeight = 40f;   // shadow gone above this height

    Material mat;   // instance created once; no per-frame allocation

    void Start() { mat = GetComponent<Renderer>().material; }

    void LateUpdate()
    {
        Vector3 p = aircraft.position;
        float k = Mathf.Clamp01(1f - p.y / fadeHeight);
        transform.position = new Vector3(p.x, 0.03f, p.z);
        transform.rotation = Quaternion.Euler(90f, aircraft.eulerAngles.y, 0f);
        transform.localScale = Vector3.one * size;
        Color c = mat.color;
        c.a = 0.6f * k;
        mat.color = c;
    }
}
