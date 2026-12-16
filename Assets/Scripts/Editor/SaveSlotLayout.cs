using Abyss;
using Abyss.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

// 저장 슬롯 창(Load Panel)을 화면 전체 크기의 슬롯 목록으로 바꾸는 에디터 도구.
// 슬롯 10개(SaveSlots.SlotCount)를 2열 × 5줄로 놓는다. 1~5번은 왼쪽, 6~10번은 오른쪽 열이다.
// 슬롯 하나 = 왼쪽 맵 아이콘 + SLOT 번호 / 맵 이름 / 클래스·레벨·골드 + 오른쪽 저장 날짜·시간.
// 기존 버튼·글자 오브젝트는 지우지 않고 크기와 위치만 바꾸며, 모자란 슬롯과 부품만 새로 만든다 (여러 번 실행해도 같다).
// AbyssRPG > UI > Upgrade Save Slot Layout: ESC 메뉴(AbyssHUD 프리팹)와 메인 메뉴(MainMenu 씬)에 적용한다.
// ESC 메뉴에는 SAVE GAME 버튼과 EXIT 버튼·EXIT 확인 창도 맞춘다.
// MainMenuSceneBuilder도 메인 메뉴를 다시 만들 때 같은 함수를 쓴다.
public static class SaveSlotLayout
{
    private const string HudPrefabPath = "Assets/Prefabs/AbyssHUD.prefab";
    private const string MainMenuScenePath = "Assets/Scenes/MainMenu.unity";
    private const string MapCatalogPath = "Assets/GameData/MapCatalog.asset";

    // 기준 해상도 1600×900 화면 전체를 덮는다 (뒤의 게임 화면과 HUD가 보이지 않게)
    private static readonly Vector2 PanelSize = new Vector2(1600, 900);
    private static readonly Vector2 SlotSize = new Vector2(700, 120);
    private const int RowsPerColumn = 5;
    private const float ColumnX = 365f;
    private const float FirstRowY = 240f;
    private const float RowStep = 124f;

    private static readonly Color Peach = new Color(0.92f, 0.81f, 0.70f);
    private static readonly Color Muted = new Color(0.55f, 0.58f, 0.76f);

    [MenuItem("AbyssRPG/UI/Upgrade Save Slot Layout")]
    public static void ApplyToProject()
    {
        var catalog = AssetDatabase.LoadAssetAtPath<MapCatalog>(MapCatalogPath);
        ApplyToHudPrefab(catalog);
        ApplyToMainMenu(catalog);
    }

    // 패널을 화면 크기로 키우고 슬롯을 SaveSlots.SlotCount개로 맞춘 뒤 배치한다.
    // 슬롯 버튼 배열(모자라면 slots[0]을 복사해 채운 것)과 슬롯마다 붙인 SaveSlotView를 돌려준다
    public static SaveSlotView[] ApplyToPanel(RectTransform panel, ref Button[] slots, Button back, MapCatalog catalog)
    {
        Place(panel, Vector2.zero, PanelSize);
        PlaceChild(panel, "Title", new Vector2(0, 380));
        PlaceChild(panel, "Divider", new Vector2(0, 354));
        PlaceChild(panel, "Hint", new Vector2(0, 330));

        slots = EnsureSlotCount(slots);
        var views = new SaveSlotView[slots.Length];
        for (int i = 0; i < slots.Length; i++)
        {
            int column = i / RowsPerColumn;
            int row = i % RowsPerColumn;
            var position = new Vector2(column == 0 ? -ColumnX : ColumnX, FirstRowY - row * RowStep);
            Place((RectTransform)slots[i].transform, position, SlotSize);

            // 2열 칸은 위·아래·왼쪽·오른쪽 화살표로 옮겨 다닌다
            slots[i].navigation = new Navigation { mode = Navigation.Mode.Automatic };
            views[i] = UpgradeSlot(slots[i], catalog);
        }

        Place((RectTransform)back.transform, new Vector2(0, -370), new Vector2(220, 52));
        back.transform.SetAsLastSibling();
        return views;
    }

