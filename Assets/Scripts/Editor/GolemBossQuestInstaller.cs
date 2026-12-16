using UnityEditor;
using UnityEngine;

// 마렌 장로 퀘스트 사슬에 3층 골렘 보스 사냥을 끼워 넣는다: 슬라임 → 고블린(1층) → 해골(2층) → 골렘(3층) → 드래곤(4층, 엔딩).
// 골렘 보스 프리팹에 처치 ID(golem_boss)를 붙이고, 퀘스트 에셋을 만들고, 저장 카탈로그를 다시 채운다.
// 여러 번 실행해도 같은 에셋(GUID)을 고쳐 쓰므로 안전하다.
public static class GolemBossQuestInstaller
{
    private const string QuestFolder = "Assets/GameData/Quests";
    private const string GolemBossPrefab = "Assets/Prefabs/Enemies/Golems/Golem2.prefab";
    private const string GolemBossId = "golem_boss";

    [MenuItem("AbyssRPG/Quests/Install Golem Boss Quest")]
    public static void Install()
    {
        QuestData skeleton = Load("SkeletonBossHunt");
        QuestData desert = Load("DesertBossHunt");
        if (skeleton == null || desert == null)
        {
            Debug.LogError("Golem quest: SkeletonBossHunt / DesertBossHunt asset missing.");
            return;
        }

        AddKillId();

        string path = QuestFolder + "/GolemBossHunt.asset";
        QuestData golem = AssetDatabase.LoadAssetAtPath<QuestData>(path);
        if (golem == null)
        {
            golem = ScriptableObject.CreateInstance<QuestData>();
            AssetDatabase.CreateAsset(golem, path);
        }
        golem.questId = "golem_boss_hunt";
        golem.displayName = "Golem Boss Hunt";
        golem.description = "Defeat the stone golem guarding the Golem Ruins on the third dungeon floor and report to Village Chief DEV Hyeongwoo.";
        golem.objectives = new[]
        {
            new QuestObjective { type = QuestObjectiveType.KillEnemy, targetId = GolemBossId, requiredAmount = 1, description = "Defeat the golem boss" }
        };
        golem.prerequisite = skeleton;
        golem.nextQuest = desert;
        golem.showEndingOnReward = false;
        golem.experience = 1250;
        golem.gold = 320;
        golem.items = System.Array.Empty<QuestItemReward>();
        golem.returnToNpc = true;
        golem.offerText = "Below the crypt lies an icy ruin where stone golems never sleep. Their massive guardian must be stopped before it wakes the whole dungeon.";
        golem.inProgressText = "Defeat the golem boss on the third dungeon floor, then return to me.";
        golem.readyText = "The guardian has crumbled! The ruins fall silent at last.";
        golem.completedText = "The golem is gone. But a scorching heat rises from the floor below.";
        EditorUtility.SetDirty(golem);

        skeleton.nextQuest = golem;
        skeleton.showEndingOnReward = false;
        skeleton.completedText = "The necromancer is gone. But something colder stirs on the floor below.";
        EditorUtility.SetDirty(skeleton);

        desert.prerequisite = golem;
        desert.description = "Defeat the great dragon ruling the Lizard & Dragon Desert on the fourth dungeon floor and report to Village Chief DEV Hyeongwoo.";
        desert.completedText = "All four dungeon rulers have fallen. The village owes you everything, hero.";
        desert.showEndingOnReward = true;
        EditorUtility.SetDirty(desert);

        AssetDatabase.SaveAssets();
        PlayerSaveCatalogBuilder.Rebuild();
        Debug.Log("Golem quest installed: skeleton -> golem -> desert (ending on desert).");
    }

    private static QuestData Load(string name) =>
        AssetDatabase.LoadAssetAtPath<QuestData>(QuestFolder + "/" + name + ".asset");

    private static void AddKillId()
    {
        GameObject root = PrefabUtility.LoadPrefabContents(GolemBossPrefab);
        try
        {
            if (!root.TryGetComponent(out EnemyQuestId id)) id = root.AddComponent<EnemyQuestId>();
            SerializedObject data = new SerializedObject(id);
            data.FindProperty("enemyId").stringValue = GolemBossId;
            data.FindProperty("stats").objectReferenceValue = root.GetComponent<UnitStats>();
            data.ApplyModifiedPropertiesWithoutUndo();
            PrefabUtility.SaveAsPrefabAsset(root, GolemBossPrefab);
        }
        finally { PrefabUtility.UnloadPrefabContents(root); }
    }
}
