using UnityEngine;

// Independent of tutorial progress: keep the existing arrow while this NPC has a quest.
// 퀘스트를 달성해서(보스 처치 등) 보상을 받으러 가면 되는 상태면, 같은 모양의 속이 채워진 화살표로 바꾼다.
[RequireComponent(typeof(QuestGiverNpc))]
public sealed class NpcQuestMarker : MonoBehaviour
{
    [SerializeField] private TutorialMarker marker;
    [Tooltip("퀘스트 달성(보상 받기 전) 때 보일 화살표. 비우면 늘 원래 화살표를 쓴다")]
    [SerializeField] private Sprite completedSprite;
    private QuestGiverNpc giver;
    private SpriteRenderer markerRenderer;
    private Sprite defaultSprite;

    public bool ShouldShow
    {
        get
        {
            if (giver == null) giver = GetComponent<QuestGiverNpc>();
            QuestData quest = giver.Quest;
            if (quest == null) return false;
            QuestStatus status = QuestLog.GetStatus(quest);
            return status == QuestStatus.Active || status == QuestStatus.ReadyToTurnIn ||
                   (status == QuestStatus.NotStarted && QuestLog.CanAccept(quest, out _));
        }
    }

    // 목표를 다 채우고 이 NPC에게 보상을 받으러 오면 되는 상태
    private bool IsReadyToTurnIn
    {
        get
        {
            if (giver == null) giver = GetComponent<QuestGiverNpc>();
            QuestData quest = giver.Quest;
            return quest != null && QuestLog.GetStatus(quest) == QuestStatus.ReadyToTurnIn;
        }
    }

    private void LateUpdate()
    {
        if (marker == null) return;
        if (ShouldShow)
        {
            UpdateSprite();
            marker.Point(transform);
        }
        else marker.Hide();
    }

    private void UpdateSprite()
    {
        if (markerRenderer == null)
        {
            markerRenderer = marker.GetComponent<SpriteRenderer>();
            if (markerRenderer == null) return;
            defaultSprite = markerRenderer.sprite;
        }
        Sprite wanted = completedSprite != null && IsReadyToTurnIn ? completedSprite : defaultSprite;
        if (markerRenderer.sprite != wanted) markerRenderer.sprite = wanted;
    }

    private void OnDisable()
    {
        if (marker != null) marker.Hide();
    }
}
