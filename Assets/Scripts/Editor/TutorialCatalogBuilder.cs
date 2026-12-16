using System.Collections.Generic;
using Abyss.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// 메뉴 AbyssRPG > Tutorial > Rebuild Tutorial Catalog.
// 프롤로그 맵 4개, Town, 던전 1층 씬의 튜토리얼 컴포넌트에서 안내 문구를 읽어 TutorialCatalog 에셋을 다시 만든다.
// 씬은 읽기만 하고 저장하지 않는다. 실행이 끝나면 원래 열려 있던 씬으로 돌아간다.
// {mentor} {weapon} {class} {quest} {giver} {shop} {gold} 같은 자리는 실제 게임에서 처음 볼 때의 값으로 채운다.
public static class TutorialCatalogBuilder
{
    private const string CatalogPath = "Assets/Data/Tutorial/TutorialCatalog.asset";
    private const string StoryTrailerScene = "Assets/Scenes/StoryTrailer.unity";
    private const string TownScene = "Assets/Scenes/Town.unity";
    private const string DungeonFloor1Scene = "Assets/Scenes/Dungeons Floor/DungeonFloor01_Goblins.unity";

    [MenuItem("AbyssRPG/Tutorial/Rebuild Tutorial Catalog")]
    public static void RebuildFromMenu()
    {
        if (EditorApplication.isPlaying)
        {
            Debug.LogWarning("Stop Play Mode before rebuilding the tutorial catalog.");
            return;
        }
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            return;
        Debug.Log(Rebuild());
    }

    public static string Rebuild()
    {
        SceneSetup[] openScenes = EditorSceneManager.GetSceneManagerSetup();
        try
        {
            List<TutorialCatalog.ClassCards> prologue = new List<TutorialCatalog.ClassCards>();
            foreach (KeyValuePair<SkillClass, string> entry in PrologueScenes())
                prologue.Add(new TutorialCatalog.ClassCards { classId = entry.Key, cards = ReadPrologue(entry.Value, entry.Key) });

            List<TutorialJournal.Card> common = new List<TutorialJournal.Card>();
            common.AddRange(ReadTown());
            common.AddRange(ReadDungeonFloor1());

            TutorialCatalog catalog = LoadOrCreateCatalog();
            catalog.Replace(prologue, common);
            EditorUtility.SetDirty(catalog);
            AssetDatabase.SaveAssets();

            string summary = "Tutorial catalog rebuilt: common " + common.Count;
            foreach (TutorialCatalog.ClassCards cards in prologue)
                summary += ", " + cards.classId + " " + cards.cards.Count;
            return summary;
        }
        finally
        {
            if (openScenes.Length > 0)
                EditorSceneManager.RestoreSceneManagerSetup(openScenes);
        }
    }

    // StoryTrailer의 직업별 이야기에 적힌 프롤로그 씬 (직업 → 씬 경로)
    private static Dictionary<SkillClass, string> PrologueScenes()
    {
        var result = new Dictionary<SkillClass, string>();
        EditorSceneManager.OpenScene(StoryTrailerScene, OpenSceneMode.Single);
        Abyss.UI.StoryTrailer trailer = Object.FindAnyObjectByType<Abyss.UI.StoryTrailer>(FindObjectsInactive.Include);
        if (trailer == null) return result;

        SerializedProperty stories = new SerializedObject(trailer).FindProperty("classStories");
        for (int i = 0; i < stories.arraySize; i++)
        {
            SerializedProperty story = stories.GetArrayElementAtIndex(i);
            SkillClass classId = (SkillClass)story.FindPropertyRelative("classId").intValue;
            string sceneName = story.FindPropertyRelative("prologueScene").stringValue;
            string path = FindScenePath(sceneName);
            if (path != null)
                result[classId] = path;
        }
        return result;
    }

    private static List<TutorialJournal.Card> ReadPrologue(string scenePath, SkillClass classId)
    {
        var cards = new List<TutorialJournal.Card>();
        EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
        PrologueTutorial tutorial = Object.FindAnyObjectByType<PrologueTutorial>(FindObjectsInactive.Include);
        if (tutorial == null) return cards;

        PlayerClassDefinition definition = FindClass(classId);
        TutorialMentorNpc mentor = Object.FindAnyObjectByType<TutorialMentorNpc>(FindObjectsInactive.Include);
        var values = new Dictionary<string, string>
        {
            { "{mentor}", mentor != null ? mentor.NpcName : "your mentor" },
            { "{weapon}", definition != null && definition.startingWeapon != null ? definition.startingWeapon.DisplayName : "weapon" },
            { "{class}", definition != null ? definition.displayName : classId.ToString() },
            { "{points}", "1" }, // 프롤로그는 이 단계 전에 레벨 2로 올려 준다
            { "{key}", "1" }
        };

        SerializedProperty steps = new SerializedObject(tutorial).FindProperty("steps");
        for (int i = 0; i < steps.arraySize; i++)
        {
            SerializedProperty step = steps.GetArrayElementAtIndex(i);
            cards.Add(Card("STEP " + (i + 1) + " / " + steps.arraySize,
                Fill(step.FindPropertyRelative("title").stringValue, values),
                Fill(step.FindPropertyRelative("body").stringValue, values)));
        }
        return cards;
    }

