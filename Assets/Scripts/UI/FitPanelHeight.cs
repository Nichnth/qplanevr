using TMPro;
using UnityEngine;

// Resizes a panel's height to its text, so long text never runs past the border and short text leaves no big
// empty panel. The text must be stretched inside the panel (fixed insets); everything else in the panel keeps its
// size. Between minHeight and maxHeight the text keeps its full font size; above maxHeight the panel stops growing
// and the text shrinks (TMP auto size, down to minFontSize) to stay inside.
public class FitPanelHeight : MonoBehaviour
{
    public RectTransform panel;
    public TMP_Text text;
    public float minHeight = 200f, maxHeight = 900f;
    public float fontSize = 36f;           // full size
    public float minFontSize = 22f;        // smallest size when the panel is at maxHeight

    string lastText;
    float lastWidth;

    void LateUpdate()
    {
        if (panel == null || text == null) return;
        float width = text.rectTransform.rect.width;
        if (width <= 1f) return;
        if (text.text == lastText && Mathf.Approximately(width, lastWidth)) return;
        lastText = text.text; lastWidth = width;

        float other = panel.rect.height - text.rectTransform.rect.height;   // title, padding, buttons
        text.enableAutoSizing = false;
        text.fontSize = fontSize;
        float need = text.GetPreferredValues(text.text, width, 0f).y + 4f;
        float h = Mathf.Clamp(need + other, minHeight, maxHeight);
        panel.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, h);

        if (need + other > maxHeight)
        {
            text.enableAutoSizing = true;
            text.fontSizeMin = minFontSize; text.fontSizeMax = fontSize;
        }
        text.ForceMeshUpdate();
    }
}
