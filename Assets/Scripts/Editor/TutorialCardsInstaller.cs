using Abyss.UI;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

// 튜토리얼 X 버튼과 ESC > SETTINGS > TUTORIAL 카드 창을 프리팹에 한 번만 추가한다
// (AbyssRPG > New Game Flow > Add Tutorial Close Button + Cards).
//  - TutorialHint 프리팹: 오른쪽 위 X 버튼 + 클릭용 GraphicRaycaster
//  - AbyssHUD 프리팹: 설정 창에 TUTORIAL 줄, Game Menu에 Tutorial Panel(카드 창)
// 이미 있는 부분은 건너뛴다. 만든 뒤에는 프리팹에서 직접 위치·크기·색을 고친다.
public static class TutorialCardsInstaller
{
    private const string HintPrefabPath = "Assets/Prefabs/UI/TutorialHint.prefab";
    private const string HudPrefabPath = "Assets/Prefabs/AbyssHUD.prefab";
    private const float RowHeight = 52f;

    private static readonly Color StepColor = new Color(0.96f, 0.76f, 0.38f);
    private static readonly Color BodyColor = new Color(0.86f, 0.87f, 0.92f);
    private static readonly Color MutedColor = new Color(0.72f, 0.75f, 0.90f);

    [MenuItem("AbyssRPG/New Game Flow/Add Tutorial Close Button + Cards")]
    private static void InstallFromMenu() => Debug.Log(InstallAll());

    public static string InstallAll()
    {
        return "TutorialHint: " + InstallCloseButton() + "\nAbyssHUD: " + InstallCards();
    }

    // ---------------------------------------------------------------- 안내창 X 버튼

    private static string InstallCloseButton()
    {
        GameObject root = PrefabUtility.LoadPrefabContents(HintPrefabPath);
        try
        {
            var hint = root.GetComponent<TutorialHint>();
            var so = new SerializedObject(hint);
            if (so.FindProperty("closeButton").objectReferenceValue != null) return "close button already exists (unchanged)";

            var raycaster = root.GetComponent<GraphicRaycaster>();
            if (raycaster == null) raycaster = root.AddComponent<GraphicRaycaster>();

            var panel = (RectTransform)so.FindProperty("panel").objectReferenceValue;
            var title = (Text)so.FindProperty("titleText").objectReferenceValue;
            Button close = CopyHudCloseButton(panel);
            var rect = (RectTransform)close.transform;
            rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.one;
            rect.anchoredPosition = new Vector2(-16f, -16f);
            rect.sizeDelta = new Vector2(56f, 56f);
            Text label = close.GetComponentInChildren<Text>(true);
            label.font = title.font;
            label.fontSize = Mathf.RoundToInt(title.fontSize * 0.85f);

            so.FindProperty("closeButton").objectReferenceValue = close;
            so.FindProperty("raycaster").objectReferenceValue = raycaster;
            so.ApplyModifiedPropertiesWithoutUndo();
            PrefabUtility.SaveAsPrefabAsset(root, HintPrefabPath);
            return "close button added";
        }
        finally { PrefabUtility.UnloadPrefabContents(root); }
    }

    // HUD의 퀘스트 창(J) X 버튼과 같은 모양으로 만든다
    private static Button CopyHudCloseButton(Transform parent)
    {
        var hud = AssetDatabase.LoadAssetAtPath<GameObject>(HudPrefabPath);
        Transform source = hud != null ? hud.transform.Find("QUESTS [J]/Close") : null;
        if (source == null)
        {
            foreach (Transform t in hud.GetComponentsInChildren<Transform>(true))
                if (t.name == "Close" && t.GetComponent<Button>() != null) { source = t; break; }
        }

        GameObject copy = Object.Instantiate(source.gameObject, parent);
        copy.name = "Close";
        var button = copy.GetComponent<Button>();
        button.onClick = new Button.ButtonClickedEvent();
        return button;
    }

    // ---------------------------------------------------------------- 설정 창 TUTORIAL 줄 + 카드 창

