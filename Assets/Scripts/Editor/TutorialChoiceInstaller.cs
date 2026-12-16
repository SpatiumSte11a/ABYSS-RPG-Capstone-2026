using Abyss.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// 메뉴 AbyssRPG > Tutorial > Install Tutorial Choice Dialog.
// MainMenu 씬에 "튜토리얼을 보시겠습니까?" 창(Tutorial Choice)을 넣고 MainMenuUI에 연결한다.
//  - 이미 있으면 새로 만들지 않고 연결만 다시 확인한다 (손으로 고친 배치·글자는 그대로 둔다).
//  - 메인 메뉴를 다른 도구로 다시 만들었거나 창을 실수로 지웠을 때 이 메뉴를 한 번 실행하면 된다.
// 모양은 설정 창(Settings Panel)의 테두리·제목 글꼴·BACK 버튼을 복사해서 맞춘다.
public static class TutorialChoiceInstaller
{
    private const string MainMenuScene = "Assets/Scenes/MainMenu.unity";
    private const string DialogName = "Tutorial Choice";

    [MenuItem("AbyssRPG/Tutorial/Install Tutorial Choice Dialog")]
    public static void InstallFromMenu()
    {
        if (EditorApplication.isPlaying)
        {
            Debug.LogWarning("Stop Play Mode before installing the tutorial choice dialog.");
            return;
        }
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            return;

        SceneSetup[] openScenes = EditorSceneManager.GetSceneManagerSetup();
        try
        {
            Debug.Log(Install());
        }
        finally
        {
            if (openScenes.Length > 0)
                EditorSceneManager.RestoreSceneManagerSetup(openScenes);
        }
    }

    public static string Install()
    {
        Scene scene = EditorSceneManager.OpenScene(MainMenuScene, OpenSceneMode.Single);
        MainMenuUI menu = Object.FindAnyObjectByType<MainMenuUI>(FindObjectsInactive.Include);
        if (menu == null) return "MainMenu: MainMenuUI not found.";

        Transform canvas = menu.transform;
        Transform existing = canvas.Find(DialogName);
        TutorialChoiceDialog dialog = existing != null ? existing.GetComponent<TutorialChoiceDialog>() : null;
        string result;
        if (dialog != null)
        {
            result = "MainMenu: Tutorial Choice already exists, references checked.";
        }
        else
        {
            if (existing != null) Object.DestroyImmediate(existing.gameObject); // 컴포넌트가 빠진 빈 껍데기
            dialog = Build(canvas);
            if (dialog == null) return "MainMenu: Settings Panel (style source) not found.";
            result = "MainMenu: Tutorial Choice created.";
        }

        SerializedObject so = new SerializedObject(menu);
        so.FindProperty("tutorialChoice").objectReferenceValue = dialog;
        Transform begin = canvas.Find("ClassSelection/Window/Begin Adventure");
        if (begin != null)
            so.FindProperty("classConfirmButton").objectReferenceValue = begin.GetComponent<Button>();
        so.ApplyModifiedPropertiesWithoutUndo();

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        return result;
    }

    private static TutorialChoiceDialog Build(Transform canvas)
    {
        Transform settings = canvas.Find("Settings Panel");
        if (settings == null) return null;
        GameObject buttonTemplate = settings.Find("Back").gameObject;
        Text titleStyle = settings.Find("Title").GetComponent<Text>();
        Transform hint = canvas.Find("Load Panel/Hint");
        Color messageColor = hint != null ? hint.GetComponent<Text>().color : titleStyle.color;
        Image frameStyle = settings.GetComponent<Image>();

        // 화면 전체를 어둡게 덮는 바탕: 뒤의 직업 선택 창을 누르지 못하게 막는다
        var root = new GameObject(DialogName, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image),
            typeof(CanvasGroup), typeof(TutorialChoiceDialog));
        var rootRect = (RectTransform)root.transform;
        rootRect.SetParent(canvas, false);
        Transform classSelection = canvas.Find("ClassSelection");
        if (classSelection != null) rootRect.SetSiblingIndex(classSelection.GetSiblingIndex() + 1);
        rootRect.anchorMin = Vector2.zero;
        rootRect.anchorMax = Vector2.one;
        rootRect.offsetMin = Vector2.zero;
        rootRect.offsetMax = Vector2.zero;
        root.GetComponent<Image>().color = new Color(0f, 0f, 0f, 0.6f);
        var group = root.GetComponent<CanvasGroup>();
        group.alpha = 0f;
        group.interactable = false;
        group.blocksRaycasts = false;