    // 마을 안내는 실제로 나오는 순서대로 넣는다
    private static List<TutorialJournal.Card> ReadTown()
    {
        var cards = new List<TutorialJournal.Card>();
        EditorSceneManager.OpenScene(TownScene, OpenSceneMode.Single);
        TownTutorialGuide guide = Object.FindAnyObjectByType<TownTutorialGuide>(FindObjectsInactive.Include);
        if (guide == null) return cards;

        SerializedObject so = new SerializedObject(guide);
        QuestGiverNpc giver = so.FindProperty("questGiver").objectReferenceValue as QuestGiverNpc;
        ShopkeeperNpc shop = so.FindProperty("shopkeeper").objectReferenceValue as ShopkeeperNpc;
        ShopkeeperNpc smith = so.FindProperty("blacksmith").objectReferenceValue as ShopkeeperNpc;
        QuestData quest = giver != null ? giver.Quest : null;
        var values = new Dictionary<string, string>
        {
            { "{quest}", quest != null ? quest.displayName : "Quest" },
            { "{giver}", giver != null ? giver.NpcName : "the quest giver" },
            { "{shop}", shop != null ? shop.NpcName : "the merchant" },
            { "{smith}", smith != null ? smith.NpcName : "the Blacksmith" },
            // 첫 퀘스트 보상을 받은 직후의 골드 (시작 골드 + 보상)
            { "{gold}", (PlayerGold.StartingGold + (quest != null ? quest.gold : 0)).ToString() }
        };

        string[] order = { "accept", "hunt", "report", "gold", "shop", "equip", "artisan", "save", "done", "story" };
        foreach (string key in order)
            cards.Add(Card("TOWN GUIDE",
                Fill(so.FindProperty(key + "Title").stringValue, values),
                Fill(so.FindProperty(key + "Body").stringValue, values)));
        return cards;
    }

    private static List<TutorialJournal.Card> ReadDungeonFloor1()
    {
        var cards = new List<TutorialJournal.Card>();
        EditorSceneManager.OpenScene(DungeonFloor1Scene, OpenSceneMode.Single);

        DungeonTrapTutorial trap = Object.FindAnyObjectByType<DungeonTrapTutorial>(FindObjectsInactive.Include);
        if (trap != null)
        {
            SerializedObject so = new SerializedObject(trap);
            cards.Add(Card(string.Empty, so.FindProperty("hintTitle").stringValue, so.FindProperty("hintBody").stringValue));
        }

        DungeonLootTutorial loot = Object.FindAnyObjectByType<DungeonLootTutorial>(FindObjectsInactive.Include);
        if (loot != null)
        {
            SerializedObject so = new SerializedObject(loot);
            foreach (string key in new[] { "break", "open", "summary" })
                cards.Add(Card("DUNGEON GUIDE", so.FindProperty(key + "Title").stringValue, so.FindProperty(key + "Body").stringValue));
        }
        return cards;
    }

    // 씬이 Scenes 아래 하위 폴더(Prologues 등)로 옮겨져도 이름으로 찾는다
    private static string FindScenePath(string sceneName)
    {
        foreach (string guid in AssetDatabase.FindAssets(sceneName + " t:Scene"))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            if (System.IO.Path.GetFileNameWithoutExtension(path) == sceneName) return path;
        }
        return null;
    }

    private static PlayerClassDefinition FindClass(SkillClass classId)
    {
        foreach (string guid in AssetDatabase.FindAssets("t:PlayerClassDefinition"))
        {
            var definition = AssetDatabase.LoadAssetAtPath<PlayerClassDefinition>(AssetDatabase.GUIDToAssetPath(guid));
            if (definition != null && definition.classId == classId) return definition;
        }
        return null;
    }

    private static TutorialCatalog LoadOrCreateCatalog()
    {
        TutorialCatalog catalog = AssetDatabase.LoadAssetAtPath<TutorialCatalog>(CatalogPath);
        if (catalog != null) return catalog;

        if (!AssetDatabase.IsValidFolder("Assets/Data/Tutorial"))
            AssetDatabase.CreateFolder("Assets/Data", "Tutorial");
        catalog = ScriptableObject.CreateInstance<TutorialCatalog>();
        AssetDatabase.CreateAsset(catalog, CatalogPath);
        return catalog;
    }

    private static string Fill(string text, Dictionary<string, string> values)
    {
        if (string.IsNullOrEmpty(text)) return string.Empty;
        foreach (KeyValuePair<string, string> value in values)
            text = text.Replace(value.Key, value.Value);
        return text;
    }

    private static TutorialJournal.Card Card(string step, string title, string body)
    {
        return new TutorialJournal.Card { step = step, title = title, body = body };
    }
}
