using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// A small caption card floating just above each Touch controller that says what each of its buttons does right now.
// The text follows the situation:
//   - starting guide open:    A Previous, B Next, X Finish guide
//   - RadioMaster plugged in: only the panel buttons (the Touch sticks do not fly then)
//   - flying with the Touch controllers: the virtual radio's sticks and switches as well
// The cards face the eyes and use the panel theme (taken from a ClosablePanel in the scene). They hide when the
// controller is not tracked. Made automatically when the game starts and kept across scene loads.
public class ControllerCaptions : MonoBehaviour
{
    public static bool Shown = true;

    public float above = 0.075f;            // m above the controller
    public float width = 0.13f;             // m
    const float Unit = 0.001f;              // canvas units per metre: 1 unit = 1 mm

    readonly InputAction leftPos = new InputAction("LeftPos", InputActionType.Value, "<XRController>{LeftHand}/devicePosition", expectedControlType: "Vector3");
    readonly InputAction rightPos = new InputAction("RightPos", InputActionType.Value, "<XRController>{RightHand}/devicePosition", expectedControlType: "Vector3");
    readonly InputAction leftTracked = new InputAction("LeftTracked", InputActionType.Button, "<XRController>{LeftHand}/isTracked");
    readonly InputAction rightTracked = new InputAction("RightTracked", InputActionType.Button, "<XRController>{RightHand}/isTracked");

    Card left, right;
    readonly StringBuilder sb = new StringBuilder();
    float nextText;

    class Card
    {
        public GameObject go;
        public RectTransform rt;
        public TextMeshProUGUI text;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Create()
    {
        if (FindFirstObjectByType<ControllerCaptions>() != null) return;
        var go = new GameObject("ControllerCaptions");
        DontDestroyOnLoad(go);
        go.AddComponent<ControllerCaptions>();
    }