    // 슬롯 버튼이 모자라면 첫 슬롯을 복사해 "SLOT 4"…처럼 이름을 붙여 채운다
    private static Button[] EnsureSlotCount(Button[] slots)
    {
        if (slots.Length >= SaveSlots.SlotCount) return slots;

        var result = new Button[SaveSlots.SlotCount];
        for (int i = 0; i < result.Length; i++)
        {
            if (i < slots.Length)
            {
                result[i] = slots[i];
                continue;
            }

            Button copy = Object.Instantiate(slots[0], slots[0].transform.parent);
            copy.name = slots[0].name.Replace("1", (i + 1).ToString());
            copy.onClick = new Button.ButtonClickedEvent();
            copy.transform.SetSiblingIndex(result[i - 1].transform.GetSiblingIndex() + 1);
            result[i] = copy;
        }
        return result;
    }

    private static SaveSlotView UpgradeSlot(Button slot, MapCatalog catalog)
    {
        // 메인 메뉴 버튼은 글자가 Content 아래에 있고(누를 때 같이 내려간다), ESC 메뉴 버튼은 바로 아래에 있다
        Transform content = slot.transform.Find("Content");
        if (content == null) content = slot.transform;

        Text label = content.Find("Label").GetComponent<Text>();
        Text date = content.Find("Detail") != null ? content.Find("Detail").GetComponent<Text>() : content.Find("Date").GetComponent<Text>();
        date.name = "Date";

        Text mapName = FindOrCopyText(content, "Map Name", date);
        Text info = FindOrCopyText(content, "Info", date);
        Text time = FindOrCopyText(content, "Time", date);
        Image icon = FindOrCreateIcon(content);

        float left = -SlotSize.x / 2f;
        float right = SlotSize.x / 2f;
        // 버튼 그림(MM_Button)은 아래 테두리가 두꺼워서 내용을 가운데보다 조금(4px) 위에 둔다
        Place(icon.rectTransform, new Vector2(left + 58, 2), new Vector2(80, 80));
        StyleText(label, new Vector2(left + 112, 30), new Vector2(200, 20), 15, Muted, TextAnchor.MiddleLeft, new Vector2(0, 0.5f));
        StyleText(mapName, new Vector2(left + 112, 6), new Vector2(380, 32), 24, Peach, TextAnchor.MiddleLeft, new Vector2(0, 0.5f));
        StyleText(info, new Vector2(left + 112, -20), new Vector2(380, 22), 16, Muted, TextAnchor.MiddleLeft, new Vector2(0, 0.5f));
        StyleText(date, new Vector2(right - 24, 16), new Vector2(180, 24), 17, Muted, TextAnchor.MiddleRight, new Vector2(1, 0.5f));
        StyleText(time, new Vector2(right - 24, -8), new Vector2(180, 24), 17, Muted, TextAnchor.MiddleRight, new Vector2(1, 0.5f));
        label.text = slot.name.ToUpperInvariant();

        // 선택하면 SLOT 번호와 맵 이름만 강조 색으로 바뀐다 (나머지는 흐린 색 그대로)
        var selectable = slot.GetComponent<MainMenuSelectable>();
        if (selectable != null)
            selectable.labels = new[] { label, mapName };

        var view = slot.GetComponent<SaveSlotView>();
        if (view == null) view = slot.gameObject.AddComponent<SaveSlotView>();
        var so = new SerializedObject(view);
        so.FindProperty("mapCatalog").objectReferenceValue = catalog;
        so.FindProperty("icon").objectReferenceValue = icon;
        so.FindProperty("slotLabel").objectReferenceValue = label;
        so.FindProperty("mapName").objectReferenceValue = mapName;
        so.FindProperty("info").objectReferenceValue = info;
        so.FindProperty("date").objectReferenceValue = date;
        so.FindProperty("time").objectReferenceValue = time;
        so.ApplyModifiedPropertiesWithoutUndo();
        return view;
    }

