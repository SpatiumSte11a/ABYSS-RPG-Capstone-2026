using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

// 편집 모드에서 실제 퀘스트 데이터, 보스 ID, 선행 조건 및 저장 복원을 검사한다.
public static class BossQuestChainChecks
{
    private static string Request => Path.GetFullPath(Path.Combine(Application.dataPath, "../Temp/BossQuestChain.request"));
    private static string Result => Path.GetFullPath(Path.Combine(Application.dataPath, "../Temp/BossQuestChain.result.txt"));
    [InitializeOnLoadMethod] private static void OnReload()
    {
        if (File.Exists(Request)) EditorApplication.delayCall += RunRequested;
    }
    private static void RunRequested()
    {
        if (EditorApplication.isCompiling || EditorApplication.isUpdating) { EditorApplication.delayCall += RunRequested; return; }
        if (!EditorApplication.isPlayingOrWillChangePlaymode && File.Exists(Request)) Run();
    }
    private static void Check(bool value, string message) { if (!value) throw new Exception("Boss quest check: " + message); }
    [MenuItem("Abyss UI/Validate Boss Quest Chain")]
    public static void Run()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Exit Play Mode first.");
        var saved = QuestLog.Capture();
        Scene preview = EditorSceneManager.NewPreviewScene();
        GameObject root = null;
        try
        {
            QuestData slime = AssetDatabase.LoadAssetAtPath<QuestData>("Assets/GameData/Quests/SlimeCleanup.asset");
            QuestData goblin = AssetDatabase.LoadAssetAtPath<QuestData>("Assets/GameData/Quests/GoblinBossHunt.asset");
            QuestData skeleton = AssetDatabase.LoadAssetAtPath<QuestData>("Assets/GameData/Quests/SkeletonBossHunt.asset");
            QuestData desert = AssetDatabase.LoadAssetAtPath<QuestData>("Assets/GameData/Quests/DesertBossHunt.asset");
            QuestData golem = AssetDatabase.LoadAssetAtPath<QuestData>("Assets/GameData/Quests/GolemBossHunt.asset");
            Check(slime != null && goblin != null && skeleton != null && golem != null && desert != null, "quest imports");
            Check(slime.nextQuest == goblin && goblin.prerequisite == slime && goblin.nextQuest == skeleton && skeleton.prerequisite == goblin && skeleton.nextQuest == golem && golem.prerequisite == skeleton && golem.nextQuest == desert && desert.prerequisite == golem && desert.nextQuest == null, "chain links");
            var golemPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Enemies/Golems/Golem2.prefab");
            var golemId = golemPrefab.GetComponent<EnemyQuestId>();
            Check(golemId != null && golemId.EnemyId == golem.objectives[0].targetId && golem.returnToNpc && !golem.showEndingOnReward, "golem boss ID and report");
            Check(goblin.returnToNpc && skeleton.returnToNpc && goblin.objectives.Length == 1 && skeleton.objectives.Length == 1, "NPC report and single boss objectives");
            Check(goblin.objectives[0].requiredAmount == 1 && skeleton.objectives[0].requiredAmount == 1, "one boss required");
            foreach (var pair in new[] { ("Assets/Prefabs/Enemies/Goblins/Gob5.prefab", goblin), ("Assets/Prefabs/Enemies/Skeletons/Necromancer.prefab", skeleton) })
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(pair.Item1);
                var id = prefab.GetComponent<EnemyQuestId>();
                Check(id != null && id.EnemyId == pair.Item2.objectives[0].targetId, "boss ID " + pair.Item1);
                Check(new SerializedObject(id).FindProperty("stats").objectReferenceValue == prefab.GetComponent<UnitStats>(), "boss death signal " + pair.Item1);
            }
            var catalog = AssetDatabase.LoadAssetAtPath<PlayerSaveCatalog>("Assets/GameData/PlayerSaveCatalog.asset");
            foreach (QuestData quest in new[] { slime, goblin, skeleton, golem, desert })
            {
                Check(catalog.TryGetId(quest, out string id) && catalog.TryGet(id, out QuestData restored) && restored == quest, "save catalog " + quest.name);
            }
            QuestLog.Restore(Array.Empty<QuestState>());
            root = new GameObject("Quest chain validation");
            root.SetActive(false);
            SceneManager.MoveGameObjectToScene(root, preview);
            var player = root.AddComponent<PlayerQuests>();
            var npc = root.AddComponent<QuestGiverNpc>();
            var npcData = new SerializedObject(npc);
            npcData.FindProperty("quest").objectReferenceValue = slime;
            npcData.ApplyModifiedPropertiesWithoutUndo();
            Check(npc.Quest == slime, "NPC starts with slime quest");
            Check(!player.Accept(goblin) && QuestLog.Accept(skeleton) == null, "future quests blocked through both acceptance APIs");
            QuestLog.RecordKill("goblin_boss");
            Check(player.Accept(slime), "first quest available");
            for (int i = 0; i < 4; i++) QuestLog.RecordKill("slime");
            Check(!player.Accept(goblin) && npc.Quest == slime, "slime progress incomplete");
            QuestLog.RecordKill("slime");
            Check(QuestLog.GetStatus(slime) == QuestStatus.ReadyToTurnIn && !player.Accept(goblin), "report required before next acceptance");
            Check(QuestLog.TryMarkRewardClaimed(QuestLog.Find(slime)), "slime report accepted");
            Check(npc.Quest == goblin && player.Accept(goblin), "NPC offers goblin after slime reward");
            Check(QuestLog.Find(goblin).AmountOf(0) == 0, "kills before acceptance are not credited");
            QuestLog.RecordKill("goblin");
            Check(!QuestLog.Find(goblin).IsCompleted, "normal goblins do not complete boss quest");
            QuestLog.RecordKill(goblin.objectives[0].targetId);
            Check(QuestLog.GetStatus(goblin) == QuestStatus.ReadyToTurnIn && !player.Accept(skeleton), "goblin must be reported");
            Check(QuestLog.TryMarkRewardClaimed(QuestLog.Find(goblin)), "goblin reward claim");
            var snapshot = QuestLog.Capture();
            QuestLog.Restore(snapshot);
            Check(npc.Quest == skeleton && QuestLog.CanAccept(skeleton, out _), "save/restore preserves unlocks");
            Check(player.Accept(skeleton), "skeleton quest available");
            QuestLog.RecordKill("skeleton");
            QuestLog.RecordKill("skeleton_general");
            Check(!QuestLog.Find(skeleton).IsCompleted, "ordinary skeletons do not count");
            QuestLog.RecordKill(skeleton.objectives[0].targetId);
            QuestLog.RecordKill(skeleton.objectives[0].targetId);
            Check(QuestLog.Find(skeleton).AmountOf(0) == 1 && QuestLog.GetStatus(skeleton) == QuestStatus.ReadyToTurnIn, "single boss objective capped");
            Check(QuestLog.TryMarkRewardClaimed(QuestLog.Find(skeleton)) && !QuestLog.TryMarkRewardClaimed(QuestLog.Find(skeleton)), "reward claimed once");
            Check(npc.Quest == golem && QuestLog.CanAccept(golem, out _) && !player.Accept(desert) && player.Accept(golem), "NPC offers the golem quest after the skeleton reward");
            QuestLog.RecordKill("golem");
            Check(!QuestLog.Find(golem).IsCompleted, "ordinary golems do not count");
            QuestLog.RecordKill(golem.objectives[0].targetId);
            Check(QuestLog.GetStatus(golem) == QuestStatus.ReadyToTurnIn && !player.Accept(desert), "golem must be reported");
            Check(QuestLog.TryMarkRewardClaimed(QuestLog.Find(golem)), "golem reward claim");
            Check(npc.Quest == desert && QuestLog.CanAccept(desert, out _) && player.Accept(desert), "NPC offers the desert dragon quest after the golem reward");
            QuestLog.RecordKill("dragon");
            Check(!QuestLog.Find(desert).IsCompleted, "ordinary dragons do not count");
            QuestLog.RecordKill(desert.objectives[0].targetId);
            Check(QuestLog.GetStatus(desert) == QuestStatus.ReadyToTurnIn && QuestLog.TryMarkRewardClaimed(QuestLog.Find(desert)), "dragon boss completes the desert quest");
            Check(npc.Quest == desert && QuestLog.GetStatus(desert) == QuestStatus.Completed, "chain ends cleanly");
            string message = "PASS: boss quest chain, NPC progression, acceptance gates, boss IDs, duplicate reward prevention, save catalog and snapshot restore.";
            File.WriteAllText(Result, message);
            Debug.Log(message);
        }
        catch (Exception error)
        {
            File.WriteAllText(Result, "FAIL: " + error);
            Debug.LogException(error);
        }
        finally
        {
            QuestLog.Restore(saved);
            if (root != null) UnityEngine.Object.DestroyImmediate(root);
            EditorSceneManager.ClosePreviewScene(preview);
            if (File.Exists(Request)) File.Delete(Request);
        }
    }
}
