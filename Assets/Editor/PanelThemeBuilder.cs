using System.IO;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

// Tools > UI > Apply panel theme: gives the training panels (menu board, how-to panel, banner, debrief) the
// look of the Figma design (Design-Page, frame 60:2). It
//  1. creates Assets/UI/UiTheme.asset if missing, and fills its fonts from TMP font assets whose names contain
//     "Thuast" (titles, buttons) and "Inter" (body) when those fields are empty,
//  2. draws the rounded panel sprite (fill, border, radius from the theme) to Assets/UI/PanelRounded.png,
//  3. restyles Game.unity, then rebuilds the level scenes from it (Tools > Training > Build level scenes).
// Run it again after changing the theme asset or adding the fonts.
public static class PanelThemeBuilder
{
    const string Folder = "Assets/UI";
    const string ThemePath = Folder + "/UiTheme.asset";
    const string SpritePath = Folder + "/PanelRounded.png";
    const string GameScene = "Assets/Scenes/Game.unity";

    [MenuItem("Tools/UI/Apply panel theme (free flight and level scenes)")]
    static void ApplyMenu()
    {
        if (!EditorUtility.DisplayDialog("Apply panel theme",
            "This restyles the menu, how-to, banner, debrief and FPV panels in Game.unity and then rebuilds " +
            "Assets/Scenes/Levels/Level1 to Level5 from it. Commit to Git first.", "Apply", "Cancel")) return;
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

        UiTheme theme = LoadOrCreateTheme();
        theme.panelSprite = MakePanelSprite(theme);
        EditorUtility.SetDirty(theme);
        AssetDatabase.SaveAssets();

        EditorSceneManager.OpenScene(GameScene, OpenSceneMode.Single);
        if (!StyleScene(theme)) return;
        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene());
        Debug.Log("Panel theme applied to Game.unity. Fonts: title " + Name(theme.titleFont) + ", body " + Name(theme.bodyFont) +
                  ". Rebuilding the level scenes...");
        TrainingLevelsBuilder.BuildScenes();
    }

    // Tools > UI > Style FPV panel: only the FPV panel (panel background, title, close X, dark HUD bands), then the
    // level scenes are rebuilt. The other panels are left as they are.
    [MenuItem("Tools/UI/Style FPV panel (free flight and level scenes)")]
    static void FpvMenu()
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        UiTheme t = LoadOrCreateTheme();
        if (t.panelSprite == null) { Debug.LogError("Run Tools > UI > Apply panel theme first (no panel sprite yet)."); return; }
        EditorSceneManager.OpenScene(GameScene, OpenSceneMode.Single);
        var menu = Find<MainMenu>();
        if (menu == null) { Debug.LogError("Game.unity needs MenuCanvas (MainMenu)."); return; }
        StyleFpv(t, menu.gameObject, t.Px(t.paddingPx), t.Px(t.titleSizePx) * 1.5f, 64f + 14f);
        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene());
        Debug.Log("FPV panel styled in Game.unity. Rebuilding the level scenes...");
        TrainingLevelsBuilder.BuildScenes();
    }

    static string Name(Object o) { return o != null ? o.name : "(not set, current font kept)"; }

    // ---------------------------------------------------------------- assets

    internal static UiTheme LoadOrCreateTheme()
    {
        if (!AssetDatabase.IsValidFolder(Folder)) AssetDatabase.CreateFolder("Assets", "UI");
        var theme = AssetDatabase.LoadAssetAtPath<UiTheme>(ThemePath);
        if (theme == null)
        {
            theme = ScriptableObject.CreateInstance<UiTheme>();
            AssetDatabase.CreateAsset(theme, ThemePath);
        }
        if (theme.titleFont == null) theme.titleFont = FindFont("thuast");
        if (theme.bodyFont == null) theme.bodyFont = FindFont("inter");
        return theme;
    }

    // First TMP font asset whose file name starts with `prefix`; one with "regular" in the name wins.
    static TMP_FontAsset FindFont(string prefix)
    {
        string best = null;
        foreach (string guid in AssetDatabase.FindAssets("t:TMP_FontAsset"))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            string file = Path.GetFileNameWithoutExtension(path).ToLowerInvariant();
            if (!file.StartsWith(prefix)) continue;
            if (best == null || file.Contains("regular")) best = path;
        }
        return best != null ? AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(best) : null;
    }

    internal static T Get<T>(GameObject go) where T : Component
    {
        T c = go.GetComponent<T>();
        return c != null ? c : go.AddComponent<T>();
    }

    // Rounded rectangle with the border and fill colours baked in, 9-sliced at the corner radius.
    static Sprite MakePanelSprite(UiTheme t)
    {
        int r = Mathf.Max(2, Mathf.RoundToInt(t.Px(t.radiusPx)));
        float b = Mathf.Max(1f, t.Px(t.borderPx));
        int size = 2 * r + 4;
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        var px = new Color[size * size];
        float half = size * 0.5f;
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                var p = new Vector2(x + 0.5f - half, y + 0.5f - half);
                float outer = RoundedBox(p, half, r);
                float inner = RoundedBox(p, half - b, Mathf.Max(0f, r - b));
                float cover = Mathf.Clamp01(0.5f - outer);
                float inside = Mathf.Clamp01(0.5f - inner);
                Color c = Color.Lerp(t.panelBorder, t.panelFill, inside);
                c.a = Mathf.Lerp(t.panelBorder.a, t.panelFill.a, inside) * cover;
                px[y * size + x] = c;
            }
        tex.SetPixels(px);
        tex.Apply();
        File.WriteAllBytes(SpritePath, tex.EncodeToPNG());
        Object.DestroyImmediate(tex);
        AssetDatabase.ImportAsset(SpritePath, ImportAssetOptions.ForceSynchronousImport);

        var imp = (TextureImporter)AssetImporter.GetAtPath(SpritePath);
        imp.textureType = TextureImporterType.Sprite;
        imp.spriteImportMode = SpriteImportMode.Single;
        imp.mipmapEnabled = false;
        imp.alphaIsTransparency = true;
        imp.textureCompression = TextureImporterCompression.Uncompressed;
        imp.filterMode = FilterMode.Bilinear;
        imp.wrapMode = TextureWrapMode.Clamp;
        imp.spritePixelsPerUnit = 100f;
        imp.spriteBorder = new Vector4(r + 1, r + 1, r + 1, r + 1);
        var settings = new TextureImporterSettings();
        imp.ReadTextureSettings(settings);
        settings.spriteMeshType = SpriteMeshType.FullRect;
        imp.SetTextureSettings(settings);
        imp.SaveAndReimport();
        return AssetDatabase.LoadAssetAtPath<Sprite>(SpritePath);
    }

    // Signed distance from p to a square rounded box centred at 0 with half size h and corner radius r.
    static float RoundedBox(Vector2 p, float h, float r)
    {
        Vector2 q = new Vector2(Mathf.Abs(p.x), Mathf.Abs(p.y)) - new Vector2(h - r, h - r);
        Vector2 qm = Vector2.Max(q, Vector2.zero);
        return qm.magnitude + Mathf.Min(Mathf.Max(q.x, q.y), 0f) - r;
    }

    // ---------------------------------------------------------------- scene

    internal static T Find<T>() where T : Object { return Object.FindFirstObjectByType<T>(FindObjectsInactive.Include); }

    static bool StyleScene(UiTheme t)
    {
        var menu = Find<MainMenu>();
        var howTo = Find<HowToPanel>();
        if (menu == null || howTo == null)
        {
            Debug.LogError("Game.unity needs MenuCanvas (MainMenu) and HowToCanvas (HowToPanel).");
            return false;
        }
        float pad = t.Px(t.paddingPx), gap = t.Px(t.gapPx), titleH = t.Px(t.titleSizePx) * 1.5f;
        float bodySize = t.Px(t.bodySizePx);

        // Menu board: everything except the debrief goes into MenuContent, so the X can hide the board while the
        // menu script keeps running. One background (Board) behind it all, so title, status and the abort button
        // keep it during a run.
        var canvas = menu.GetComponent<RectTransform>();
        RectTransform content = Child<RectTransform>(canvas, "MenuContent");
        content.SetSiblingIndex(0);
        Stretch(content, 0, 0, 0, 0);
        for (int i = canvas.childCount - 1; i >= 0; i--)
        {
            Transform ch = canvas.GetChild(i);
            if (ch == content.transform || ch.name == "DebriefPanel") continue;
            ch.SetParent(content, false);
            ch.SetSiblingIndex(0);
        }
        Image board = Child<Image>(content, "Board");
        board.transform.SetSiblingIndex(0);
        Stretch(board.rectTransform, 0, 0, 0, 0);
        Panel(board, t);
        board.raycastTarget = true;              // blocks the ray, like the old panel
        var menuPanelImg = menu.menuPanel.GetComponent<Image>();
        if (menuPanelImg != null) { menuPanelImg.sprite = null; menuPanelImg.color = new Color(1, 1, 1, 0); menuPanelImg.raycastTarget = false; }
        Closable(content.gameObject, t, null, content);

        float xRoom = 64f + 14f;                 // the close X in the top-right corner
        TMP_Text title = menu.titleText != null ? menu.titleText : Child<TextMeshProUGUI>(content, "Title");
        title.transform.SetSiblingIndex(1);
        Top(title.rectTransform, pad + xRoom, pad, titleH);
        Title(title, t);
        menu.titleText = title;

        float statusTop = pad + titleH + t.Px(4f);
        float listH = 380f;                      // five 70-unit buttons with 6-unit spacing
        Top(menu.statusText.rectTransform, pad, statusTop, canvas.rect.height - statusTop - gap - listH - pad);
        Body(menu.statusText, t, bodySize);
        menu.statusText.enableAutoSizing = true;
        menu.statusText.fontSizeMin = bodySize * 0.55f; menu.statusText.fontSizeMax = bodySize;

        var list = (RectTransform)menu.listParent;
        list.anchorMin = new Vector2(0f, 0f); list.anchorMax = new Vector2(1f, 0f); list.pivot = new Vector2(0.5f, 0f);
        list.offsetMin = new Vector2(pad, pad); list.offsetMax = new Vector2(-pad, pad + listH);
        var vlg = list.GetComponent<VerticalLayoutGroup>();
        if (vlg != null) { vlg.spacing = 6f; vlg.childAlignment = TextAnchor.UpperCenter; vlg.childForceExpandHeight = false; }
        var protoRt = (RectTransform)menu.buttonPrefab.transform;
        protoRt.sizeDelta = new Vector2(protoRt.sizeDelta.x, 70f);

        StyleButton(menu.buttonPrefab, t);
        foreach (Button b in new[] { menu.restartButton, menu.abortButton })
        {
            if (b == null) continue;
            StyleButton(b, t);
            var rt = (RectTransform)b.transform;
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0f); rt.pivot = new Vector2(0.5f, 0f);
            rt.anchoredPosition = new Vector2(0f, pad); rt.sizeDelta = new Vector2(400f, 70f);
        }

        // How-to panel: wider, and its height follows the text (FitPanelHeight).
        var howToRoot = howTo.GetComponent<RectTransform>();
        howToRoot.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, howToWidth);
        if (howTo.panel != null) Panel(howTo.panel.GetComponent<Image>(), t);
        if (howTo.titleText != null) { Top(howTo.titleText.rectTransform, pad + xRoom, pad, titleH); Title(howTo.titleText, t); }
        if (howTo.bodyText != null)
        {
            Stretch(howTo.bodyText.rectTransform, pad, pad + titleH + t.Px(4f), pad, pad);
            Body(howTo.bodyText, t, bodySize);
            Fit(howTo.gameObject, howToRoot, howTo.bodyText, 300f, 1000f, bodySize);
        }
        if (howTo.panel != null) Closable(howTo.gameObject, t, howTo, howTo.panel.GetComponent<RectTransform>());

        // Banner: height follows the text; it gets a pointer raycaster so its X can be clicked.
        if (howTo.bannerText != null)
        {
            var bannerRoot = (RectTransform)howTo.bannerText.canvas.transform;
            var bannerBg = bannerRoot.GetComponentInChildren<Image>(true);
            if (bannerBg != null) Panel(bannerBg, t);
            float inset = t.Px(t.borderPx) + 8f;
            Stretch(howTo.bannerText.rectTransform, inset + xRoom, inset * 0.5f, inset + xRoom, inset * 0.5f);
            Body(howTo.bannerText, t, bodySize);
            Fit(bannerRoot.gameObject, bannerRoot, howTo.bannerText, 110f, 280f, bodySize);
            CopyRaycaster(howTo.gameObject, bannerRoot.gameObject);
            Closable(bannerRoot.gameObject, t, null, bannerRoot);
        }

        StyleFpv(t, menu.gameObject, pad, titleH, xRoom);

        // Debrief (built at runtime; it adds its own fit and close X)
        var debrief = Find<DebriefPanel>();
        if (debrief != null) { debrief.theme = t; debrief.howTo = howTo; EditorUtility.SetDirty(debrief); }
        howTo.debrief = debrief;
        var home = Find<HomePage>();             // the guide panel picks the side away from the menu board and home page
        howTo.avoid = home != null ? new[] { canvas, (RectTransform)home.transform } : new[] { canvas };

        foreach (Object o in new Object[] { menu, howTo, title, board, howToRoot }) EditorUtility.SetDirty(o);
        return true;
    }

    const float howToWidth = 820f;

    // FPV panel: the camera picture, the HUD bands and the horizon keep their places; the background (Back) grows
    // around them by the theme padding, gets the panel sprite, a "FPV camera" title on top and a close X
    // (FpvPanelControl hides and reopens it, the same as the grip). Running it again gives the same result.
    static void StyleFpv(UiTheme t, GameObject raycasterSource, float pad, float titleH, float xRoom)
    {
        var ctl = Find<FpvPanelControl>();
        if (ctl == null || ctl.panel == null) { Debug.Log("No FPV panel (FpvPanelControl) in the scene: skipped."); return; }
        var root = (RectTransform)ctl.panel.transform;
        Transform backTr = root.Find("Back");
        Image back = backTr != null ? backTr.GetComponent<Image>() : null;
        if (back == null) { Debug.LogWarning("FPV panel has no Back image: skipped."); return; }

        // Bounds of everything except the background, in the panel's own units.
        Vector2 min = new Vector2(float.MaxValue, float.MaxValue), max = new Vector2(float.MinValue, float.MinValue);
        var corners = new Vector3[4];
        foreach (Transform ch in root)
        {
            if (ch == backTr || !(ch is RectTransform)) continue;
            ((RectTransform)ch).GetWorldCorners(corners);
            foreach (Vector3 c in corners)
            {
                Vector3 p = root.InverseTransformPoint(c);
                min = Vector2.Min(min, p); max = Vector2.Max(max, p);
            }
        }
        if (min.x > max.x) return;
        float top = pad + titleH + t.Px(4f);
        Vector2 size = new Vector2(max.x - min.x + 2f * pad, max.y - min.y + pad + top);
        Vector2 centre = new Vector2((min.x + max.x) * 0.5f, (min.y - pad + max.y + top) * 0.5f);

        Undo.RecordObject(root, "FPV theme");
        var brt = back.rectTransform;
        brt.anchorMin = brt.anchorMax = brt.pivot = new Vector2(0.5f, 0.5f);
        brt.sizeDelta = size;
        brt.anchoredPosition = centre - root.rect.center;
        Panel(back, t);
        back.raycastTarget = true;

        TextMeshProUGUI title = Child<TextMeshProUGUI>(brt, "Title");
        Top(title.rectTransform, pad + xRoom, pad, titleH);
        Title(title, t);
        title.text = "FPV camera";

        // HUD: dark bands like the panel fill, theme fonts; the banner ("NO LINK") in the button red.
        foreach (string band in new[] { "TopBand", "BottomBand" })
        {
            Transform b = root.Find(band);
            Image bi = b != null ? b.GetComponent<Image>() : null;
            if (bi == null) continue;
            bi.sprite = null; bi.color = new Color(0f, 0f, 0f, 0.45f);
            EditorUtility.SetDirty(bi);
        }
        // Horizon instrument: blue sky over brown ground (both were the same cyan placeholder).
        Transform horizon = root.Find("Horizon");
        if (horizon != null)
            foreach (Image hi in horizon.GetComponentsInChildren<Image>(true))
            {
                if (hi.name == "Sky") hi.color = new Color32(74, 144, 200, 230);
                else if (hi.name == "Ground") hi.color = new Color32(138, 90, 51, 230);
                else continue;
                EditorUtility.SetDirty(hi);
            }
        var hud = ctl.panel.GetComponent<FpvHud>();
        if (hud != null)
        {
            foreach (TMP_Text tx in new[] { hud.modeText, hud.armText, hud.batteryText, hud.bottomText })
            {
                if (tx == null) continue;
                if (t.bodyFont != null) tx.font = t.bodyFont;
                tx.fontStyle = FontStyles.Bold;
                EditorUtility.SetDirty(tx);
            }
            if (hud.banner != null)
            {
                if (t.titleFont != null) hud.banner.font = t.titleFont;
                hud.banner.fontStyle = FontStyles.UpperCase;
                hud.banner.color = t.button;
                EditorUtility.SetDirty(hud.banner);
            }
        }

        CopyRaycaster(raycasterSource, ctl.panel);   // so the X can be clicked with the controller ray
        Closable(ctl.gameObject, t, ctl, brt);
        EditorUtility.SetDirty(root); EditorUtility.SetDirty(back); EditorUtility.SetDirty(title);
    }

    internal static void Fit(GameObject host, RectTransform panel, TMP_Text text, float min, float max, float size)
    {
        var f = Get<FitPanelHeight>(host);
        f.panel = panel; f.text = text; f.minHeight = min; f.maxHeight = max; f.fontSize = size; f.minFontSize = size * 0.6f;
        EditorUtility.SetDirty(f);
    }

    internal static void Closable(GameObject host, UiTheme t, MonoBehaviour owner, RectTransform corner)
    {
        var c = Get<ClosablePanel>(host);
        c.theme = t; c.owner = owner; c.corner = corner;
        EditorUtility.SetDirty(c);
    }

    // The banner canvas had no raycaster; give it the same XR pointer raycaster as the how-to canvas.
    internal static void CopyRaycaster(GameObject from, GameObject to)
    {
        foreach (Component c in from.GetComponents<Component>())
        {
            if (c == null || !c.GetType().Name.Contains("GraphicRaycaster")) continue;
            if (to.GetComponent(c.GetType()) != null) return;
            UnityEditorInternal.ComponentUtility.CopyComponent(c);
            UnityEditorInternal.ComponentUtility.PasteComponentAsNew(to);
            return;
        }
    }

    internal static T Child<T>(RectTransform parent, string name) where T : Component
    {
        Transform tr = parent.Find(name);
        if (tr == null)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.layer = parent.gameObject.layer;
            go.transform.SetParent(parent, false);
            tr = go.transform;
        }
        T c = tr.GetComponent<T>();
        return c != null ? c : tr.gameObject.AddComponent<T>();
    }

    internal static void Stretch(RectTransform rt, float left, float top, float right, float bottom)
    {
        rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.pivot = new Vector2(0.5f, 0.5f);
        rt.offsetMin = new Vector2(left, bottom); rt.offsetMax = new Vector2(-right, -top);
    }

    internal static void Top(RectTransform rt, float side, float top, float height)
    {
        rt.anchorMin = new Vector2(0f, 1f); rt.anchorMax = new Vector2(1f, 1f); rt.pivot = new Vector2(0.5f, 1f);
        rt.offsetMin = new Vector2(side, -(top + height)); rt.offsetMax = new Vector2(-side, -top);
    }

    internal static void Panel(Image img, UiTheme t)
    {
        if (img == null) return;
        Undo.RecordObject(img, "Panel theme");
        img.sprite = t.panelSprite;
        img.type = Image.Type.Sliced;
        img.pixelsPerUnitMultiplier = 1f;
        img.color = Color.white;                 // the colours are baked into the sprite
        EditorUtility.SetDirty(img);
    }

    internal static void Title(TMP_Text tx, UiTheme t)
    {
        if (t.titleFont != null) tx.font = t.titleFont;
        tx.fontStyle = FontStyles.UpperCase;
        tx.fontSize = t.Px(t.titleSizePx);
        tx.enableAutoSizing = true; tx.fontSizeMin = tx.fontSize * 0.5f; tx.fontSizeMax = tx.fontSize;
        tx.textWrappingMode = TextWrappingModes.NoWrap;
        tx.alignment = TextAlignmentOptions.Center;
        tx.color = t.text;
        tx.raycastTarget = false;
        var two = Get<TwoToneText>(tx.gameObject);
        two.lowerTint = t.titleLowerTint; two.lowerAmount = t.titleLowerAmount; two.split = t.splitAboveBaseline;
        EditorUtility.SetDirty(tx); EditorUtility.SetDirty(two);
    }

    internal static void Body(TMP_Text tx, UiTheme t, float size)
    {
        if (t.bodyFont != null) tx.font = t.bodyFont;
        tx.fontStyle = FontStyles.Normal;
        tx.fontSize = size;
        tx.alignment = TextAlignmentOptions.Center;
        tx.textWrappingMode = TextWrappingModes.Normal;
        tx.color = t.text;
        EditorUtility.SetDirty(tx);
    }

    internal static void StyleButton(Button b, UiTheme t)
    {
        var img = b.GetComponent<Image>();
        if (img != null) { img.sprite = null; img.color = new Color(1, 1, 1, 0); img.raycastTarget = true; EditorUtility.SetDirty(img); }
        b.transition = Selectable.Transition.None;
        TMP_Text label = b.GetComponentInChildren<TMP_Text>(true);
        var tb = Get<ThemedButton>(b.gameObject);
        tb.theme = t;
        tb.label = label;
        if (label != null)
        {
            if (t.titleFont != null) label.font = t.titleFont;
            label.fontStyle = FontStyles.UpperCase;
            label.fontSize = t.Px(t.buttonSizePx);
            label.enableAutoSizing = true; label.fontSizeMin = label.fontSize * 0.75f; label.fontSizeMax = label.fontSize;
            label.lineSpacing = -20f;              // long labels (a locked level says why) wrap to two tight lines
            label.textWrappingMode = TextWrappingModes.Normal;
            label.alignment = TextAlignmentOptions.Center;
            label.color = t.button;
            label.raycastTarget = false;
            var two = Get<TwoToneText>(label.gameObject);
            two.lowerTint = t.buttonLower; two.lowerAmount = 1f; two.split = t.splitAboveBaseline;
            tb.twoTone = two;
            EditorUtility.SetDirty(label); EditorUtility.SetDirty(two);
        }
        EditorUtility.SetDirty(b); EditorUtility.SetDirty(tb);
    }
}
