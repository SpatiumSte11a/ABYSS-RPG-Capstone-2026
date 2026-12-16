using System;
using System.IO;
using System.Linq;
using Abyss.UI;
using UnityEditor;
using UnityEngine;

public static class InstallQuestEnding
{
    [MenuItem("Abyss UI/Install Quest Ending")]
    public static void Install()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new Exception("Exit Play Mode first.");
        const string path = "Assets/Prefabs/UI/QuestShopUI.prefab";
        var root = PrefabUtility.LoadPrefabContents(path);
        try
        {
            if (root.GetComponentInChildren<QuestEndingScreen>(true) == null)
            {
                var canvas = root.GetComponentInChildren<Canvas>(true);
                if (canvas == null) throw new Exception("Quest UI Canvas missing.");
                var host = new GameObject("Quest Ending", typeof(RectTransform), typeof(QuestEndingScreen));
                host.transform.SetParent(canvas.transform, false);
                Stretch((RectTransform)host.transform);
                var screen = host.GetComponent<QuestEndingScreen>();
                var overlay = Box("Ending Overlay", host.transform, Vector2.zero, Vector2.zero, null);
                Stretch(overlay.rectTransform);
                overlay.color = new Color(0.02f, 0.015f, 0.045f, 0.92f);
                var topCanvas = overlay.gameObject.AddComponent<Canvas>();
                topCanvas.overrideSorting = true;
                topCanvas.sortingOrder = 500;
                overlay.gameObject.AddComponent<UnityEngine.UI.GraphicRaycaster>();
                var frameSprite = Sprite("Assets/Art/MainMenu/Source/MM_Frame.png");
                var buttonSprite = Sprite("Assets/Art/MainMenu/Source/MM_Button.png");
                var frame = Box("Frame", overlay.transform, Vector2.zero, new Vector2(640, 420), frameSprite);
                Label("Title", frame.transform, "VICTORY", new Vector2(0, 124), new Vector2(560, 64), 42);
                Label("Story", frame.transform, "The final threat has fallen.\nYour journey continues beyond this victory.", new Vector2(0, 34), new Vector2(560, 90), 22);
                var reward = Label("Reward", frame.transform, "Reward received", new Vector2(0, -44), new Vector2(560, 40), 18);
                var main = Button("MAIN MENU", frame.transform, new Vector2(-145, -128), buttonSprite);
                var resume = Button("CONTINUE", frame.transform, new Vector2(145, -128), buttonSprite);
                var so = new SerializedObject(screen);
                so.FindProperty("panel").objectReferenceValue = overlay.gameObject;
                so.FindProperty("continueButton").objectReferenceValue = resume;
                so.FindProperty("mainMenuButton").objectReferenceValue = main;
                so.FindProperty("rewardText").objectReferenceValue = reward;
                so.ApplyModifiedPropertiesWithoutUndo();
                overlay.gameObject.SetActive(false);
                PrefabUtility.SaveAsPrefabAsset(root, path);
            }
        }
        finally { PrefabUtility.UnloadPrefabContents(root); }
        // 마지막 퀘스트(4층 드래곤 우두머리 사냥) 보상 때 엔딩이 뜬다
        var quest = AssetDatabase.LoadAssetAtPath<QuestData>("Assets/GameData/Quests/DesertBossHunt.asset");
        quest.showEndingOnReward = true;
        EditorUtility.SetDirty(quest);
        AssetDatabase.SaveAssets();
        Validate();
    }

    [MenuItem("Abyss UI/Validate Quest Ending")]
    public static void Validate()
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/UI/QuestShopUI.prefab");
        var screen = prefab.GetComponentInChildren<QuestEndingScreen>(true);
        if (screen == null) throw new Exception("Ending screen missing.");
        var so = new SerializedObject(screen);
        foreach (string field in new[] { "panel", "continueButton", "mainMenuButton", "rewardText" })
            if (so.FindProperty(field).objectReferenceValue == null) throw new Exception("Missing ending reference: " + field);
        var panel = (GameObject)so.FindProperty("panel").objectReferenceValue;
        if (panel.activeSelf || panel.GetComponentsInChildren<UnityEngine.UI.Button>(true).Length != 2) throw new Exception("Ending visibility/buttons.");
        foreach (string name in new[] { "SlimeCleanup", "GoblinBossHunt", "SkeletonBossHunt", "GolemBossHunt", "DesertBossHunt" })
        {
            var q = AssetDatabase.LoadAssetAtPath<QuestData>("Assets/GameData/Quests/" + name + ".asset");
            if (q.showEndingOnReward != (name == "DesertBossHunt")) throw new Exception("Incorrect ending quest: " + name);
        }
        if (!EditorBuildSettings.scenes.Any(s => s.enabled && Path.GetFileNameWithoutExtension(s.path) == "MainMenu")) throw new Exception("MainMenu not in build scenes.");
        BossQuestChainChecks.Run();
        ValidateContinue(prefab);
        Debug.Log("PASS: ending references, hidden modal, two buttons, final quest only, main menu scene, and quest-chain regression checks.");
    }

    private static void ValidateContinue(GameObject prefab)
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode || PlayerInputLock.IsLocked)
            throw new Exception("Run ending checks outside Play Mode with no input lock.");
        var scene = UnityEditor.SceneManagement.EditorSceneManager.NewPreviewScene();
        float time = Time.timeScale;
        GameObject instance = null;
        try
        {
            instance = UnityEngine.Object.Instantiate(prefab);
            UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(instance, scene);
            var screen = instance.GetComponentInChildren<QuestEndingScreen>(true);
            typeof(QuestEndingScreen).GetMethod("Awake", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).Invoke(screen, null);
            var quest = AssetDatabase.LoadAssetAtPath<QuestData>("Assets/GameData/Quests/DesertBossHunt.asset");
            if (!QuestEndingScreen.Show(null, quest) || !QuestEndingScreen.IsOpen || Time.timeScale != 0f)
                throw new Exception("Ending did not open and pause.");
            var button = (UnityEngine.UI.Button)new SerializedObject(screen).FindProperty("continueButton").objectReferenceValue;
            button.onClick.Invoke();
            if (QuestEndingScreen.IsOpen || Time.timeScale != time || PlayerInputLock.IsLocked)
                throw new Exception("Continue did not restore the game.");
        }
        finally
        {
            if (instance != null) UnityEngine.Object.DestroyImmediate(instance);
            UnityEditor.SceneManagement.EditorSceneManager.ClosePreviewScene(scene);
            Time.timeScale = time;
        }
    }

    private static Sprite Sprite(string path) => AssetDatabase.LoadAllAssetsAtPath(path).OfType<Sprite>().First();
    private static void Stretch(RectTransform r) { r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one; r.offsetMin = r.offsetMax = Vector2.zero; }
    private static UnityEngine.UI.Image Box(string name, Transform parent, Vector2 pos, Vector2 size, Sprite sprite)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(UnityEngine.UI.Image));
        go.transform.SetParent(parent, false);
        var r = (RectTransform)go.transform;
        r.anchorMin = r.anchorMax = r.pivot = new Vector2(0.5f, 0.5f);
        r.anchoredPosition = pos; r.sizeDelta = size;
        var image = go.GetComponent<UnityEngine.UI.Image>();
        image.sprite = sprite;
        if (sprite != null) { image.type = UnityEngine.UI.Image.Type.Sliced; image.pixelsPerUnitMultiplier = 1f / 3f; }
        return image;
    }
    private static UnityEngine.UI.Text Label(string name, Transform parent, string text, Vector2 pos, Vector2 size, int fontSize)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(UnityEngine.UI.Text));
        go.transform.SetParent(parent, false);
        var r = (RectTransform)go.transform;
        r.anchorMin = r.anchorMax = new Vector2(0.5f, 0.5f); r.anchoredPosition = pos; r.sizeDelta = size;
        var label = go.GetComponent<UnityEngine.UI.Text>();
        label.font = UIFontTools.LoadOrCreateTheme().Resolve();
        label.text = text; label.fontSize = fontSize; label.alignment = TextAnchor.MiddleCenter;
        label.color = new Color(0.92f, 0.81f, 0.70f); label.raycastTarget = false;
        return label;
    }
    private static UnityEngine.UI.Button Button(string name, Transform parent, Vector2 pos, Sprite sprite)
    {
        var image = Box(name, parent, pos, new Vector2(250, 58), sprite);
        var button = image.gameObject.AddComponent<UnityEngine.UI.Button>(); button.targetGraphic = image;
        var colors = button.colors; colors.highlightedColor = new Color(1f, 0.88f, 0.63f); colors.pressedColor = new Color(0.65f, 0.55f, 0.44f); button.colors = colors;
        Label("Label", image.transform, name, Vector2.zero, new Vector2(230, 50), 22);
        return button;
    }
}
