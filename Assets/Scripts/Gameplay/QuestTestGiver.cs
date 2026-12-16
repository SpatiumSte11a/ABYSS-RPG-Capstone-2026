using System;
using UnityEngine;

// 테스트 전용. 새 게임으로 플레이어가 생기면 Quests 목록의 퀘스트를 자동으로 준다.
// 이 컴포넌트를 끄면(체크 해제) 자동 지급하지 않는다.
// 새 게임 시작값일 때만 PlayerPersistence가 Give를 한 번 부른다 (복원한 퀘스트 목록에 섞지 않는다).
public sealed class QuestTestGiver : MonoBehaviour
{
    [SerializeField] private PlayerQuests playerQuests;
    [SerializeField] private QuestData[] quests = Array.Empty<QuestData>();

    public void Give()
    {
        if (!isActiveAndEnabled || playerQuests == null) return;
        foreach (QuestData quest in quests)
            playerQuests.Accept(quest);
    }
}
