using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// A panel with its own open/close logic (the how-to panel, the debrief) implements this, and ClosablePanel calls it.
public interface IClosable
{
    bool IsOpen { get; }
    void Close();
    void Reopen();
}

// Adds a small X button to the top right of a panel, and keeps a list of the open panels so one input can
// close them one by one:
//  - Touch controllers: point the ray at the X and pull the trigger.
//  - RC transmitter (stage 11): one switch (HowToToggle, Radio Close Control) calls CloseTopOrReopen(): it closes
//    the panel opened most recently; when every panel is closed it opens them all again.
//  - Editor: Escape does the same.
// Without an owner (IClosable) the panel is hidden with a CanvasGroup, so its scripts keep running.
public class ClosablePanel : MonoBehaviour
{
    public UiTheme theme;
    public MonoBehaviour owner;            // implements IClosable; empty = hide this object with a CanvasGroup
    public RectTransform corner;           // where the X goes (top right); empty = this object
    public float buttonSize = 64f;         // canvas units (hit area)
    public float inset = 14f;              // from the top-right corner, inside the border
    public bool reopenWithBoards = true;   // false: stays closed when a run starts or ends (radio and debug panels)

    static readonly List<ClosablePanel> all = new List<ClosablePanel>();
    CanvasGroup group;
    bool wasOpen;
    float openedAt;
    Button xButton;

    IClosable Owner { get { return owner as IClosable; } }

    public bool IsOpen
    {
        get
        {
            if (Owner != null) return Owner.IsOpen;
            return group == null || group.alpha > 0.5f;
        }
    }

    void Awake()
    {
        if (Owner == null)
        {
            group = GetComponent<CanvasGroup>();
            if (group == null) group = gameObject.AddComponent<CanvasGroup>();
        }
    }

    void OnEnable() { all.Add(this); }
    void OnDisable() { all.Remove(this); }

    void Start() { BuildButton(); }

    void Update()
    {
        bool open = IsOpen;
        if (open && !wasOpen) openedAt = Time.unscaledTime;   // also when the owner opens itself (new step, new result)
        wasOpen = open;
        if (xButton == null) BuildButton();                     // the owner may build its panel later
    }

    public void Close()
    {
        if (!IsOpen) return;
        if (Owner != null) Owner.Close();
        else { group.alpha = 0f; group.interactable = false; group.blocksRaycasts = false; }
    }

    public void Open()
    {
        if (Owner != null) { if (!Owner.IsOpen) Owner.Reopen(); return; }
        if (group.alpha > 0.5f) return;
        group.alpha = 1f; group.interactable = true; group.blocksRaycasts = true;
    }

    // Closes the most recently opened panel; when none is open, opens every panel again. Returns true if one closed.
    public static bool CloseTopOrReopen()
    {
        ClosablePanel top = null;
        foreach (ClosablePanel p in all)
            if (p.IsOpen && (top == null || p.openedAt > top.openedAt)) top = p;
        if (top != null) { top.Close(); return true; }
        foreach (ClosablePanel p in all.ToArray()) p.Open();
        return false;
    }

    // Opens the panels that are hidden with a CanvasGroup (menu, banner); used when a run starts or ends.
    public static void ReopenBoards()
    {
        foreach (ClosablePanel p in all.ToArray()) if (p.Owner == null && p.reopenWithBoards) p.Open();
    }

    void BuildButton()
    {
        RectTransform parent = corner != null ? corner : transform as RectTransform;
        if (parent == null || xButton != null) return;

        var go = new GameObject("CloseX", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button));
        go.layer = parent.gameObject.layer;
        var rt = go.GetComponent<RectTransform>();
        rt.SetParent(parent, false);
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(1f, 1f);
        rt.anchoredPosition = new Vector2(-inset, -inset);
        rt.sizeDelta = new Vector2(buttonSize, buttonSize);
        go.GetComponent<Image>().color = new Color(1f, 1f, 1f, 0f);   // invisible hit area
        xButton = go.GetComponent<Button>();
        xButton.transition = Selectable.Transition.None;
        xButton.onClick.AddListener(Close);

        var lg = new GameObject("X", typeof(RectTransform));
        lg.layer = go.layer;
        var lrt = lg.GetComponent<RectTransform>();
        lrt.SetParent(rt, false);
        lrt.anchorMin = Vector2.zero; lrt.anchorMax = Vector2.one; lrt.offsetMin = lrt.offsetMax = Vector2.zero;
        var label = lg.AddComponent<TextMeshProUGUI>();
        label.text = "X";
        label.alignment = TextAlignmentOptions.Center;
        label.textWrappingMode = TextWrappingModes.NoWrap;
        label.raycastTarget = false;
        label.fontSize = buttonSize * 0.6f;
        if (theme != null)
        {
            if (theme.titleFont != null) label.font = theme.titleFont;
            label.color = theme.button;
            var two = lg.AddComponent<TwoToneText>();
            two.lowerTint = theme.buttonLower; two.lowerAmount = 1f; two.split = theme.splitAboveBaseline;
            var tb = go.AddComponent<ThemedButton>();
            tb.theme = theme; tb.label = label; tb.twoTone = two;
        }
        rt.SetAsLastSibling();
    }
}
