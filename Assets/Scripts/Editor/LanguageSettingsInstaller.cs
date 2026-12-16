using Abyss.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// 설정 창에 "LANGUAGE  < ENGLISH >" 줄을 한 번 추가한다 (AbyssRPG > Localization > Add Language Row).
//  - 메인 메뉴(MainMenu 씬)의 Settings Panel
//  - 게임 중 일시정지 메뉴(AbyssHUD 프리팹)의 Settings Panel
// VSync 줄을 복사해서 같은 모양으로 만들고, 창을 한 줄만큼 늘린다. 이미 Language 줄이 있으면 아무것도 하지 않는다.
public static class LanguageSettingsInstaller
{
    private const float RowHeight = 52f;
    private const string RowName = "Language";

    [MenuItem("AbyssRPG/Localization/Add Language Row to Settings")]
    private static void InstallFromMenu()
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        Debug.Log(InstallAll());
    }

    public static string InstallAll()
    {
        string previous = SceneManager.GetActiveScene().path;
        string report = InstallMainMenu() + "\n" + InstallHud();
        if (!string.IsNullOrEmpty(previous)) EditorSceneManager.OpenScene(previous, OpenSceneMode.Single);
        return report;
    }

    private static string InstallMainMenu()
    {
        Scene scene = EditorSceneManager.OpenScene("Assets/Scenes/MainMenu.unity", OpenSceneMode.Single);
        MainMenuUI menu = Object.FindAnyObjectByType<MainMenuUI>(FindObjectsInactive.Include);
        var panel = new SerializedObject(menu).FindProperty("settingsPanel").objectReferenceValue as CanvasGroup;
        string result = AddRow(panel != null ? panel.transform : null, "VSync", "Back");
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        return "MainMenu: " + result;
    }

    private static string InstallHud()
    {
        const string path = "Assets/Prefabs/AbyssHUD.prefab";
        GameObject root = PrefabUtility.LoadPrefabContents(path);
        string result = AddRow(root.transform.Find("Game Menu/Settings Panel"), "VSYNC Row", "BACK");
        PrefabUtility.SaveAsPrefabAsset(root, path);
        PrefabUtility.UnloadPrefabContents(root);
        return "AbyssHUD: " + result;
    }

    private static string AddRow(Transform panel, string templateName, string backName)
    {
        if (panel == null) return "settings panel not found";
        if (panel.Find(RowName) != null) return "Language row already exists (unchanged)";
        Transform template = panel.Find(templateName);
        Transform back = panel.Find(backName);
        if (template == null || back == null) return $"'{templateName}' or '{backName}' not found";

        // 창을 아래로 한 줄 늘린다. 위쪽 가장자리와 기존 줄의 화면 위치는 그대로 둔다
        var panelRect = (RectTransform)panel;
        panelRect.sizeDelta += new Vector2(0f, RowHeight);
        panelRect.anchoredPosition -= new Vector2(0f, RowHeight * 0.5f);
        foreach (Transform child in panel)
            ((RectTransform)child).anchoredPosition += new Vector2(0f, RowHeight * 0.5f);

        var row = Object.Instantiate(template.gameObject, panel);
        row.name = RowName;
        var rowRect = (RectTransform)row.transform;
        rowRect.anchoredPosition = ((RectTransform)template).anchoredPosition - new Vector2(0f, RowHeight);
        row.transform.SetSiblingIndex(template.GetSiblingIndex() + 1);
        ((RectTransform)back).anchoredPosition -= new Vector2(0f, RowHeight);

        // 체크 상자 대신 누르면 언어가 바뀌는 버튼.
        // Selectable은 한 오브젝트에 하나만 둘 수 있고 MainMenuSelectable이 Selectable을 요구하므로,
        // 커서 연결(MainMenuSelectable) 값을 기억해 두었다가 Toggle을 Button으로 바꾼 뒤 다시 붙인다.
        var toggle = row.GetComponent<Toggle>();
        Selectable.Transition transition = toggle.transition;
        ColorBlock colors = toggle.colors;
        SpriteState sprites = toggle.spriteState;
        var cursorLink = row.GetComponent<MainMenuSelectable>();
        string cursorJson = cursorLink != null ? EditorJsonUtility.ToJson(cursorLink) : null;
        if (cursorLink != null) Object.DestroyImmediate(cursorLink);
        Object.DestroyImmediate(toggle);

        var button = row.AddComponent<Button>();
        button.targetGraphic = row.GetComponent<Image>();
        button.transition = transition;
        button.colors = colors;
        button.spriteState = sprites;
        if (cursorJson != null)
            EditorJsonUtility.FromJsonOverwrite(cursorJson, row.AddComponent<MainMenuSelectable>());
        Transform box = row.transform.Find("Box");
        if (box != null) Object.DestroyImmediate(box.gameObject);

        Text label = row.transform.Find("Label").GetComponent<Text>();
        label.text = "LANGUAGE";
        var valueObject = Object.Instantiate(label.gameObject, row.transform);
        valueObject.name = "Value";
        valueObject.AddComponent<LocalizationIgnore>();
        var value = valueObject.GetComponent<Text>();
        value.text = "<  ENGLISH  >";
        value.alignment = TextAnchor.MiddleRight;
        var valueRect = (RectTransform)valueObject.transform;
        valueRect.anchorMin = new Vector2(0.5f, 0f);
        valueRect.anchorMax = new Vector2(1f, 1f);
        valueRect.pivot = new Vector2(1f, 0.5f);
        valueRect.offsetMin = new Vector2(0f, 0f);
        valueRect.offsetMax = new Vector2(-6f, 0f);

        var selector = row.AddComponent<LanguageSelector>();
        var so = new SerializedObject(selector);
        so.FindProperty("button").objectReferenceValue = button;
        so.FindProperty("valueText").objectReferenceValue = value;
        so.ApplyModifiedPropertiesWithoutUndo();
        return "Language row added";
    }
}