    private static string InstallCards()
    {
        GameObject root = PrefabUtility.LoadPrefabContents(HudPrefabPath);
        try
        {
            Transform gameMenu = root.transform.Find("Game Menu");
            var menu = gameMenu.GetComponent<PauseSettingsMenu>();
            var menuData = new SerializedObject(menu);
            if (menuData.FindProperty("tutorialCards").objectReferenceValue != null) return "tutorial cards already exist (unchanged)";

            Transform settings = gameMenu.Find("Settings Panel");
            Transform language = settings.Find("Language");
            Transform back = settings.Find("BACK");
            if (language == null || back == null) return "Settings Panel needs 'Language' and 'BACK' (run Add Language Row first)";

            TutorialCardViewer cards = CreateCardPanel(gameMenu, settings);
            Button row = AddTutorialRow((RectTransform)settings, language, back);

            menuData.FindProperty("tutorialButton").objectReferenceValue = row;
            menuData.FindProperty("tutorialCards").objectReferenceValue = cards;
            menuData.ApplyModifiedPropertiesWithoutUndo();
            PrefabUtility.SaveAsPrefabAsset(root, HudPrefabPath);
            return "TUTORIAL row and Tutorial Panel added";
        }
        finally { PrefabUtility.UnloadPrefabContents(root); }
    }

    // Language 줄을 복사해서 바로 아래에 둔다. 창은 위로 한 줄 늘려서 아래 핫바를 더 가리지 않게 한다
    private static Button AddTutorialRow(RectTransform panel, Transform language, Transform back)
    {
        panel.sizeDelta += new Vector2(0f, RowHeight);
        panel.anchoredPosition += new Vector2(0f, RowHeight * 0.5f);
        foreach (RectTransform child in panel)
        {
            float shift = child == back ? -RowHeight * 0.5f : RowHeight * 0.5f;
            child.anchoredPosition += new Vector2(0f, shift);
        }

        GameObject row = Object.Instantiate(language.gameObject, panel);
        row.name = "Tutorial";
        row.transform.SetSiblingIndex(language.GetSiblingIndex() + 1);
        ((RectTransform)row.transform).anchoredPosition = ((RectTransform)language).anchoredPosition - new Vector2(0f, RowHeight);
        Object.DestroyImmediate(row.GetComponent<LanguageSelector>());

        row.transform.Find("Label").GetComponent<Text>().text = "TUTORIAL";
        Transform value = row.transform.Find("Value");
        Object.DestroyImmediate(value.GetComponent<LocalizationIgnore>());
        value.GetComponent<Text>().text = "VIEW  >";

        var button = row.GetComponent<Button>();
        button.onClick = new Button.ButtonClickedEvent();
        return button;
    }