    void OnEnable()
    {
        foreach (InputAction a in new[] { leftPos, rightPos, leftTracked, rightTracked }) a.Enable();
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    void OnDisable()
    {
        foreach (InputAction a in new[] { leftPos, rightPos, leftTracked, rightTracked }) a.Disable();
        SceneManager.sceneLoaded -= OnSceneLoaded;
    }

    void Start() { Build(); }

    void OnSceneLoaded(Scene s, LoadSceneMode m) { Build(); }

    void Build()
    {
        UiTheme theme = null;
        foreach (ClosablePanel p in FindObjectsByType<ClosablePanel>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (p.theme != null) { theme = p.theme; break; }
        if (left == null) left = MakeCard("LeftCaptions", theme);
        if (right == null) right = MakeCard("RightCaptions", theme);
    }

    Card MakeCard(string name, UiTheme theme)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(transform, false);
        var canvas = go.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.WorldSpace;
        canvas.sortingOrder = 50;
        var rt = (RectTransform)go.transform;
        rt.sizeDelta = new Vector2(width / Unit, 60f);
        rt.localScale = Vector3.one * Unit;
        rt.pivot = new Vector2(0.5f, 0f);                       // grows upwards from just above the controller

        var bg = new GameObject("Back", typeof(RectTransform)).AddComponent<Image>();
        bg.transform.SetParent(rt, false);
        bg.rectTransform.anchorMin = Vector2.zero; bg.rectTransform.anchorMax = Vector2.one;
        bg.rectTransform.offsetMin = bg.rectTransform.offsetMax = Vector2.zero;
        bg.raycastTarget = false;
        if (theme != null && theme.panelSprite != null)
        {
            bg.sprite = theme.panelSprite; bg.type = Image.Type.Sliced;
            bg.pixelsPerUnitMultiplier = 6f;                    // thin border and small corners at this size
        }
        else bg.color = new Color(0.23f, 0.23f, 0.23f, 0.8f);

        var tx = new GameObject("Text", typeof(RectTransform)).AddComponent<TextMeshProUGUI>();
        tx.transform.SetParent(rt, false);
        tx.rectTransform.anchorMin = Vector2.zero; tx.rectTransform.anchorMax = Vector2.one;
        tx.rectTransform.offsetMin = new Vector2(6f, 4f); tx.rectTransform.offsetMax = new Vector2(-6f, -4f);
        if (theme != null && theme.bodyFont != null) tx.font = theme.bodyFont;
        tx.fontSize = 6.5f;
        tx.lineSpacing = -10f;
        tx.color = Color.white;
        tx.alignment = TextAlignmentOptions.TopLeft;
        tx.textWrappingMode = TextWrappingModes.Normal;
        tx.richText = true;
        tx.raycastTarget = false;
        return new Card { go = go, rt = rt, text = tx };
    }

    void LateUpdate()
    {
        if (left == null || right == null) return;
        Camera cam = Camera.main;
        Transform head = cam != null ? cam.transform : null;
        Transform rig = head != null ? head.parent : null;           // tracking space (Camera Offset)
        if (Time.unscaledTime >= nextText)
        {
            nextText = Time.unscaledTime + 0.25f;
            SetText(left, LeftText());
            SetText(right, RightText());
        }
        Place(left, leftTracked, leftPos, head, rig);
        Place(right, rightTracked, rightPos, head, rig);
    }

    void Place(Card c, InputAction tracked, InputAction pos, Transform head, Transform rig)
    {
        bool on = Shown && head != null && tracked.IsPressed() && c.text.text.Length > 0;
        if (c.go.activeSelf != on) c.go.SetActive(on);
        if (!on) return;
        Vector3 local = pos.ReadValue<Vector3>();
        Vector3 p = (rig != null ? rig.TransformPoint(local) : local) + Vector3.up * above;
        Vector3 look = p - head.position;
        if (look.sqrMagnitude < 1e-6f) return;
        c.rt.SetPositionAndRotation(p, Quaternion.LookRotation(look.normalized, Vector3.up));   // canvas front faces the eyes
    }

    static void SetText(Card c, string s)
    {
        if (c.text.text == s) return;
        c.text.text = s;
        c.text.ForceMeshUpdate();
        float h = c.text.preferredHeight + 8f;
        c.rt.sizeDelta = new Vector2(c.rt.sizeDelta.x, Mathf.Max(20f, h));
    }

    static bool RadioMaster
    {
        get { RcInput r = RcInput.Current; return r != null && (r.Connected || r.Calibrating); }
    }

    const string K = "<color=#ED525A><b>", E = "</b></color>  ";

    string LeftText()
    {
        sb.Length = 0;
        sb.Append("<b>LEFT</b>\n");
        if (StartingGuide.IsActive) { sb.Append(K).Append("X").Append(E).Append("Finish guide\n"); }
        else if (!RadioMaster)
        {
            sb.Append(K).Append("Stick").Append(E).Append("throttle (up/down), yaw (left/right)\n");
            sb.Append(K).Append("Stick click").Append(E).Append("throttle to the middle\n");
            sb.Append(K).Append("Y / X").Append(E).Append("switch SB up / down\n");
            sb.Append(K).Append("Grip").Append(E).Append("tap: switch SD, hold: QRTL (go home)\n");
        }
        sb.Append(K).Append("Menu").Append(E).Append("move the FPV panel\n");
        sb.Append(K).Append("Trigger").Append(E).Append("press the button you point at");
        return sb.ToString();
    }

    string RightText()
    {
        sb.Length = 0;
        sb.Append("<b>RIGHT</b>\n");
        if (StartingGuide.IsActive)
        {
            sb.Append(K).Append("A").Append(E).Append("Previous\n");
            sb.Append(K).Append("B").Append(E).Append("Next\n");
        }
        else
        {
            if (!RadioMaster) sb.Append(K).Append("Stick").Append(E).Append("pitch and roll\n");
            sb.Append(K).Append("A").Append(E).Append(RadioMaster ? "flight panel\n" : "flight panel, hold: ARM / DISARM\n");
            sb.Append(K).Append("B").Append(E).Append("FPV panel\n");
            sb.Append(K).Append("Stick click").Append(E).Append("hide / show radio and debug panels\n");
        }
        sb.Append(K).Append("Grip").Append(E).Append("recentre the view\n");
        sb.Append(K).Append("Trigger").Append(E).Append("press the button you point at");
        return sb.ToString();
    }
}
