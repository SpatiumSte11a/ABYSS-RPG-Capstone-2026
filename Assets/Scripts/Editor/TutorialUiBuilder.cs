using System.Collections.Generic;
using System.Linq;
using Abyss.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Tilemaps;
using UnityEngine.UI;

// 새 게임 흐름에 필요한 튜토리얼 UI 프리팹과 기존 씬 연결 (에디터 전용).
//  - TutorialHint / TutorialMarker 프리팹: 없을 때만 만든다 (손으로 고친 프리팹은 덮어쓰지 않는다)
//  - Town: TownTutorial 오브젝트를 한 번만 추가한다
//  - MainMenu: 새 게임 시작 씬을 StoryTrailer로 바꾼다
//  - Build Settings, MapCatalog: 새 씬을 추가한다
public static class TutorialUiBuilder
{
    private const string QuestShopUiPrefab = "Assets/Prefabs/UI/QuestShopUI.prefab";
    private const string ArrowSheet = "Assets/Art/MainMenu/Source/MM_ArrowRight.png";
    private const string HintPrefabPath = "Assets/Prefabs/UI/TutorialHint.prefab";
    private const string MarkerPrefabPath = "Assets/Prefabs/World/TutorialMarker.prefab";
    private const string MapCatalogPath = "Assets/GameData/MapCatalog.asset";