    private static void ApplyToHudPrefab(MapCatalog catalog)
    {
        GameObject root = PrefabUtility.LoadPrefabContents(HudPrefabPath);
        var menu = root.GetComponentInChildren<PauseSettingsMenu>(true);
        var so = new SerializedObject(menu);

        Button[] slots = ReadButtons(so.FindProperty("load.slots"));
        var panel = (RectTransform)((GameObject)so.FindProperty("load.panel").objectReferenceValue).transform;
        var back = (Button)so.FindProperty("load.back").objectReferenceValue;
        SaveSlotView[] views = ApplyToPanel(panel, ref slots, back, catalog);

        SetArray(so.FindProperty("load.slots"), slots);
        SetArray(so.FindProperty("load.details"), DateTexts(views));
        SetArray(so.FindProperty("load.slotViews"), views);

        // 덮어쓰기 확인 창은 슬롯보다 위에 그린다
        var overwrite = (GameObject)so.FindProperty("load.confirmPanel").objectReferenceValue;
        overwrite.transform.SetAsLastSibling();

        ArrangeMenuButtons(menu.transform);
        GameObject exitConfirm = CreateExitConfirm(menu.transform, overwrite);
        so.FindProperty("exitConfirmPanel").objectReferenceValue = exitConfirm;
        so.FindProperty("exitYesButton").objectReferenceValue = exitConfirm.transform.Find("YES").GetComponent<Button>();
        so.FindProperty("exitNoButton").objectReferenceValue = exitConfirm.transform.Find("NO").GetComponent<Button>();
        so.ApplyModifiedPropertiesWithoutUndo();

        PrefabUtility.SaveAsPrefabAsset(root, HudPrefabPath);
        PrefabUtility.UnloadPrefabContents(root);
    }

    // ESC 메뉴 버튼: SAVE GAME이 없으면 LOAD GAME을 복사해 만들고, SAVE & EXIT은 EXIT으로 바꾼 뒤 간격을 맞춘다
    private static void ArrangeMenuButtons(Transform menu)
    {
        Transform loadGame = menu.Find("LOAD GAME");
        Transform saveGame = menu.Find("SAVE GAME");
        if (saveGame == null)
        {
            saveGame = Object.Instantiate(loadGame.gameObject, menu).transform;
            saveGame.name = "SAVE GAME";
            saveGame.SetSiblingIndex(loadGame.GetSiblingIndex());
            saveGame.GetComponentInChildren<Text>(true).text = "SAVE GAME";
        }

        Transform oldExit = menu.Find("SAVE & EXIT");
        if (oldExit != null)
        {
            oldExit.name = "EXIT";
            oldExit.GetComponentInChildren<Text>(true).text = "EXIT";
        }

        string[] order = { "CONTINUE", "SAVE GAME", "LOAD GAME", "SETTINGS", "EXIT" };
        for (int i = 0; i < order.Length; i++)
        {
            var rect = (RectTransform)menu.Find(order[i]);
            rect.anchoredPosition = new Vector2(0, 70 - i * 62);
        }
    }

    // EXIT 확인 창: 덮어쓰기 확인 창과 같은 모양을 복사해서 문구와 버튼 이름만 바꾼다
    private static GameObject CreateExitConfirm(Transform menu, GameObject overwriteConfirm)
    {
        Transform existing = menu.Find("Exit Confirm");
        GameObject panel = existing != null ? existing.gameObject : Object.Instantiate(overwriteConfirm, menu);
        panel.name = "Exit Confirm";
        Place((RectTransform)panel.transform, new Vector2(0, 0), new Vector2(620, 220));

        Text message = panel.transform.Find("Message").GetComponent<Text>();
        message.text = "EXIT TO MAIN MENU?\nUNSAVED PROGRESS WILL BE LOST.";
        message.fontSize = 22;
        message.lineSpacing = 1.3f;
        Place(message.rectTransform, new Vector2(0, 40), new Vector2(560, 80));

        SetupConfirmButton(panel.transform, "OVERWRITE", "YES", new Vector2(-120, -52));
        SetupConfirmButton(panel.transform, "CANCEL", "NO", new Vector2(120, -52));
        panel.SetActive(false);
        return panel;
    }

