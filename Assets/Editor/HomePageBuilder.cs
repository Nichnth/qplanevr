using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using P = PanelThemeBuilder;

// Tools > UI > Build home page: (re)creates the home page (HomePage) in Game.unity, in the same place as the menu
// board, styled with the panel theme, then rebuilds the level scenes from Game.unity.
// Main page: the QPLANEVR logo (Assets/UI/Logo/QPlaneVR_Logo.png, not a font), a short text and four buttons.
// Run Tools > UI > Apply panel theme first (it makes the panel sprite and finds the fonts).
public static class HomePageBuilder
{
    const string GameScene = "Assets/Scenes/Game.unity";
    const string LogoPath = "Assets/UI/Logo/QPlaneVR_Logo.png";
    const string IconPath = "Assets/UI/Logo/QPlaneVR_Icon.png";

    const float Width = 1800f, Height = 1000f;
    const float LogoMaxW = 1300f, TextW = 1300f, MainListW = 900f, LevelListW = 1100f;   // centred columns on the wide panel
    static float Side(float w) { return (Width - w) * 0.5f; }
    const string Tagline = "The sky is clear, the pad is yours and the quadplane is itching to fly. " +
                           "Hover it, fly it, land it. Then do it again, smoother.";

    [MenuItem("Tools/UI/Build home page")]
    static void BuildMenu()
    {
        if (!EditorUtility.DisplayDialog("Build home page",
            "This (re)creates HomeCanvas in Game.unity and then rebuilds Assets/Scenes/Levels/Level1 to Level5 from it. " +
            "Commit to Git first.", "Build", "Cancel")) return;
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

        UiTheme t = P.LoadOrCreateTheme();
        if (t.panelSprite == null) { Debug.LogError("Run Tools > UI > Apply panel theme first (no panel sprite yet)."); return; }
        Sprite logo = ImportSprite(LogoPath);
        ImportSprite(IconPath);
        if (logo == null) { Debug.LogError("Missing " + LogoPath); return; }

        EditorSceneManager.OpenScene(GameScene, OpenSceneMode.Single);
        if (!Build(t, logo)) return;
        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene());
        Debug.Log("Home page built in Game.unity. Rebuilding the level scenes...");
        TrainingLevelsBuilder.BuildScenes();
    }

    static Sprite ImportSprite(string path)
    {
        var imp = AssetImporter.GetAtPath(path) as TextureImporter;
        if (imp == null) return null;
        if (imp.textureType != TextureImporterType.Sprite || !imp.mipmapEnabled)
        {
            imp.textureType = TextureImporterType.Sprite;
            imp.spriteImportMode = SpriteImportMode.Single;
            imp.mipmapEnabled = true;                    // seen small and at an angle in VR: mipmaps keep the edges clean
            imp.alphaIsTransparency = true;
            imp.textureCompression = TextureImporterCompression.Uncompressed;
            imp.filterMode = FilterMode.Trilinear;
            imp.wrapMode = TextureWrapMode.Clamp;
            imp.SaveAndReimport();
        }
        return AssetDatabase.LoadAssetAtPath<Sprite>(path);
    }

    static bool Build(UiTheme t, Sprite logo)
    {
        var menu = P.Find<MainMenu>();
        var session = P.Find<LevelSession>();
        var runner = P.Find<ScenarioRunner>();
        var howTo = P.Find<HowToPanel>();
        if (menu == null || runner == null)
        {
            Debug.LogError("Game.unity needs MenuCanvas (MainMenu) and Training (ScenarioRunner).");
            return false;
        }
        var old = P.Find<HomePage>();
        Sprite[] oldPictures = OldPictures(old);   // pictures set in the Inspector on text-only slides
        if (old != null) Object.DestroyImmediate(old.gameObject);

        // Canvas: same place, scale and raycaster as the menu board.
        GameObject menuGo = menu.gameObject;
        var go = new GameObject("HomeCanvas", typeof(RectTransform));
        go.layer = menuGo.layer;
        go.transform.SetParent(menuGo.transform.parent, false);
        go.transform.SetSiblingIndex(menuGo.transform.GetSiblingIndex() + 1);
        go.transform.localPosition = menuGo.transform.localPosition;
        go.transform.localRotation = menuGo.transform.localRotation;
        go.transform.localScale = menuGo.transform.localScale;
        var canvas = go.AddComponent<Canvas>();
        var menuCanvas = menuGo.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.WorldSpace;
        canvas.worldCamera = menuCanvas.worldCamera;
        canvas.sortingOrder = menuCanvas.sortingOrder;
        var scaler = go.AddComponent<CanvasScaler>();
        var menuScaler = menuGo.GetComponent<CanvasScaler>();
        if (menuScaler != null) { scaler.dynamicPixelsPerUnit = menuScaler.dynamicPixelsPerUnit; scaler.referencePixelsPerUnit = menuScaler.referencePixelsPerUnit; }
        P.CopyRaycaster(menuGo, go);
        var root = go.GetComponent<RectTransform>();
        root.sizeDelta = new Vector2(Width, Height);
        PlaceInFront(go.transform, menuGo.transform);

        Image board = P.Child<Image>(root, "Board");
        P.Stretch(board.rectTransform, 0, 0, 0, 0);
        P.Panel(board, t);
        board.raycastTarget = true;

        float pad = t.Px(t.paddingPx), gap = t.Px(t.gapPx), titleH = t.Px(t.titleSizePx) * 1.5f;
        float body = t.Px(t.bodySizePx);
        var hp = go.AddComponent<HomePage>();
        hp.session = session; hp.runner = runner; hp.menuBoard = menuGo;

        // Main page: logo, text, four buttons.
        RectTransform main = Page(root, "MainPage");
        var logoImg = P.Child<Image>(main, "Logo");
        logoImg.sprite = logo;
        logoImg.preserveAspect = true;
        logoImg.raycastTarget = false;
        float logoW = Mathf.Min(Width - 2f * pad, LogoMaxW);
        float logoH = logoW * logo.rect.height / logo.rect.width;
        P.Top(logoImg.rectTransform, Side(logoW), pad, logoH);

        var tag = P.Child<TextMeshProUGUI>(main, "Tagline");
        P.Body(tag, t, body);
        tag.text = Tagline;
        tag.raycastTarget = false;
        float tagTop = pad + logoH + gap * 0.5f, tagH = 130f;
        P.Top(tag.rectTransform, Side(TextW), tagTop, tagH);

        RectTransform list = List(main, "Buttons", Side(MainListW), tagTop + tagH + gap, 4 * 92f);
        hp.freeFlightButton = MakeButton(list, "Free flight mode", t, 80f, 1.3f);
        hp.levelModeButton = MakeButton(list, "Level mode", t, 80f, 1.3f);
        hp.guideButton = MakeButton(list, "Starting guide", t, 80f, 1.3f);
        hp.exitButton = MakeButton(list, "Exit game", t, 80f, 1.3f);
        hp.mainPage = main.gameObject;

        // Level mode page: title, the five levels (made from the template at runtime), Back.
        RectTransform levels = Page(root, "LevelsPage");
        PageTitle(levels, "Level mode", t, pad, titleH);
        RectTransform levelList = List(levels, "Levels", Side(LevelListW), pad + titleH + gap, 5 * 92f);
        hp.levelList = levelList;
        hp.levelButtonTemplate = MakeButton(levelList, "Level", t, 80f, 1.1f);
        hp.levelButtonTemplate.gameObject.SetActive(false);
        hp.levelsBackButton = BottomButton(levels, "Back", t, pad);
        hp.levelsPage = levels.gameObject;

        // Starting guide page (Figma starting-guide-1 to 8): see BuildGuide.
        RectTransform guide = Page(root, "GuidePage");
        BuildGuide(guide, t, hp, oldPictures);
        hp.guidePage = guide.gameObject;
        levels.gameObject.SetActive(false);
        guide.gameObject.SetActive(false);

        menu.home = hp;
        if (howTo != null) howTo.avoid = new[] { menu.GetComponent<RectTransform>(), root };
        foreach (Object o in new Object[] { hp, menu, howTo }) if (o != null) EditorUtility.SetDirty(o);
        return true;
    }

    // Straight ahead of the pilot station (PilotStationRecenter turns the view to its forward at start), at the menu
    // board's distance and height, facing the player. The menu board keeps its place to the side: when a mode or level
    // is chosen the home page closes and the board shows there.
    static void PlaceInFront(Transform home, Transform menu)
    {
        var station = P.Find<PilotStationRecenter>();
        if (station == null) { Debug.LogWarning("No PilotStationRecenter: the home page stays where the menu board is."); return; }
        Vector3 s = station.transform.position;
        Vector3 fwd = station.transform.forward; fwd.y = 0f;
        if (fwd.sqrMagnitude < 1e-4f) fwd = Vector3.forward;
        fwd.Normalize();
        Vector3 toMenu = menu.position - s; toMenu.y = 0f;
        float halfW = Width * 0.5f * home.lossyScale.x;
        float dist = Mathf.Max(toMenu.magnitude, halfW / Mathf.Tan(30f * Mathf.Deg2Rad));   // fits in about 60 degrees
        home.position = new Vector3(s.x, menu.position.y, s.z) + fwd * dist;
        home.rotation = Quaternion.LookRotation(fwd, Vector3.up);      // canvas front faces the player
    }

    // ---- Starting guide (Figma Design-Page, frames starting-guide-1 to 8, 647 x 403 px) ----
    // The frame is scaled to the panel height (G canvas units per design px) and centred across its width.
    // Positions below are the design's px, measured from the frame's top-left corner.
    const string GuideArt = "Assets/UI/Guide/";
    const float FrameW = 647f, FrameH = 403f;
    static readonly Color Red = new Color32(237, 82, 90, 255);          // #ED525A
    static readonly Color Clear = new Color(0f, 0f, 0f, 0f);

    static Sprite[] OldPictures(HomePage old)
    {
        if (old == null || old.guide == null || old.guide.slides == null) return null;
        var s = new Sprite[old.guide.slides.Length];
        for (int i = 0; i < s.Length; i++) s[i] = old.guide.slides[i] != null ? old.guide.slides[i].image : null;
        return s;
    }

    static void BuildGuide(RectTransform page, UiTheme t, HomePage hp, Sprite[] oldPictures)
    {
        float g = Height / FrameH, ox = (Width - FrameW * g) * 0.5f;
        var sg = page.gameObject.AddComponent<StartingGuide>();
        sg.slides = StartingGuide.DefaultSlides(ImportSprite(GuideArt + "Radio_Both.png"), ImportSprite(GuideArt + "Radio_Left.png"),
            ImportSprite(GuideArt + "Radio_Right.png"), ImportSprite(GuideArt + "Radio_Arm.png"), ImportSprite(GuideArt + "Radio_Switches.png"));
        if (oldPictures != null)
            for (int i = 0; i < oldPictures.Length && i < sg.slides.Length; i++)
                if (oldPictures[i] != null && sg.slides[i].figure == StartingGuide.Figure.None) sg.slides[i].image = oldPictures[i];

        // Title "STARTING GUIDE" (Thuast 20, two-tone like the other panel titles)
        var title = P.Child<TextMeshProUGUI>(page, "Title");
        At(title.rectTransform, 212f, 28f, 223f, 34f, g, ox);
        P.Title(title, t);
        title.text = "Starting guide";
        title.fontSize = title.fontSizeMax = 20f * g;

        // Left column: progress row, instruction, tasks (stacked, 16 px apart)
        var left = P.Child<RectTransform>(page, "Left");
        At(left, 45.5f, 86f, 300f, 260f, g, ox);
        var vl = P.Get<VerticalLayoutGroup>(left.gameObject);
        vl.spacing = 16f * g; vl.childAlignment = TextAnchor.UpperLeft;
        vl.childControlWidth = true; vl.childControlHeight = true;
        vl.childForceExpandWidth = true; vl.childForceExpandHeight = false;

        var row = P.Child<RectTransform>(left, "Progress");
        P.Get<LayoutElement>(row.gameObject).preferredHeight = 24f * g;
        var counter = P.Child<TextMeshProUGUI>(row, "Counter");
        At(counter.rectTransform, 0f, 0f, 62f, 24f, g, 0f);
        Text(counter, t, 20f * g, FontStyles.Bold | FontStyles.Italic, TextAlignmentOptions.MidlineLeft, Color.white);
        counter.text = "1 / 15";
        var barRt = Box(row, "Bar", 70f, 5.8f, 214f, 12.361f, g, 0f, Red, 0.773f, null);
        var fill = P.Child<Image>(barRt, "Fill");
        fill.color = Red; fill.raycastTarget = false;
        fill.rectTransform.anchorMin = Vector2.zero; fill.rectTransform.anchorMax = new Vector2(0.07f, 1f);
        fill.rectTransform.offsetMin = fill.rectTransform.offsetMax = Vector2.zero;
        fill.rectTransform.SetAsFirstSibling();

        var instr = P.Child<TextMeshProUGUI>(left, "Instruction");
        Text(instr, t, 12f * g, FontStyles.Normal, TextAlignmentOptions.TopLeft, Color.white);
        var tasks = P.Child<TextMeshProUGUI>(left, "Tasks");
        Text(tasks, t, 12f * g, FontStyles.Normal, TextAlignmentOptions.TopLeft, Color.white);
        tasks.margin = new Vector4(0f, 0f, 26f * g, 0f);        // the design's task list is 274 px wide
        var note = P.Child<TextMeshProUGUI>(left, "Note");
        Text(note, t, 12f * g, FontStyles.Bold | FontStyles.Italic, TextAlignmentOptions.TopLeft, Red);

        sg.counter = counter; sg.progressFill = fill.rectTransform;
        sg.instruction = instr; sg.tasks = tasks; sg.note = note;

        // Right: radio drawing with the four live bars (slides 1-6 and 8)
        var bars = P.Child<RectTransform>(page, "BarsFigure");
        At(bars, 361.5f, 86f, 240f, 240f, g, ox);
        var radio = P.Child<Image>(bars, "Radio");
        At(radio.rectTransform, 42.49f, 43.51f, 154.516f, 149.236f, g, 0f);
        radio.preserveAspect = true; radio.raycastTarget = false;
        sg.radioImage = radio;
        sg.aileron = MakeBar(bars, t, "Aileron", 35.54f, 0f, 168.423f, 12.361f, false, 35.54f, 14.7f, 168.423f, 11.2f, 0f, g);
        sg.rudder = MakeBar(bars, t, "Rudder", 35.54f, 227.14f, 168.423f, 12.361f, false, 35.54f, 212.5f, 168.423f, 11.2f, 0f, g);
        sg.pitch = MakeBar(bars, t, "Pitch", 0f, 35.54f, 12.361f, 168.423f, true, 23.1f, 120.4f, 60f, 11.2f, -90f, g);
        sg.throttle = MakeBar(bars, t, "Throttle", 227.14f, 35.54f, 12.361f, 168.423f, true, 217f, 120.25f, 60f, 11.2f, -90f, g);
        sg.barsFigure = bars.gameObject;

        // Right: radio with the mode switches and the SD x SB table (slide 7)
        var modes = P.Child<RectTransform>(page, "ModesFigure");
        At(modes, 361.5f, 86f, 240f, 240f, g, ox);
        var modeLabel = P.Child<TextMeshProUGUI>(modes, "Mode");
        At(modeLabel.rectTransform, 78.1f, 5f, 150f, 15f, g, 0f);
        Text(modeLabel, t, 10.988f * g, FontStyles.Bold | FontStyles.Italic, TextAlignmentOptions.MidlineLeft, Color.white);
        modeLabel.textWrappingMode = TextWrappingModes.NoWrap;
        var mRadio = P.Child<Image>(modes, "Radio");
        At(mRadio.rectTransform, 44.2f, 25f, 151.055f, 145.893f, g, 0f);
        mRadio.preserveAspect = true; mRadio.raycastTarget = false;
        Label(modes, t, "SB", "SB", 80.5f, 44f, 20f, 13f, 10.988f, g);
        Label(modes, t, "SD", "SD", 167.5f, 50f, 20f, 13f, 10.988f, g);
        float[] colX = { 43.5f, 85.35f, 141.42f }, colW = { 41.848f, 56.076f, 56.076f };
        float[] rowY = { 180f, 193.39f, 206.78f, 220.17f };
        string[,] cell = { { "", "SD up", "SD down" }, { "SB up", "QLOITER", "QLAND" }, { "SB mid", "QHOVER", "QRTL" }, { "SB down", "FBWA", "QSTABILIZE" } };
        sg.modeCells = new Image[6];
        for (int r = 0; r < 4; r++)
            for (int c = 0; c < 3; c++)
            {
                var box = Box(modes, "Cell" + r + c, colX[c], rowY[r], colW[c], 13.391f, g, 0f, Color.white, 0.837f, null);
                var hi = P.Child<Image>(box, "Lit");
                hi.color = Clear; hi.raycastTarget = false;
                hi.rectTransform.anchorMin = Vector2.zero; hi.rectTransform.anchorMax = Vector2.one;
                hi.rectTransform.offsetMin = hi.rectTransform.offsetMax = Vector2.zero;
                hi.rectTransform.SetAsFirstSibling();
                var tx = P.Child<TextMeshProUGUI>(box, "Text");
                tx.rectTransform.anchorMin = Vector2.zero; tx.rectTransform.anchorMax = Vector2.one;
                tx.rectTransform.offsetMin = tx.rectTransform.offsetMax = Vector2.zero;
                Text(tx, t, 8.37f * g, FontStyles.Normal, TextAlignmentOptions.Center, Color.white);
                tx.textWrappingMode = TextWrappingModes.NoWrap;
                tx.text = cell[r, c];
                if (r > 0 && c > 0) sg.modeCells[(c - 1) * 3 + (r - 1)] = hi;   // (SD ? 3 : 0) + SB
            }
        sg.modesRadio = mRadio;
        sg.modesFigure = modes.gameObject;
        modes.gameObject.SetActive(false);

        // Picture slot for text-only slides (Part 2), where the figure would be
        var pic = P.Child<Image>(page, "Picture");
        At(pic.rectTransform, 361.5f, 86f, 240f, 240f, g, ox);
        pic.preserveAspect = true; pic.raycastTarget = false;
        pic.gameObject.SetActive(false);
        sg.picture = pic;

        // Bottom row: PREVIOUS (A), NEXT (B), FINISH GUIDE (X)
        float size = 10f * g / t.Px(t.buttonSizePx);
        sg.prevButton = GuideButton(page, "Previous (A)", t, 84f, 96f, g, ox, size);
        sg.nextButton = GuideButton(page, "Next (B)", t, 270f, 96f, g, ox, size);
        sg.finishButton = GuideButton(page, "Finish guide (X)", t, 456f, 107f, g, ox, size);

        hp.guide = sg;
        EditorUtility.SetDirty(sg);
    }

    // Top-left placement in design px: x, y from the parent's top-left corner (plus ox canvas units), w x h.
    static void At(RectTransform rt, float x, float y, float w, float h, float g, float ox)
    {
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0f, 1f);
        rt.anchoredPosition = new Vector2(ox + x * g, -y * g);
        rt.sizeDelta = new Vector2(w * g, h * g);
    }

    static void Text(TMP_Text tx, UiTheme t, float size, FontStyles style, TextAlignmentOptions align, Color c)
    {
        P.Body(tx, t, size);
        tx.fontStyle = style;
        tx.alignment = align;
        tx.color = c;
        tx.enableAutoSizing = false;
        tx.richText = true;
        tx.raycastTarget = false;
    }

    // An outlined rectangle (the design's thin borders): four line images; returns the box.
    static RectTransform Box(RectTransform parent, string name, float x, float y, float w, float h, float g, float ox,
                             Color c, float thickPx, System.Collections.Generic.List<Graphic> parts)
    {
        var box = P.Child<RectTransform>(parent, name);
        At(box, x, y, w, h, g, ox);
        float k = Mathf.Max(1.5f, thickPx * g);
        Line(box, "Top", new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, -k), Vector2.zero, c, parts);
        Line(box, "Bottom", new Vector2(0, 0), new Vector2(1, 0), Vector2.zero, new Vector2(0, k), c, parts);
        Line(box, "Left", new Vector2(0, 0), new Vector2(0, 1), Vector2.zero, new Vector2(k, 0), c, parts);
        Line(box, "Right", new Vector2(1, 0), new Vector2(1, 1), new Vector2(-k, 0), Vector2.zero, c, parts);
        return box;
    }

    static void Line(RectTransform box, string name, Vector2 aMin, Vector2 aMax, Vector2 oMin, Vector2 oMax, Color c,
                     System.Collections.Generic.List<Graphic> parts)
    {
        var img = P.Child<Image>(box, name);
        img.color = c; img.raycastTarget = false;
        var rt = img.rectTransform;
        rt.anchorMin = aMin; rt.anchorMax = aMax; rt.pivot = new Vector2(0.5f, 0.5f);
        rt.offsetMin = oMin; rt.offsetMax = oMax;
        if (parts != null) parts.Add(img);
    }

    // A live bar: white outline + fill (from the left, or from the bottom when vertical), a label, and a red target mark.
    static StartingGuide.Bar MakeBar(RectTransform fig, UiTheme t, string name, float x, float y, float w, float h, bool vertical,
                                     float lx, float ly, float lw, float lh, float rot, float g)
    {
        var parts = new System.Collections.Generic.List<Graphic>();
        var frame = Box(fig, name + "Bar", x, y, w, h, g, 0f, Color.white, 0.773f, parts);
        var fill = P.Child<Image>(frame, "Fill");
        fill.color = Color.white; fill.raycastTarget = false;
        fill.rectTransform.anchorMin = Vector2.zero;
        fill.rectTransform.anchorMax = vertical ? new Vector2(1f, 0.5f) : new Vector2(0.5f, 1f);
        fill.rectTransform.offsetMin = fill.rectTransform.offsetMax = Vector2.zero;
        fill.rectTransform.SetAsFirstSibling();
        parts.Add(fill);

        var mark = P.Child<Image>(frame, "Target");
        mark.color = Red; mark.raycastTarget = false;
        var m = mark.rectTransform;
        m.pivot = new Vector2(0.5f, 0.5f);
        if (vertical) { m.anchorMin = new Vector2(0f, 0.5f); m.anchorMax = new Vector2(1f, 0.5f); m.offsetMin = new Vector2(-2f * g, -1.5f * g); m.offsetMax = new Vector2(2f * g, 1.5f * g); }
        else { m.anchorMin = new Vector2(0.5f, 0f); m.anchorMax = new Vector2(0.5f, 1f); m.offsetMin = new Vector2(-1.5f * g, -2f * g); m.offsetMax = new Vector2(1.5f * g, 2f * g); }
        mark.gameObject.SetActive(false);

        TMP_Text label;
        if (rot == 0f) label = Label(fig, t, name + "Label", name, lx, ly, lw, lh, 9.271f, g);
        else
        {
            // rotated label: centred on (lx, ly), reading top to bottom
            label = Label(fig, t, name + "Label", name, 0f, 0f, lw, lh, 9.271f, g);
            var rt = label.rectTransform;
            rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f); rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = new Vector2(lx * g, -ly * g);
            rt.localRotation = Quaternion.Euler(0f, 0f, rot);
        }
        parts.Add(label);
        return new StartingGuide.Bar { fill = fill.rectTransform, parts = parts.ToArray(), vertical = vertical, target = m };
    }

    static TMP_Text Label(RectTransform parent, UiTheme t, string name, string text, float x, float y, float w, float h, float sizePx, float g)
    {
        var tx = P.Child<TextMeshProUGUI>(parent, name);
        At(tx.rectTransform, x, y, w, h, g, 0f);
        Text(tx, t, sizePx * g, FontStyles.Normal, TextAlignmentOptions.Center, Color.white);
        tx.textWrappingMode = TextWrappingModes.NoWrap;
        tx.text = text;
        return tx;
    }

    static Button GuideButton(RectTransform page, string label, UiTheme t, float x, float w, float g, float ox, float sizeScale)
    {
        Button b = MakeButton(page, label, t, 17f * g, sizeScale);
        At((RectTransform)b.transform, x, 358f, w, 17.094f, g, ox);
        var tx = b.GetComponentInChildren<TMP_Text>(true);
        if (tx != null) tx.textWrappingMode = TextWrappingModes.NoWrap;
        return b;
    }

    static RectTransform Page(RectTransform root, string name)
    {
        var rt = P.Child<RectTransform>(root, name);
        P.Stretch(rt, 0, 0, 0, 0);
        return rt;
    }

    static void PageTitle(RectTransform page, string text, UiTheme t, float pad, float titleH)
    {
        var title = P.Child<TextMeshProUGUI>(page, "Title");
        P.Top(title.rectTransform, pad, pad, titleH);
        P.Title(title, t);
        title.text = text;
    }

    static RectTransform List(RectTransform page, string name, float pad, float top, float height)
    {
        var rt = P.Child<RectTransform>(page, name);
        P.Top(rt, pad, top, height);
        var v = P.Get<VerticalLayoutGroup>(rt.gameObject);
        v.spacing = 12f; v.childAlignment = TextAnchor.UpperCenter;
        v.childControlWidth = true; v.childControlHeight = false;
        v.childForceExpandWidth = true; v.childForceExpandHeight = false;
        return rt;
    }

    static Button MakeButton(RectTransform parent, string label, UiTheme t, float height, float sizeScale)
    {
        var go = new GameObject(label.Replace(" ", "") + "Button", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button));
        go.layer = parent.gameObject.layer;
        var rt = go.GetComponent<RectTransform>();
        rt.SetParent(parent, false);
        rt.sizeDelta = new Vector2(0f, height);
        var tg = new GameObject("Text (TMP)", typeof(RectTransform));
        tg.layer = go.layer;
        var trt = tg.GetComponent<RectTransform>();
        trt.SetParent(rt, false);
        P.Stretch(trt, 0, 0, 0, 0);
        var tx = tg.AddComponent<TextMeshProUGUI>();
        tx.text = label;
        var b = go.GetComponent<Button>();
        P.StyleButton(b, t);
        tx.fontSize = t.Px(t.buttonSizePx) * sizeScale;
        tx.fontSizeMax = tx.fontSize; tx.fontSizeMin = tx.fontSize * 0.6f;
        return b;
    }

    // A bottom button: side 0 = measured from the bottom left corner, 1 = from the bottom right corner.
    static Button CornerButton(RectTransform page, string label, UiTheme t, float inset, float width, float height, float side)
    {
        Button b = MakeButton(page, label, t, height, 1.0f);
        var rt = (RectTransform)b.transform;
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(side, 0f);
        rt.anchoredPosition = new Vector2(side == 0f ? inset : -inset, inset);
        rt.sizeDelta = new Vector2(width, height);
        return b;
    }

    static Button BottomButton(RectTransform page, string label, UiTheme t, float pad)
    {
        Button b = MakeButton(page, label, t, 80f, 1.1f);
        var rt = (RectTransform)b.transform;
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0f); rt.pivot = new Vector2(0.5f, 0f);
        rt.anchoredPosition = new Vector2(0f, pad); rt.sizeDelta = new Vector2(400f, 80f);
        return b;
    }
}
