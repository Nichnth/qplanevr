using TMPro;
using UnityEngine;

// The panel look from the Figma design (Design-Page, frame 60:2): a dark see-through panel with a grey rounded
// border, a white display-font title, white body text, and text-only red buttons. Title and button letters are
// two-tone: their lower part is a darker shade (TwoToneText).
// Sizes are the design's pixels times `scale`, so the VR panels stay readable (body 12 px x 3 = 36 units).
// Tools > UI > Apply panel theme writes this look into the training scenes; edit the asset, then run it again.
[CreateAssetMenu(menuName = "Trainer/UI Theme", fileName = "UiTheme")]
public class UiTheme : ScriptableObject
{
    [Header("Fonts (empty = keep the current font)")]
    public TMP_FontAsset titleFont;        // Thuast (display font): titles and buttons
    public TMP_FontAsset bodyFont;         // Inter Regular: body text

    [Header("Panel")]
    public Sprite panelSprite;             // rounded panel with border, made by Tools > UI > Apply panel theme
    public Color panelFill = new Color32(58, 58, 58, 179);     // rgba(58,58,58,0.7)
    public Color panelBorder = new Color32(153, 153, 153, 255); // #999
    public float scale = 3f;               // canvas units per design pixel
    public float borderPx = 4f, radiusPx = 8f, paddingPx = 16f, gapPx = 16f;

    [Header("Text (design px)")]
    public float titleSizePx = 20f, bodySizePx = 12f, buttonSizePx = 10f;
    public Color text = Color.white;
    public Color titleLowerTint = new Color32(58, 58, 58, 255); // #3A3A3A
    [Range(0f, 1f)] public float titleLowerAmount = 0.15f;      // the design's 15 % overlay
    [Tooltip("Where the darker lower part of a two-tone letter ends, as a fraction of the font size above the baseline (design: 8 px of 20 px).")]
    public float splitAboveBaseline = 0.4f;

    [Header("Buttons")]
    public Color button = new Color32(255, 160, 165, 255);         // #FFA0A5
    public Color buttonLower = new Color32(255, 130, 146, 255);    // #FF8292
    public Color buttonHover = new Color32(255, 196, 199, 255);        // #FFC4C7
    public Color buttonHoverLower = new Color32(255, 165, 174, 255);   // #FFA5AE
    public Color buttonPressed = new Color32(255, 130, 146, 255);
    public Color buttonPressedLower = new Color32(232, 99, 122, 255);
    public Color buttonDisabled = new Color32(190, 190, 190, 255);
    public Color buttonDisabledLower = new Color32(150, 150, 150, 255);

    public float Px(float designPx) { return designPx * scale; }
}
