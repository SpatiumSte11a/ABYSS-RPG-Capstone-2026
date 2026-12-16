using System;
using System.Collections.Generic;
using UnityEngine;

// 플레이어 쪽 퀘스트 연결. 진행도는 플레이어가 아니라 QuestLog(하나뿐인 진행 목록)에 있어서,
// 씬을 옮기거나 플레이어가 새로 생겨도 그대로 이어진다. 이 컴포넌트는 플레이어 정보가 필요한 일만 맡는다.
//  - 아이템 수집: 이 플레이어 가방이 바뀔 때(그리고 켜질 때·퀘스트를 받을 때) 현재 보유 수량으로 다시 센다
//  - 목적지 도달: 플레이어 칸이 바뀔 때 QuestDestination 범위에 들어왔는지 확인한다
//  - 보상: CanClaim/TryClaim이 이 플레이어의 성장·가방과 PlayerGold로 지급한다. J 창과 NPC가 같은 메서드를 쓴다
// 적 처치는 EnemyQuestId가 QuestLog에 직접 알린다.
public sealed class PlayerQuests : MonoBehaviour
{
    [SerializeField] private PlayerController player;
    [SerializeField] private PlayerInventory inventory;
    [SerializeField] private PlayerProgression progression;

    private Vector3Int lastCell;
    private bool hasLastCell;

    // QuestLog의 이벤트를 그대로 연결한다 (플레이어가 바뀌어도 같은 목록의 이벤트)
    public event Action Changed
    {
        add => QuestLog.Changed += value;
        remove => QuestLog.Changed -= value;
    }

    public event Action<string> Notice
    {
        add => QuestLog.Notice += value;
        remove => QuestLog.Notice -= value;
    }

    public IReadOnlyList<QuestProgress> Quests => QuestLog.Quests;

    private void OnEnable()
    {
        if (inventory != null) inventory.Changed += OnInventoryChanged;
        hasLastCell = false; // 새 플레이어는 다음 Update에서 지금 칸을 한 번 확인한다
        OnInventoryChanged();
    }

    private void OnDisable()
    {
        if (inventory != null) inventory.Changed -= OnInventoryChanged;
    }

    private void Update()
    {
        if (player == null) return;
        Vector3Int cell = player.CurrentCell;
        if (hasLastCell && cell == lastCell) return;
        hasLastCell = true;
        lastCell = cell;
        CheckDestinations(cell);
    }

    // 퀘스트를 받는다. 같은 퀘스트(같은 에셋 또는 같은 questId)는 두 번 받지 않는다.
    public bool Accept(QuestData quest)
    {
        if (QuestLog.Accept(quest) == null) return false;
        OnInventoryChanged();
        if (player != null) CheckDestinations(player.CurrentCell);
        return true;
    }

    public QuestProgress Find(QuestData quest) => QuestLog.Find(quest);

    private void OnInventoryChanged()
    {
        if (inventory != null) QuestLog.RecordItems(inventory.CountOf);
    }

    private static void CheckDestinations(Vector3Int cell)
    {
        foreach (QuestDestination destination in QuestDestination.Active)
        {
            if (destination.Contains(cell))
                QuestLog.RecordDestination(destination.DestinationId);
        }
    }

    // J 창에서 보상을 받을 수 있으면 true. 받을 수 없으면 이유를 reason에 담는다.
    public bool CanClaim(QuestProgress progress, out string reason) => CanClaim(progress, false, out reason);

    // atQuestGiver: 퀘스트를 준 NPC에게 보고하는 중이면 true. Return To Npc 퀘스트는 이때만 받을 수 있다.
    public bool CanClaim(QuestProgress progress, bool atQuestGiver, out string reason)
    {
        reason = null;
        if (progress == null) reason = "Select a quest.";
        else if (!QuestLog.Contains(progress)) reason = "This quest is not in the quest log.";
        else if (!progress.IsCompleted) reason = "Complete all objectives first.";
        else if (progress.RewardClaimed) reason = "Reward already claimed.";
        else if (progress.Quest.returnToNpc && !atQuestGiver) reason = "Report back to the quest giver.";
        else if (progress.Quest.experience > 0 && progression == null) reason = "Player progression is missing.";
        else if (!CanFitItems(progress.Quest)) reason = "Not enough inventory space.";
        return reason == null;
    }

    private bool CanFitItems(QuestData quest)
    {
        List<(ItemData item, int count)> items = RewardItems(quest);
        return items.Count == 0 || (inventory != null && inventory.CanAdd(items));
    }

    public bool TryClaim(QuestProgress progress) => TryClaim(progress, false, out _);

    // 퀘스트당 한 번만 지급한다. 가방 공간을 먼저 확인했으므로 아이템이 일부만 들어가는 일은 없다.
    // 받을 수 없으면 아무것도 주지 않고 퀘스트는 보상 대기 상태로 남는다.
    public bool TryClaim(QuestProgress progress, bool atQuestGiver, out string reason)
    {
        if (!CanClaim(progress, atQuestGiver, out reason) || !QuestLog.TryMarkRewardClaimed(progress))
        {
            reason ??= "Reward already claimed.";
            QuestLog.Notify(reason);
            return false;
        }

        QuestData quest = progress.Quest;
        if (quest.experience > 0)
            progression.AddExperience(quest.experience);
        PlayerGold.Add(quest.gold);
        foreach (QuestItemReward reward in quest.items)
        {
            if (reward.item != null)
                inventory.Add(reward.item, reward.count);
        }
        QuestLog.Notify("Reward claimed: " + quest.displayName);
        return true;
    }

    private static List<(ItemData item, int count)> RewardItems(QuestData quest)
    {
        var result = new List<(ItemData, int)>();
        foreach (QuestItemReward reward in quest.items)
        {
            if (reward.item != null) result.Add((reward.item, reward.count));
        }
        return result;
    }
}