    [MenuItem("AbyssRPG/New Game Flow/Install Town Guide + Menu + Build List")]
    private static void InstallFromMenu()
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        Debug.Log(InstallAll());
    }

    public static string InstallAll()
    {
        string previous = SceneManager.GetActiveScene().path;
        var report = new System.Text.StringBuilder();
        report.AppendLine(InstallTownGuide());
        report.AppendLine(SetMainMenuStart("StoryTrailer"));
        report.AppendLine(AddScenesToBuild(new[]
        {
            "Assets/Scenes/StoryTrailer.unity",
            "Assets/Scenes/Prologue_Warrior.unity",
            "Assets/Scenes/Prologue_Archer.unity",
            "Assets/Scenes/Prologue_Mage.unity",
            "Assets/Scenes/Prologue_Rogue.unity"
        }));
        report.AppendLine(AddMapCatalogEntries());
        if (!string.IsNullOrEmpty(previous)) EditorSceneManager.OpenScene(previous, OpenSceneMode.Single);
        return report.ToString();
    }

    // ---------------------------------------------------------------- 프리팹

    public static GameObject EnsureHintPrefab(string path)
    {
        var existing = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        if (existing != null) return existing;

        UIFontTheme theme = UIFontTools.LoadOrCreateTheme();
        Font font = theme.Resolve();
        float scale = theme.font != null ? theme.sizeScale : 1f;
        ReadDialogueStyle(out Sprite frame, out Image.Type frameType, out Color frameColor, out float frameMultiplier);

        var root = new GameObject("TutorialHint", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
        var canvas = root.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 25; // HUD(20) 위, 대화창·상점(30) 아래
        var scaler = root.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(2560, 1440);
        scaler.matchWidthOrHeight = 0.5f;

        var panel = new GameObject("Panel", typeof(RectTransform), typeof(Image), typeof(CanvasGroup));
        panel.transform.SetParent(root.transform, false);
        var panelRect = (RectTransform)panel.transform;
        panelRect.anchorMin = panelRect.anchorMax = new Vector2(0.5f, 1f);
        panelRect.pivot = new Vector2(0.5f, 1f);
        panelRect.anchoredPosition = new Vector2(0f, -36f);
        panelRect.sizeDelta = new Vector2(1240f, 214f);
        var image = panel.GetComponent<Image>();
        image.sprite = frame;
        image.type = frameType;
        image.color = frameColor;
        image.pixelsPerUnitMultiplier = frameMultiplier;
        image.raycastTarget = false;

        Text step = CreateText(panel.transform, "Step", font, Mathf.RoundToInt(22 * scale), new Color(0.96f, 0.76f, 0.38f));
        Text title = CreateText(panel.transform, "Title", font, Mathf.RoundToInt(34 * scale), Color.white);
        Text body = CreateText(panel.transform, "Body", font, Mathf.RoundToInt(24 * scale), new Color(0.86f, 0.87f, 0.92f));
        body.lineSpacing = 1.05f;
        LayoutHintTexts(step.rectTransform, title.rectTransform, body.rectTransform);

        var hint = root.AddComponent<TutorialHint>();
        var so = new SerializedObject(hint);
        so.FindProperty("group").objectReferenceValue = panel.GetComponent<CanvasGroup>();
        so.FindProperty("panel").objectReferenceValue = panelRect;
        so.FindProperty("stepText").objectReferenceValue = step;
        so.FindProperty("titleText").objectReferenceValue = title;
        so.FindProperty("bodyText").objectReferenceValue = body;
        so.ApplyModifiedPropertiesWithoutUndo();

        GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, path);
        Object.DestroyImmediate(root);
        return prefab;
    }

    public static GameObject EnsureMarkerPrefab(string path)
    {
        var existing = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        if (existing != null) return existing;

        Sprite arrow = AssetDatabase.LoadAllAssetsAtPath(ArrowSheet).OfType<Sprite>().OrderBy(s => s.name).FirstOrDefault();
        var root = new GameObject("TutorialMarker", typeof(SpriteRenderer));
        var renderer = root.GetComponent<SpriteRenderer>();
        renderer.sprite = arrow;
        renderer.sortingLayerName = "Effects";
        renderer.sortingOrder = 200; // 안개(Effects 100) 위에 보인다
        renderer.color = new Color(1f, 0.85f, 0.35f);
        root.transform.rotation = Quaternion.Euler(0f, 0f, -90f); // 오른쪽 화살표를 아래로 돌린다
        if (arrow != null)
        {
            float size = Mathf.Max(arrow.bounds.size.x, arrow.bounds.size.y);
            root.transform.localScale = Vector3.one * (0.7f / Mathf.Max(0.01f, size));
        }
        root.AddComponent<TutorialMarker>();
        GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, path);
        Object.DestroyImmediate(root);
        return prefab;
    }

    private static void ReadDialogueStyle(out Sprite frame, out Image.Type type, out Color color, out float multiplier)
    {
        frame = null;
        type = Image.Type.Sliced;
        color = new Color(0.08f, 0.07f, 0.12f, 0.92f);
        multiplier = 1f;

        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(QuestShopUiPrefab);
        DialogueBox box = prefab != null ? prefab.GetComponentInChildren<DialogueBox>(true) : null;
        if (box == null) return;
        var panel = new SerializedObject(box).FindProperty("panel").objectReferenceValue as GameObject;
        Image image = panel != null ? panel.GetComponent<Image>() : null;
        if (image == null) return;
        frame = image.sprite;
        type = image.type;
        color = image.color;
        multiplier = image.pixelsPerUnitMultiplier;
    }

    // 글자는 창 너비에 맞춰 늘어난다 (위쪽 가로 배치와 왼쪽 세로 배치를 모두 쓴다). 설명은 아래 끝까지 채운다
    public static void LayoutHintTexts(RectTransform step, RectTransform title, RectTransform body)
    {
        StretchTop(step, 16f, 34f);
        StretchTop(title, 50f, 52f);
        body.anchorMin = Vector2.zero;
        body.anchorMax = Vector2.one;
        body.pivot = new Vector2(0f, 1f);
        body.offsetMin = new Vector2(34f, 16f);
        body.offsetMax = new Vector2(-34f, -108f);
    }

    private static void StretchTop(RectTransform rect, float top, float height)
    {
        rect.anchorMin = new Vector2(0f, 1f);
        rect.anchorMax = new Vector2(1f, 1f);
        rect.pivot = new Vector2(0f, 1f);
        rect.offsetMin = new Vector2(34f, -top - height);
        rect.offsetMax = new Vector2(-34f, -top);
    }

    private static Text CreateText(Transform parent, string name, Font font, int size, Color color)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Text), typeof(Shadow));
        go.transform.SetParent(parent, false);
        var text = go.GetComponent<Text>();
        text.font = font;
        text.fontSize = size;
        text.color = color;
        text.alignment = TextAnchor.UpperLeft;
        text.horizontalOverflow = HorizontalWrapMode.Wrap;
        text.verticalOverflow = VerticalWrapMode.Overflow;
        text.raycastTarget = false;
        go.GetComponent<Shadow>().effectColor = new Color(0f, 0f, 0f, 0.6f);
        return text;
    }

    // ---------------------------------------------------------------- 기존 씬 연결

    private static string InstallTownGuide()
    {
        Scene scene = EditorSceneManager.OpenScene("Assets/Scenes/Town.unity", OpenSceneMode.Single);
        if (Object.FindAnyObjectByType<TownTutorialGuide>(FindObjectsInactive.Include) != null)
            return "Town: TownTutorial already exists (unchanged).";

        GameObject hintPrefab = EnsureHintPrefab(HintPrefabPath);
        GameObject markerPrefab = EnsureMarkerPrefab(MarkerPrefabPath);

        var root = new GameObject("TownTutorial");
        SceneManager.MoveGameObjectToScene(root, scene);
        var hint = (GameObject)PrefabUtility.InstantiatePrefab(hintPrefab, scene);
        var marker = (GameObject)PrefabUtility.InstantiatePrefab(markerPrefab, scene);
        marker.transform.SetParent(root.transform, false);
        var guide = root.AddComponent<TownTutorialGuide>();

        Grid grid = Object.FindAnyObjectByType<Grid>();
        Tilemap floor = grid.GetComponentsInChildren<Tilemap>(true).First(t => t.name == "Floor");
        Tilemap walls = grid.GetComponentsInChildren<Tilemap>(true).First(t => t.name == "Walls");
        ScenePortal[] portals = Object.FindObjectsByType<ScenePortal>(FindObjectsInactive.Include);
        ScenePortal forest = portals.FirstOrDefault(p => new SerializedObject(p).FindProperty("targetScene").stringValue == "SlimeForest");
        ScenePortal dungeon = portals.FirstOrDefault(p => p != forest);

        var so = new SerializedObject(guide);
        so.FindProperty("entitySpawner").objectReferenceValue = Object.FindAnyObjectByType<EntitySpawner>();
        so.FindProperty("questGiver").objectReferenceValue = Object.FindAnyObjectByType<QuestGiverNpc>();
        so.FindProperty("shopkeeper").objectReferenceValue = Object.FindAnyObjectByType<ShopkeeperNpc>();
        so.FindProperty("dialogueBox").objectReferenceValue = Object.FindAnyObjectByType<DialogueBox>(FindObjectsInactive.Include);
        so.FindProperty("shopWindow").objectReferenceValue = Object.FindAnyObjectByType<ShopWindow>(FindObjectsInactive.Include);
        so.FindProperty("hint").objectReferenceValue = hint.GetComponent<TutorialHint>();
        so.FindProperty("marker").objectReferenceValue = marker.GetComponent<TutorialMarker>();
        so.FindProperty("questAreaPortal").objectReferenceValue = forest != null ? forest.transform : null;
        so.FindProperty("dungeonPortal").objectReferenceValue = dungeon != null ? dungeon.transform : null;
        so.FindProperty("floor").objectReferenceValue = floor;
        so.FindProperty("walls").objectReferenceValue = walls;
        so.ApplyModifiedPropertiesWithoutUndo();

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        return $"Town: TownTutorial added (forest portal: {(forest != null ? forest.name : "none")}, dungeon portal: {(dungeon != null ? dungeon.name : "none")}).";
    }

    private static string SetMainMenuStart(string sceneName)
    {
        Scene scene = EditorSceneManager.OpenScene("Assets/Scenes/MainMenu.unity", OpenSceneMode.Single);
        MainMenuUI menu = Object.FindAnyObjectByType<MainMenuUI>(FindObjectsInactive.Include);
        if (menu == null) return "MainMenu: MainMenuUI not found.";
        var so = new SerializedObject(menu);
        SerializedProperty field = so.FindProperty("newGameSceneName");
        string before = field.stringValue;
        if (before == sceneName) return "MainMenu: already starts " + sceneName + ".";
        field.stringValue = sceneName;
        so.ApplyModifiedPropertiesWithoutUndo();
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        return $"MainMenu: New game scene {before} -> {sceneName}.";
    }

    private static string AddScenesToBuild(string[] paths)
    {
        var scenes = EditorBuildSettings.scenes.ToList();
        var added = new List<string>();
        foreach (string path in paths)
        {
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(path) == null || scenes.Any(s => s.path == path)) continue;
            scenes.Add(new EditorBuildSettingsScene(path, true));
            added.Add(System.IO.Path.GetFileNameWithoutExtension(path));
        }
        EditorBuildSettings.scenes = scenes.ToArray();
        return "Build Settings: added " + (added.Count > 0 ? string.Join(", ", added) : "nothing");
    }

    private static string AddMapCatalogEntries()
    {
        var catalog = AssetDatabase.LoadAssetAtPath<MapCatalog>(MapCatalogPath);
        if (catalog == null) return "MapCatalog not found.";
        var so = new SerializedObject(catalog);
        SerializedProperty entries = so.FindProperty("entries");

        SerializedProperty Existing(string scene)
        {
            for (int i = 0; i < entries.arraySize; i++)
                if (entries.GetArrayElementAtIndex(i).FindPropertyRelative("sceneName").stringValue == scene)
                    return entries.GetArrayElementAtIndex(i);
            return null;
        }

        // 아이콘·음악은 비슷한 기존 맵의 것을 그대로 쓴다
        SerializedProperty town = Existing("Town");
        SerializedProperty forest = Existing("SlimeForest");
        SerializedProperty dungeon = Existing("DungeonScene");
        SerializedProperty menu = Existing("MainMenu");
        var music = new Dictionary<string, AudioClip>
        {
            ["Shards"] = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/Music/01. The Shards.mp3"),
            ["Glace"] = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/Music/MainMenu-Glace du Nord.mp3"),
            ["Iron"] = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/Music/Dungeon-Beneath_the_Iron_Gate.mp3"),
            ["Forest"] = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/Music/SlimeForest-Curious Forest Path.mp3")
        };

        var added = new List<string>();
        void Add(string scene, string display, SerializedProperty iconFrom, int ground, AudioClip clip)
        {
            if (Existing(scene) != null) return;
            entries.arraySize++;
            SerializedProperty entry = entries.GetArrayElementAtIndex(entries.arraySize - 1);
            entry.FindPropertyRelative("sceneName").stringValue = scene;
            entry.FindPropertyRelative("displayName").stringValue = display;
            entry.FindPropertyRelative("icon").objectReferenceValue = iconFrom != null ? iconFrom.FindPropertyRelative("icon").objectReferenceValue : null;
            entry.FindPropertyRelative("ground").enumValueIndex = ground;
            entry.FindPropertyRelative("music").objectReferenceValue = clip;
            added.Add(scene);
        }

        AudioClip menuMusic = menu != null ? menu.FindPropertyRelative("music").objectReferenceValue as AudioClip : null;
        Add("StoryTrailer", "Prologue", null, 0, menuMusic);
        Add("Prologue_Warrior", "Sandstone Garrison", town, 1, music["Iron"]);
        Add("Prologue_Archer", "Hunter's Hollow", forest, 1, music["Forest"]);
        Add("Prologue_Mage", "Frostspire Retreat", town, 0, music["Glace"]);
        Add("Prologue_Rogue", "Shadowvein Mine", dungeon, 0, music["Shards"]);
        so.ApplyModifiedPropertiesWithoutUndo();
        AssetDatabase.SaveAssets();
        return "MapCatalog: added " + (added.Count > 0 ? string.Join(", ", added) : "nothing");
    }
}