        // 가운데 창
        var window = new GameObject("Window", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        var windowRect = (RectTransform)window.transform;
        windowRect.SetParent(rootRect, false);
        windowRect.sizeDelta = new Vector2(700f, 280f);
        var windowImage = window.GetComponent<Image>();
        windowImage.sprite = frameStyle.sprite;
        windowImage.type = frameStyle.type;
        windowImage.color = frameStyle.color;
        windowImage.pixelsPerUnitMultiplier = frameStyle.pixelsPerUnitMultiplier;

        // 질문 / 안내 글
        var message = new GameObject("Message", typeof(RectTransform), typeof(CanvasRenderer), typeof(Text), typeof(Shadow));
        var messageRect = (RectTransform)message.transform;
        messageRect.SetParent(windowRect, false);
        messageRect.anchoredPosition = new Vector2(0f, 40f);
        messageRect.sizeDelta = new Vector2(620f, 130f);
        var text = message.GetComponent<Text>();
        text.font = titleStyle.font;
        text.fontSize = 26;
        text.color = messageColor;
        text.alignment = TextAnchor.MiddleCenter;
        text.horizontalOverflow = HorizontalWrapMode.Wrap;
        text.verticalOverflow = VerticalWrapMode.Overflow;
        text.lineSpacing = 1.2f;
        text.text = "Would you like to play the tutorial?";
        Shadow shadowStyle = titleStyle.GetComponent<Shadow>();
        if (shadowStyle != null)
        {
            Shadow shadow = message.GetComponent<Shadow>();
            shadow.effectColor = shadowStyle.effectColor;
            shadow.effectDistance = shadowStyle.effectDistance;
        }

        Button yes = CopyButton(buttonTemplate, windowRect, "Yes", "YES", new Vector2(-130f, -80f));
        Button no = CopyButton(buttonTemplate, windowRect, "No", "NO", new Vector2(130f, -80f));
        Button ok = CopyButton(buttonTemplate, windowRect, "OK", "OK", new Vector2(0f, -80f));
        ok.gameObject.SetActive(false);

        var dialog = root.GetComponent<TutorialChoiceDialog>();
        SerializedObject so = new SerializedObject(dialog);
        so.FindProperty("group").objectReferenceValue = group;
        so.FindProperty("messageText").objectReferenceValue = text;
        so.FindProperty("yesButton").objectReferenceValue = yes;
        so.FindProperty("noButton").objectReferenceValue = no;
        so.FindProperty("okButton").objectReferenceValue = ok;
        so.ApplyModifiedPropertiesWithoutUndo();
        return dialog;
    }

    // 설정 창의 BACK 버튼을 복사한다 (MainMenuSelectable 커서·눌림 효과까지 같은 모양)
    private static Button CopyButton(GameObject template, Transform parent, string name, string label, Vector2 position)
    {
        GameObject copy = Object.Instantiate(template, parent);
        copy.name = name;
        var rect = (RectTransform)copy.transform;
        rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = position;
        copy.GetComponentInChildren<Text>(true).text = label;
        var button = copy.GetComponent<Button>();
        button.onClick = new Button.ButtonClickedEvent();
        Navigation navigation = button.navigation;
        navigation.mode = Navigation.Mode.Automatic;
        button.navigation = navigation;
        return button;
    }
}
