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

    const float Width = 900f, Height = 1000f;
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
        HomePage.GuideSlide[] oldSlides = old != null ? old.guideSlides : null;   // keep the images set in the Inspector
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

        Image board = P.Child<Image>(root, "Board");
        P.Stretch(board.rectTransform, 0, 0, 0, 0);
        P.Panel(board, t);
        board.raycastTarget = true;

        float pad = t.Px(t.paddingPx), gap = t.Px(t.gapPx), titleH = t.Px(t.titleSizePx) * 1.5f;
        float body = t.Px(t.bodySizePx);
        var hp = go.AddComponent<HomePage>();
        hp.session = session; hp.runner = runner; hp.menuBoard = menuGo;
        // Slide text comes from HomePage.DefaultSlides(); images carry over from the old page, slide by slide.
        if (oldSlides != null)
            for (int i = 0; i < oldSlides.Length && i < hp.guideSlides.Length; i++)
                if (oldSlides[i] != null && oldSlides[i].image != null) hp.guideSlides[i].image = oldSlides[i].image;

        // Main page: logo, text, four buttons.
        RectTransform main = Page(root, "MainPage");
        var logoImg = P.Child<Image>(main, "Logo");
        logoImg.sprite = logo;
        logoImg.preserveAspect = true;
        logoImg.raycastTarget = false;
        float logoW = Width - 2f * pad;
        float logoH = logoW * logo.rect.height / logo.rect.width;
        P.Top(logoImg.rectTransform, pad, pad, logoH);

        var tag = P.Child<TextMeshProUGUI>(main, "Tagline");
        P.Body(tag, t, body);
        tag.text = Tagline;
        tag.raycastTarget = false;
        float tagTop = pad + logoH + gap * 0.5f, tagH = 160f;
        P.Top(tag.rectTransform, pad, tagTop, tagH);

        RectTransform list = List(main, "Buttons", pad, tagTop + tagH + gap, 4 * 92f);
        hp.freeFlightButton = MakeButton(list, "Free flight mode", t, 80f, 1.3f);
        hp.levelModeButton = MakeButton(list, "Level mode", t, 80f, 1.3f);
        hp.guideButton = MakeButton(list, "Starting guide", t, 80f, 1.3f);
        hp.exitButton = MakeButton(list, "Exit game", t, 80f, 1.3f);
        hp.mainPage = main.gameObject;

        // Level mode page: title, the five levels (made from the template at runtime), Back.
        RectTransform levels = Page(root, "LevelsPage");
        PageTitle(levels, "Level mode", t, pad, titleH);
        RectTransform levelList = List(levels, "Levels", pad, pad + titleH + gap, 5 * 92f);
        hp.levelList = levelList;
        hp.levelButtonTemplate = MakeButton(levelList, "Level", t, 80f, 1.1f);
        hp.levelButtonTemplate.gameObject.SetActive(false);
        hp.levelsBackButton = BottomButton(levels, "Back", t, pad);
        hp.levelsPage = levels.gameObject;

        // Starting guide page: title, slide heading ("1 / 14  ..."), slide image (optional) and text, then
        // Previous and Next at the bottom left and Finish guide at the bottom right. HomePage fills the slides.
        RectTransform guide = Page(root, "GuidePage");
        PageTitle(guide, "Starting guide", t, pad, titleH);
        float headTop = pad + titleH + gap * 0.25f, headH = body * 1.6f;
        var head = P.Child<TextMeshProUGUI>(guide, "SlideTitle");
        P.Top(head.rectTransform, pad, headTop, headH);
        P.Body(head, t, body);
        head.fontStyle = FontStyles.Bold;
        head.color = t.button;
        head.alignment = TextAlignmentOptions.Left;
        head.textWrappingMode = TextWrappingModes.NoWrap;
        head.enableAutoSizing = true; head.fontSizeMin = body * 0.6f; head.fontSizeMax = body;
        head.raycastTarget = false;
        hp.guideSlideTitle = head;

        // Image and text in a vertical layout: a slide without an image hides it and the text takes the room.
        const float buttonH = 80f;
        var content = P.Child<RectTransform>(guide, "SlideContent");
        P.Stretch(content, pad, headTop + headH + gap * 0.25f, pad, pad + buttonH + gap * 0.5f);
        var v = P.Get<VerticalLayoutGroup>(content.gameObject);
        v.spacing = gap * 0.5f; v.childAlignment = TextAnchor.UpperCenter;
        v.childControlWidth = true; v.childControlHeight = true;
        v.childForceExpandWidth = true; v.childForceExpandHeight = false;
        var img = P.Child<Image>(content, "SlideImage");
        img.preserveAspect = true; img.raycastTarget = false;
        var imgLe = P.Get<LayoutElement>(img.gameObject);
        imgLe.preferredHeight = 300f; imgLe.flexibleHeight = 0f;
        img.gameObject.SetActive(false);
        hp.guideImage = img;
        var guideText = P.Child<TextMeshProUGUI>(content, "SlideText");
        P.Body(guideText, t, body * 0.85f);
        guideText.alignment = TextAlignmentOptions.TopLeft;
        guideText.enableAutoSizing = true; guideText.fontSizeMin = body * 0.55f; guideText.fontSizeMax = body * 0.85f;
        guideText.raycastTarget = false;
        var textLe = P.Get<LayoutElement>(guideText.gameObject);
        textLe.minHeight = 200f; textLe.flexibleHeight = 1f;
        hp.guideText = guideText;

        float bw = (Width - 2f * pad - 2f * gap * 0.5f) / 3f;
        hp.guidePrevButton = CornerButton(guide, "Previous", t, pad, bw, buttonH, 0f);
        hp.guideNextButton = CornerButton(guide, "Next", t, pad + bw + gap * 0.5f, bw, buttonH, 0f);
        hp.guideFinishButton = CornerButton(guide, "Finish guide", t, pad, bw, buttonH, 1f);
        hp.guidePage = guide.gameObject;
        levels.gameObject.SetActive(false);
        guide.gameObject.SetActive(false);

        menu.home = hp;
        if (howTo != null) howTo.avoid = new[] { menu.GetComponent<RectTransform>(), root };
        foreach (Object o in new Object[] { hp, menu, howTo }) if (o != null) EditorUtility.SetDirty(o);
        return true;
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
