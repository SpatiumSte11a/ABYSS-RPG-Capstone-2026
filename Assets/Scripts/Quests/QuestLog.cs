using System;
using System.Collections.Generic;
using UnityEngine;

public enum QuestStatus { NotStarted, Active, ReadyToTurnIn, Completed }

// 받은 퀘스트 하나의 실행 상태. QuestData(공유 에셋)는 읽기만 한다.
public sealed class QuestProgress
{
    private readonly int[] amounts;

    public QuestData Quest { get; }
    public bool IsCompleted { get; private set; }
    public bool RewardClaimed { get; private set; }

    public QuestProgress(QuestData quest)
    {
        Quest = quest;
        amounts = new int[quest.objectives.Length];
    }

    // 저장·재시작 사본으로 다시 만든다. 완료·보상 수령 여부도 그대로 옮겨서 보상을 두 번 받지 않는다
    public QuestProgress(QuestState state) : this(state.Quest)
    {
        for (int i = 0; i < amounts.Length && i < state.Amounts.Length; i++)
            amounts[i] = Mathf.Clamp(state.Amounts[i], 0, Quest.objectives[i].requiredAmount);
        IsCompleted = state.Completed;
        RewardClaimed = state.Completed && state.RewardClaimed;
    }

    public QuestState ToState() => new QuestState
    {
        Quest = Quest,
        Amounts = (int[])amounts.Clone(),
        Completed = IsCompleted,
        RewardClaimed = RewardClaimed
    };

    public int AmountOf(int objective) => amounts[objective];

    public bool IsObjectiveDone(int objective) => amounts[objective] >= Quest.objectives[objective].requiredAmount;

    // 필요 수량을 넘지 않게 저장한다. 값이 바뀌었으면 true
    public bool SetAmount(int objective, int amount)
    {
        int clamped = Mathf.Clamp(amount, 0, Quest.objectives[objective].requiredAmount);
        if (amounts[objective] == clamped) return false;
        amounts[objective] = clamped;
        return true;
    }

    // 모든 목표를 채웠으면 완료로 바꾼다. 완료는 되돌아가지 않는다. 이번에 완료됐으면 true
    public bool TryComplete()
    {
        if (IsCompleted) return false;
        for (int i = 0; i < amounts.Length; i++)
        {
            if (!IsObjectiveDone(i)) return false;
        }
        IsCompleted = true;
        return true;
    }

    public void MarkRewardClaimed() => RewardClaimed = true;
}

// 퀘스트 진행도 한 개의 사본 (PlayerSnapshot, 저장 파일). 살아 있는 QuestProgress와 배열을 공유하지 않는다.
public sealed class QuestState
{
    public QuestData Quest;
    public int[] Amounts = Array.Empty<int>();
    public bool Completed;
    public bool RewardClaimed;
}

// 받은 퀘스트와 진행도를 모아 두는 하나뿐인 목록. 씬을 옮기거나 플레이어가 새로 생겨도 유지된다 (Play를 다시 누르면 초기화).
// NPC 대화, J 퀘스트 창(PlayerQuests를 거쳐), 화면 오른쪽 위 QuestTracker가 모두 이 목록을 읽는다.
//  - 적 처치: EnemyQuestId가 UnitStats.Died 때 RecordKill을 부른다
//  - 아이템 수집·목적지 도달·보상 지급: 플레이어 정보가 필요하므로 PlayerQuests가 맡고 결과를 여기에 기록한다
public static class QuestLog
{
    private static readonly List<QuestProgress> quests = new();

    public static IReadOnlyList<QuestProgress> Quests => quests;
    // 퀘스트 목록이나 진행도, 보상 수령 여부가 바뀌었을 때
    public static event Action Changed;
    // 화면 알림으로 보여줄 문구 (QuestUIBridge가 AbyssHUD.Notify로 보낸다)
    public static event Action<string> Notice;

    // 같은 에셋이거나 questId가 같은 진행도를 찾는다
    public static QuestProgress Find(QuestData quest)
    {
        if (quest == null) return null;
        foreach (QuestProgress progress in quests)
        {
            if (progress.Quest == quest || (!string.IsNullOrEmpty(quest.questId) && progress.Quest.questId == quest.questId))
                return progress;
        }
        return null;
    }

    // 이 목록에 들어 있는 진행도인지 (목록 밖에서 만든 진행도로 보상을 받지 못하게 한다)
    public static bool Contains(QuestProgress progress) => progress != null && quests.Contains(progress);

    public static QuestStatus GetStatus(QuestData quest)
    {
        QuestProgress progress = Find(quest);
        if (progress == null) return QuestStatus.NotStarted;
        if (!progress.IsCompleted) return QuestStatus.Active;
        return progress.RewardClaimed ? QuestStatus.Completed : QuestStatus.ReadyToTurnIn;
    }

