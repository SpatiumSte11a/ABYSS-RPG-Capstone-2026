using System;
using System.Collections.Generic;
using UnityEngine;

public enum QuestObjectiveType { KillEnemy, CollectItem, ReachDestination }

[Serializable]
public sealed class QuestObjective
{
    public QuestObjectiveType type;
    [Tooltip("KillEnemy: 적 프리팹 EnemyQuestId의 Enemy Id. ReachDestination: QuestDestination의 Destination Id")]
    public string targetId;
    [Tooltip("CollectItem: 모을 아이템")]
    public ItemData item;
    [Min(1)] public int requiredAmount = 1;
    [Tooltip("퀘스트창에 보일 문장. 비워 두면 종류와 대상으로 만든다")]
    public string description;

    public string Text
    {
        get
        {
            if (!string.IsNullOrWhiteSpace(description)) return description;
            switch (type)
            {
                case QuestObjectiveType.KillEnemy: return "Defeat " + targetId;
                case QuestObjectiveType.CollectItem: return "Collect " + (item != null ? item.DisplayName : "item");
                default: return "Reach " + targetId;
            }
        }
    }
}

[Serializable]
public struct QuestItemReward
{
    public ItemData item;
    [Min(1)] public int count;
}

// 퀘스트 정의만 담는 공유 에셋. 진행도·완료·보상 수령 여부는 QuestLog(게임 실행 동안 유지되는 진행 목록)에 있다.
// 던전 퀘스트와 마을 NPC 퀘스트가 모두 이 에셋을 쓴다. 실행 중에 이 에셋의 값을 바꾸지 않는다.
[CreateAssetMenu(menuName = "AbyssRPG/Quest", fileName = "NewQuest")]
public sealed class QuestData : ScriptableObject
{
    public string questId;
    public string displayName = "New Quest";
    [TextArea] public string description;
    public QuestObjective[] objectives = Array.Empty<QuestObjective>();

    [Header("Quest Chain")]
    [Tooltip("이 퀘스트를 완료하고 보상까지 받아야 수락할 수 있다")]
    public QuestData prerequisite;
    [Tooltip("이 퀘스트를 보고한 뒤 같은 NPC가 제시할 다음 퀘스트")]
    public QuestData nextQuest;
    public bool showEndingOnReward;

    [Header("Rewards")]
    [Min(0)] public int experience;
    public QuestItemReward[] items = Array.Empty<QuestItemReward>();
    [Min(0)] public int gold;

    [Header("Quest Giver NPC")]
    [Tooltip("체크하면 J 창에서는 보상을 받을 수 없고, 퀘스트를 준 NPC에게 돌아가 보고해야 받는다")]
    public bool returnToNpc;
    [TextArea(2, 4)] public string offerText;
    [TextArea(2, 4)] public string inProgressText;
    [TextArea(2, 4)] public string readyText;
    [TextArea(2, 4)] public string completedText;

    // 보상 목록 문구. 보상이 없으면 "None"
    public string RewardText(string separator)
    {
        var parts = new List<string>();
        if (experience > 0) parts.Add(experience + " XP");
        if (gold > 0) parts.Add(gold + " Gold");
        foreach (QuestItemReward reward in items)
        {
            if (reward.item != null) parts.Add(reward.item.DisplayName + " x" + reward.count);
        }
        return parts.Count > 0 ? string.Join(separator, parts) : "None";
    }
}