    // 설정 창을 복사해서 틀·제목·BACK 버튼 모양을 그대로 쓰고, 안쪽에 카드와 PREV / NEXT를 넣는다
    private static TutorialCardViewer CreateCardPanel(Transform gameMenu, Transform settings)
    {
        GameObject panelObject = Object.Instantiate(settings.gameObject, gameMenu);
        panelObject.name = "Tutorial Panel";
        panelObject.transform.SetSiblingIndex(settings.GetSiblingIndex() + 1);
        var panel = (RectTransform)panelObject.transform;
        for (int i = panel.childCount - 1; i >= 0; i--)
        {
            string childName = panel.GetChild(i).name;
            if (childName != "Title" && childName != "Divider" && childName != "BACK")
                Object.DestroyImmediate(panel.GetChild(i).gameObject);
        }
        panel.sizeDelta = new Vector2(820f, 540f);
        panel.anchoredPosition = new Vector2(0f, -50f);

        Text heading = panel.Find("Title").GetComponent<Text>();
        heading.text = "TUTORIAL";
        heading.rectTransform.anchoredPosition = new Vector2(0f, 232f);
        ((RectTransform)panel.Find("Divider")).anchoredPosition = new Vector2(0f, 206f);

        // 카드 틀: 위쪽 튜토리얼 안내창과 같은 모양
        var card = new GameObject("Card", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(CanvasGroup));
        card.transform.SetParent(panel, false);
        var cardRect = (RectTransform)card.transform;
        cardRect.anchoredPosition = new Vector2(0f, 12f);
        cardRect.sizeDelta = new Vector2(740f, 330f);
        CopyHintFrame(card.GetComponent<Image>());

        Text step = AddText(heading, cardRect, "Step", 18, StepColor, TextAnchor.UpperLeft);
        StretchTop(step.rectTransform, 22f, 28f);
        Text title = AddText(heading, cardRect, "Card Title", 26, Color.white, TextAnchor.UpperLeft);
        StretchTop(title.rectTransform, 54f, 40f);
        Text body = AddText(heading, cardRect, "Body", 20, BodyColor, TextAnchor.UpperLeft);
        body.lineSpacing = 1.15f;
        body.rectTransform.anchorMin = Vector2.zero;
        body.rectTransform.anchorMax = Vector2.one;
        body.rectTransform.pivot = new Vector2(0f, 1f);
        body.rectTransform.offsetMin = new Vector2(36f, 22f);
        body.rectTransform.offsetMax = new Vector2(-36f, -104f);
        Text empty = AddText(heading, cardRect, "Empty", 20, MutedColor, TextAnchor.MiddleCenter);
        empty.text = "No tutorials yet.\nTips you see while playing are collected here.";
        empty.rectTransform.anchorMin = Vector2.zero;
        empty.rectTransform.anchorMax = Vector2.one;
        empty.rectTransform.offsetMin = new Vector2(36f, 24f);
        empty.rectTransform.offsetMax = new Vector2(-36f, -24f);

        Text page = AddText(heading, panel, "Page", 18, MutedColor, TextAnchor.MiddleCenter);
        page.rectTransform.anchoredPosition = new Vector2(0f, -178f);
        page.rectTransform.sizeDelta = new Vector2(200f, 30f);

        Transform backButton = panel.Find("BACK");
        ((RectTransform)backButton).anchoredPosition = new Vector2(0f, -228f);
        backButton.GetComponent<Button>().onClick = new Button.ButtonClickedEvent();
        Button previous = CopyButton(backButton, "PREV", "<  PREV", -250f);
        Button next = CopyButton(backButton, "NEXT", "NEXT  >", 250f);

        var viewer = panelObject.AddComponent<TutorialCardViewer>();
        var so = new SerializedObject(viewer);
        so.FindProperty("card").objectReferenceValue = cardRect;
        so.FindProperty("cardGroup").objectReferenceValue = card.GetComponent<CanvasGroup>();
        so.FindProperty("stepText").objectReferenceValue = step;
        so.FindProperty("titleText").objectReferenceValue = title;
        so.FindProperty("bodyText").objectReferenceValue = body;
        so.FindProperty("emptyText").objectReferenceValue = empty;
        so.FindProperty("pageText").objectReferenceValue = page;
        so.FindProperty("previousButton").objectReferenceValue = previous;
        so.FindProperty("nextButton").objectReferenceValue = next;
        so.FindProperty("backButton").objectReferenceValue = backButton.GetComponent<Button>();
        so.ApplyModifiedPropertiesWithoutUndo();

        panelObject.SetActive(false);
        return viewer;
    }

    private static void CopyHintFrame(Image target)
    {
        var hint = AssetDatabase.LoadAssetAtPath<GameObject>(HintPrefabPath);
        Image source = hint != null ? hint.transform.Find("Panel")?.GetComponent<Image>() : null;
        target.raycastTarget = false;
        if (source == null)
        {
            target.color = new Color(0.08f, 0.07f, 0.12f, 0.92f);
            return;
        }
        target.sprite = source.sprite;
        target.type = source.type;
        target.color = source.color;
        target.pixelsPerUnitMultiplier = source.pixelsPerUnitMultiplier;
    }

    // 창 제목 글자를 복사해서 글꼴·그림자를 맞춘다
    private static Text AddText(Text style, Transform parent, string name, int size, Color color, TextAnchor alignment)
    {
        GameObject copy = Object.Instantiate(style.gameObject, parent);
        copy.name = name;
        var text = copy.GetComponent<Text>();
        text.text = string.Empty;
        text.fontSize = size;
        text.color = color;
        text.alignment = alignment;
        text.horizontalOverflow = HorizontalWrapMode.Wrap;
        text.verticalOverflow = VerticalWrapMode.Overflow;
        text.raycastTarget = false;
        var rect = text.rectTransform;
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
        return text;
    }

    private static Button CopyButton(Transform source, string name, string label, float x)
    {
        GameObject copy = Object.Instantiate(source.gameObject, source.parent);
        copy.name = name;
        ((RectTransform)copy.transform).anchoredPosition = new Vector2(x, ((RectTransform)source).anchoredPosition.y);
        copy.GetComponentInChildren<Text>(true).text = label;
        var button = copy.GetComponent<Button>();
        button.onClick = new Button.ButtonClickedEvent();
        return button;
    }

    private static void StretchTop(RectTransform rect, float top, float height)
    {
        rect.anchorMin = new Vector2(0f, 1f);
        rect.anchorMax = new Vector2(1f, 1f);
        rect.pivot = new Vector2(0f, 1f);
        rect.offsetMin = new Vector2(36f, -top - height);
        rect.offsetMax = new Vector2(-36f, -top);
    }
}