    // NPC·테스트 지급 등 모든 수락 경로가 같은 선행 조건을 사용한다.
    public static bool CanAccept(QuestData quest, out string reason)
    {
        reason = null;
        if (quest == null) reason = "Quest is missing.";
        else if (Find(quest) != null) reason = "Quest already accepted.";
        else if (quest.prerequisite != null && GetStatus(quest.prerequisite) != QuestStatus.Completed)
            reason = "Complete and report " + quest.prerequisite.displayName + " first.";
        return reason == null;
    }

    // 퀘스트를 받는다. 이미 받은 퀘스트면 null. 가방·목적지는 PlayerQuests.Accept가 이어서 다시 센다.
    public static QuestProgress Accept(QuestData quest)
    {
        if (!CanAccept(quest, out _)) return null;
        var progress = new QuestProgress(quest);
        quests.Add(progress);
        Notice?.Invoke("New quest: " + quest.displayName);
        CompleteIfDone(progress);
        Changed?.Invoke();
        return progress;
    }

    // 적 한 마리가 실제로 죽었을 때 한 번 불린다. 같은 종류를 노리는 퀘스트가 여러 개면 모두 1씩 오른다.
    public static void RecordKill(string enemyId)
    {
        bool changed = false;
        foreach (QuestProgress progress in quests)
        {
            if (progress.IsCompleted) continue;
            QuestObjective[] objectives = progress.Quest.objectives;
            for (int i = 0; i < objectives.Length; i++)
            {
                if (objectives[i].type != QuestObjectiveType.KillEnemy || objectives[i].targetId != enemyId) continue;
                if (!progress.SetAmount(i, progress.AmountOf(i) + 1)) continue;
                Notice?.Invoke($"{progress.Quest.displayName} {progress.AmountOf(i)}/{objectives[i].requiredAmount}");
                changed = true;
            }
            CompleteIfDone(progress);
        }
        if (changed) Changed?.Invoke();
    }

    // 수집 목표를 지금 가방에 있는 수량으로 맞춘다 (완료 전에는 줄어들 수 있다). countOf: 아이템 보유 수량
    public static void RecordItems(Func<ItemData, int> countOf)
    {
        bool changed = false;
        foreach (QuestProgress progress in quests)
        {
            if (progress.IsCompleted) continue;
            QuestObjective[] objectives = progress.Quest.objectives;
            for (int i = 0; i < objectives.Length; i++)
            {
                if (objectives[i].type == QuestObjectiveType.CollectItem && objectives[i].item != null)
                    changed |= progress.SetAmount(i, countOf(objectives[i].item));
            }
            CompleteIfDone(progress);
        }
        if (changed) Changed?.Invoke();
    }

    // 목적지 목표는 처음 들어왔을 때 채워진다. 다시 들어와도 더 오르지 않는다.
    public static void RecordDestination(string destinationId)
    {
        bool changed = false;
        foreach (QuestProgress progress in quests)
        {
            if (progress.IsCompleted) continue;
            QuestObjective[] objectives = progress.Quest.objectives;
            for (int i = 0; i < objectives.Length; i++)
            {
                if (objectives[i].type == QuestObjectiveType.ReachDestination && objectives[i].targetId == destinationId)
                    changed |= progress.SetAmount(i, objectives[i].requiredAmount);
            }
            CompleteIfDone(progress);
        }
        if (changed) Changed?.Invoke();
    }

    // 보상을 주기 직전에 부른다. 지급 중에 다시 불려도(더블클릭, 가방 변경 이벤트) 두 번 주지 않도록 먼저 표시한다.
    // 목록에 있고, 완료됐고, 아직 받지 않았을 때만 true
    public static bool TryMarkRewardClaimed(QuestProgress progress)
    {
        if (!Contains(progress) || !progress.IsCompleted || progress.RewardClaimed) return false;
        progress.MarkRewardClaimed();
        PlayStats.AddQuestCompleted();
        Changed?.Invoke();
        return true;
    }

    public static void Notify(string message) => Notice?.Invoke(message);

    // 저장·씬 이동용 사본
    public static List<QuestState> Capture()
    {
        var states = new List<QuestState>();
        foreach (QuestProgress progress in quests)
            states.Add(progress.ToState());
        return states;
    }

    // 목록 전체를 사본으로 바꾼다 (새 게임은 빈 목록). 알림 없이 바꾸고 Changed만 한 번 알린다
    public static void Restore(IReadOnlyList<QuestState> states)
    {
        quests.Clear();
        foreach (QuestState state in states)
        {
            if (state != null && state.Quest != null && Find(state.Quest) == null)
                quests.Add(new QuestProgress(state));
        }
        Changed?.Invoke();
    }

    private static void CompleteIfDone(QuestProgress progress)
    {
        if (progress.TryComplete())
            Notice?.Invoke("Quest complete: " + progress.Quest.displayName);
    }

    // Play를 누를 때마다 비운다 (Domain Reload를 꺼도 안전하게). 씬 전환이나 플레이어 재생성 때는 비우지 않는다.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetForPlay()
    {
        quests.Clear();
        Changed = null;
        Notice = null;
    }
}