    private static void SetupConfirmButton(Transform panel, string oldName, string newName, Vector2 position)
    {
        Transform button = panel.Find(newName);
        if (button == null) button = panel.Find(oldName);
        button.name = newName;
        button.GetComponentInChildren<Text>(true).text = newName;
        ((RectTransform)button).anchoredPosition = position;
    }

    private static void ApplyToMainMenu(MapCatalog catalog)
    {
        var scene = EditorSceneManager.OpenScene(MainMenuScenePath, OpenSceneMode.Additive);
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            foreach (MainMenuUI menu in root.GetComponentsInChildren<MainMenuUI>(true))
            {
                var so = new SerializedObject(menu);
                Button[] slots = ReadButtons(so.FindProperty("slotButtons"));
                var panel = (RectTransform)((CanvasGroup)so.FindProperty("loadPanel").objectReferenceValue).transform;
                var back = (Button)so.FindProperty("loadBackButton").objectReferenceValue;
                SaveSlotView[] views = ApplyToPanel(panel, ref slots, back, catalog);

                SetArray(so.FindProperty("slotButtons"), slots);
                SetArray(so.FindProperty("slotDetailLabels"), DateTexts(views));
                SetArray(so.FindProperty("slotViews"), views);
                so.ApplyModifiedPropertiesWithoutUndo();
            }
        }
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        if (EditorSceneManager.sceneCount > 1)
            EditorSceneManager.CloseScene(scene, true);
    }

    private static Button[] ReadButtons(SerializedProperty property)
    {
        var buttons = new Button[property.arraySize];
        for (int i = 0; i < buttons.Length; i++)
            buttons[i] = (Button)property.GetArrayElementAtIndex(i).objectReferenceValue;
        return buttons;
    }

    // 예전 글자 배열(details)은 각 슬롯의 날짜 글자로 맞춰 둔다
    private static Text[] DateTexts(SaveSlotView[] views)
    {
        var texts = new Text[views.Length];
        for (int i = 0; i < views.Length; i++)
        {
            Transform content = views[i].transform.Find("Content");
            if (content == null) content = views[i].transform;
            texts[i] = content.Find("Date").GetComponent<Text>();
        }
        return texts;
    }

    private static Text FindOrCopyText(Transform parent, string name, Text style)
    {
        Transform existing = parent.Find(name);
        if (existing != null) return existing.GetComponent<Text>();

        Text copy = Object.Instantiate(style, parent);
        copy.name = name;
        copy.text = "";
        return copy;
    }

    private static Image FindOrCreateIcon(Transform parent)
    {
        Transform existing = parent.Find("Map Icon");
        if (existing != null) return existing.GetComponent<Image>();

        var obj = new GameObject("Map Icon", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        obj.transform.SetParent(parent, false);
        obj.transform.SetAsFirstSibling();
        var image = obj.GetComponent<Image>();
        image.preserveAspect = true;
        image.raycastTarget = false;
        image.enabled = false;
        return image;
    }

    private static void StyleText(Text text, Vector2 position, Vector2 size, int fontSize, Color color, TextAnchor alignment, Vector2 pivot)
    {
        RectTransform rect = text.rectTransform;
        rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.pivot = pivot;
        rect.anchoredPosition = position;
        rect.sizeDelta = size;
        text.fontSize = fontSize;
        text.color = color;
        text.alignment = alignment;
        text.horizontalOverflow = HorizontalWrapMode.Overflow;
        text.verticalOverflow = VerticalWrapMode.Overflow;
    }

    private static void PlaceChild(RectTransform panel, string name, Vector2 position)
    {
        var child = panel.Find(name) as RectTransform;
        if (child != null) child.anchoredPosition = position;
    }

    private static void Place(RectTransform rect, Vector2 position, Vector2 size)
    {
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = position;
        rect.sizeDelta = size;
    }

    private static void SetArray(SerializedProperty property, Object[] values)
    {
        property.arraySize = values.Length;
        for (int i = 0; i < values.Length; i++)
            property.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
    }
}
