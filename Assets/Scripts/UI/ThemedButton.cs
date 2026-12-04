using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// Text-only button from the Figma design: red two-tone label, no box. The label colour shows the state:
// normal red, white when the controller ray points at it, darker while pressed, grey when not available.
// The button's Image stays as an invisible hit area. Button.transition is set to None by the theme tool.
[RequireComponent(typeof(Button))]
public class ThemedButton : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerDownHandler, IPointerUpHandler
{
    public UiTheme theme;
    public TMP_Text label;
    public TwoToneText twoTone;

    Button button;
    bool hover, down;
    int shown = -1;

    void Awake() { button = GetComponent<Button>(); }
    void OnEnable() { hover = down = false; shown = -1; }

    public void OnPointerEnter(PointerEventData e) { hover = true; }
    public void OnPointerExit(PointerEventData e) { hover = false; down = false; }
    public void OnPointerDown(PointerEventData e) { down = true; }
    public void OnPointerUp(PointerEventData e) { down = false; }

    void LateUpdate()
    {
        if (theme == null || label == null) return;
        int state = !button.IsInteractable() ? 3 : down ? 2 : hover ? 1 : 0;
        if (state == shown) return;
        shown = state;
        Color top, low;
        switch (state)
        {
            case 1: top = theme.buttonHover; low = theme.buttonHoverLower; break;
            case 2: top = theme.buttonPressed; low = theme.buttonPressedLower; break;
            case 3: top = theme.buttonDisabled; low = theme.buttonDisabledLower; break;
            default: top = theme.button; low = theme.buttonLower; break;
        }
        label.color = top;
        if (twoTone != null) twoTone.SetLower(low, 1f);
    }
}
