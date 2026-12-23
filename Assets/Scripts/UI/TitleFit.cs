using TMPro;
using UnityEngine;

// Keeps a panel title inside its panel. A title that is wider than the panel even at its smallest font size is split
// over two lines, at the space that gives the shortest longest line; TMP auto size then picks the font size. A short
// title stays on one line in its original place. Used by the menu board, the how-to panel and the debrief.
public class TitleFit : MonoBehaviour
{
    const float Side = 74f;                // space left and right of a two-line title, clear of the close X

    TMP_Text text;
    Vector2 offsetMin, offsetMax;          // the one-line place
    float up;                              // how far a two-line title moves up
    string source, applied;

    public static void Set(TMP_Text title, string s, float up)
    {
        var fit = title.GetComponent<TitleFit>();
        if (fit == null)
        {
            fit = title.gameObject.AddComponent<TitleFit>();
            fit.text = title;
            fit.offsetMin = title.rectTransform.offsetMin;
            fit.offsetMax = title.rectTransform.offsetMax;
        }
        fit.up = up;
        fit.source = s;
        if (fit.isActiveAndEnabled) fit.Apply();       // a closed panel is done when it opens
    }

    void OnEnable() { if (text != null) Apply(); }

    void Apply()
    {
        if (source == null || source == applied) return;
        applied = source;
        RectTransform rt = text.rectTransform;
        float room = ((RectTransform)rt.parent).rect.width - 2f * Side;
        text.enableAutoSizing = false;
        text.fontSize = text.fontSizeMin;
        string best = source;
        bool split = Width(source) > room;
        if (split)
        {
            float bestWidth = float.MaxValue;
            for (int i = source.IndexOf(' '); i > 0; i = source.IndexOf(' ', i + 1))
            {
                string a = source.Substring(0, i), b = source.Substring(i + 1);
                float w = Mathf.Max(Width(a), Width(b));
                if (w < bestWidth) { bestWidth = w; best = a + "\n" + b; }
            }
        }
        rt.offsetMin = split ? new Vector2(Side, offsetMin.y + up) : offsetMin;
        rt.offsetMax = split ? new Vector2(-Side, offsetMax.y + up) : offsetMax;
        text.enableAutoSizing = true;
        text.text = best;
    }

    float Width(string s) { return text.GetPreferredValues(s, float.PositiveInfinity, float.PositiveInfinity).x; }
}
