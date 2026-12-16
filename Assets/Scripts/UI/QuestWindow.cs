using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Abyss.UI
{
    // JOURNAL [J] 창.
    //  - 왼쪽: ACTIVE / COMPLETED 탭과 퀘스트 목록. 선택한 줄은 밝게 보인다.
    //  - 오른쪽: 선택한 퀘스트의 이름·설명, 목표별 체크와 진행도, 보상과 CLAIM REWARD 버튼.
    // 진행 상태는 QuestLog(PlayerQuests를 거쳐 읽음)에 있고, 이 창은 표시와 버튼 입력만 맡는다.
    // Return To Npc 퀘스트는 여기서 보상을 받지 않고 NPC에게 보고하라고 안내한다.
    // QuestUIBridge가 진행도가 바뀔 때만 Refresh를 부른다(매 프레임 다시 만들지 않는다).
    public sealed class QuestWindow : MonoBehaviour
    {
        [Serializable]
        public sealed class EntryColors
        {
            public Color normalBackground = new Color(0.16f, 0.14f, 0.26f);
            public Color selectedBackground = new Color(0.36f, 0.3f, 0.55f);
            public Color normalOutline = new Color(0.38f, 0.34f, 0.61f);
            public Color selectedOutline = new Color(0.73f, 0.55f, 1f);
            public Color normalText = new Color(0.86f, 0.84f, 1f);
            public Color selectedText = Color.white;
        }

        [SerializeField] private QuestUIBridge bridge;

        [Header("List")]
        [SerializeField] private Button activeTab;
        [SerializeField] private Outline activeTabOutline;
        [SerializeField] private Button completedTab;
        [SerializeField] private Outline completedTabOutline;
        [Tooltip("목록 한 줄의 원본(비활성). 실행 중 필요한 만큼 복제한다")]
        [SerializeField] private QuestListEntry entryTemplate;
        [SerializeField] private float entrySpacing = 42f;
        [Tooltip("목록이 비어 있을 때 안내 문구")]
        [SerializeField] private Text emptyText;
        [SerializeField] private EntryColors entryColors = new EntryColors();

        [Header("Details")]
        [SerializeField] private Text questName;
        [SerializeField] private Text questDescription;
        [Tooltip("목표 한 줄의 원본(비활성). 실행 중 필요한 만큼 복제한다")]
        [SerializeField] private QuestObjectiveRow objectiveTemplate;
        [SerializeField] private float objectiveSpacing = 36f;
        [SerializeField] private Text rewardText;
        [SerializeField] private Button claimButton;
        [Tooltip("보상 상태 안내 (REWARD CLAIMED 등)")]
        [SerializeField] private Text rewardStatus;

        private readonly List<QuestListEntry> entries = new();
        private readonly List<QuestObjectiveRow> rows = new();
        private bool showCompleted;
        private QuestProgress selected;

        private PlayerQuests Quests => bridge != null ? bridge.Quests : null;

        private void Awake()
        {
            activeTab.onClick.AddListener(() => ShowCompleted(false));
            completedTab.onClick.AddListener(() => ShowCompleted(true));
            claimButton.onClick.AddListener(Claim);
            entryTemplate.gameObject.SetActive(false);
            objectiveTemplate.gameObject.SetActive(false);
        }

        private void OnEnable()
        {
            Refresh();
        }

        private void ShowCompleted(bool completed)
        {
            showCompleted = completed;
            selected = null;
            Refresh();
        }

        private void Select(QuestProgress progress)
        {
            selected = progress;
            Refresh();
        }

        public void Refresh()
        {
            if (!isActiveAndEnabled) return;
            activeTabOutline.effectColor = showCompleted ? entryColors.normalOutline : entryColors.selectedOutline;
            completedTabOutline.effectColor = showCompleted ? entryColors.selectedOutline : entryColors.normalOutline;

            List<QuestProgress> visible = VisibleQuests();
            if (selected == null || !visible.Contains(selected))
                selected = visible.Count > 0 ? visible[0] : null;
            RefreshList(visible);
            RefreshDetails();
        }

        private List<QuestProgress> VisibleQuests()
        {
            var result = new List<QuestProgress>();
            PlayerQuests quests = Quests;
            if (quests == null) return result;
            foreach (QuestProgress progress in quests.Quests)
            {
                if (progress.IsCompleted == showCompleted) result.Add(progress);
            }
            return result;
        }

        private void RefreshList(List<QuestProgress> visible)
        {
            for (int i = 0; i < visible.Count; i++)
            {
                QuestListEntry entry = EntryAt(i);
                QuestProgress progress = visible[i];
                entry.gameObject.SetActive(true);
                entry.Display(progress.Quest.displayName, StatusOf(progress), progress == selected, entryColors);
                entry.Button.onClick.RemoveAllListeners();
                entry.Button.onClick.AddListener(() => Select(progress));
            }
            for (int i = visible.Count; i < entries.Count; i++)
                entries[i].gameObject.SetActive(false);

            emptyText.gameObject.SetActive(visible.Count == 0);
            emptyText.text = showCompleted ? "No completed quests." : "No active quests.";
        }

        // 템플릿 바로 아래로 Entry Spacing만큼씩 내려가며 줄을 만든다. 만든 줄은 다시 쓴다.
        private QuestListEntry EntryAt(int index)
        {
            while (entries.Count <= index)
            {
                QuestListEntry entry = Instantiate(entryTemplate, entryTemplate.transform.parent);
                PlaceBelow(entry.transform, entryTemplate.transform, entries.Count * entrySpacing);
                entries.Add(entry);
            }
            return entries[index];
        }

        private QuestObjectiveRow RowAt(int index)
        {
            while (rows.Count <= index)
            {
                QuestObjectiveRow row = Instantiate(objectiveTemplate, objectiveTemplate.transform.parent);
                PlaceBelow(row.transform, objectiveTemplate.transform, rows.Count * objectiveSpacing);
                rows.Add(row);
            }
            return rows[index];
        }

        private static void PlaceBelow(Transform copy, Transform template, float offset)
        {
            var rect = (RectTransform)copy;
            rect.anchoredPosition = ((RectTransform)template).anchoredPosition + Vector2.down * offset;
        }

        private static string StatusOf(QuestProgress progress)
        {
            if (progress.IsCompleted)
            {
                if (progress.RewardClaimed) return "CLAIMED";
                return progress.Quest.returnToNpc ? "REPORT" : "CLAIM";
            }
            int done = 0;
            for (int i = 0; i < progress.Quest.objectives.Length; i++)
            {
                if (progress.IsObjectiveDone(i)) done++;
            }
            return done + "/" + progress.Quest.objectives.Length;
        }

        private void RefreshDetails()
        {
            QuestData quest = selected != null ? selected.Quest : null;
            questName.text = quest != null ? quest.displayName : "No quest selected";
            questDescription.text = quest != null ? quest.description : "";

            int objectiveCount = quest != null ? quest.objectives.Length : 0;
            for (int i = 0; i < objectiveCount; i++)
            {
                QuestObjectiveRow row = RowAt(i);
                QuestObjective objective = quest.objectives[i];
                row.gameObject.SetActive(true);
                row.Display(objective.Text, selected.AmountOf(i), objective.requiredAmount, selected.IsObjectiveDone(i));
            }
            for (int i = objectiveCount; i < rows.Count; i++)
                rows[i].gameObject.SetActive(false);

            rewardText.text = quest != null ? quest.RewardText("\n") : "";
            RefreshClaim();
        }

        private void RefreshClaim()
        {
            PlayerQuests quests = Quests;
            bool claimable = selected != null && selected.IsCompleted && !selected.RewardClaimed && !selected.Quest.returnToNpc;
            claimButton.gameObject.SetActive(claimable);

            if (selected == null)
            {
                rewardStatus.text = "";
            }
            else if (selected.RewardClaimed)
            {
                rewardStatus.text = "REWARD CLAIMED";
            }
            else if (!selected.IsCompleted)
            {
                rewardStatus.text = "Complete all objectives to claim.";
            }
            else if (selected.Quest.returnToNpc)
            {
                rewardStatus.text = "Report back to the quest giver.";
            }
            else
            {
                string reason = null;
                claimButton.interactable = quests != null && quests.CanClaim(selected, out reason);
                rewardStatus.text = reason ?? "";
            }
        }

        private void Claim()
        {
            PlayerQuests quests = Quests;
            if (quests != null && selected != null)
                quests.TryClaim(selected); // 성공하면 QuestLog.Changed로 창이 다시 그려진다. Return To Npc 퀘스트는 거절된다
        }
    }
}
