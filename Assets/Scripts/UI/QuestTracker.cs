using System.Text;
using UnityEngine;
using UnityEngine.UI;

namespace Abyss.UI
{
    // 화면 구석의 작은 퀘스트·보상 표시. QuestLog가 바뀔 때만 갱신한다.
    // X 버튼으로 닫으면 이 씬에서는 다시 열리지 않는다 (퀘스트는 J 키·퀘스트 아이콘의 퀘스트 창에서 볼 수 있다).
    public sealed class QuestTracker : MonoBehaviour
    {
        private const string Indent = "    ";
        [SerializeField] private Text questText;
        [Tooltip("글씨 뒤 반투명 배경. 표시할 퀘스트가 없으면 같이 숨긴다")]
        [SerializeField] private Graphic background;
        [Tooltip("누르면 트래커를 닫는 X 버튼")]
        [SerializeField] private Button closeButton;
        [Tooltip("X 버튼을 누를 때 캐릭터가 그 자리로 이동하지 않도록 AbyssHUD에 등록하는 Raycaster")]
        [SerializeField] private GraphicRaycaster raycaster;

        private bool closed;

        private void Awake()
        {
            if (closeButton != null) closeButton.onClick.AddListener(Close);
        }

        private void OnEnable()
        {
            QuestLog.Changed += Refresh;
            AbyssHUD.AddPointerBlocker(raycaster);
            Refresh();
        }

        private void OnDisable()
        {
            QuestLog.Changed -= Refresh;
            AbyssHUD.RemovePointerBlocker(raycaster);
        }

        public void Close()
        {
            GameSfx.PlayUi(SfxId.WindowClose);
            closed = true;
            Refresh();
        }

        private void Refresh()
        {
            var builder = new StringBuilder();
            foreach (QuestProgress progress in QuestLog.Quests)
            {
                if (progress.RewardClaimed) continue;
                QuestData quest = progress.Quest;
                if (builder.Length > 0) builder.AppendLine().AppendLine();
                builder.AppendLine($"<size=22><color=#E4D6B4>{quest.displayName}</color></size>");
                if (!progress.IsCompleted)
                    builder.Append(Indent).AppendLine(CurrentObjective(progress));
                else
                    builder.Append(Indent).AppendLine(quest.returnToNpc ? "Report back" : "Claim reward [J]");
                builder.Append(Indent).AppendLine($"<color=#E0BB63>Gold: {quest.gold}</color>");
                builder.Append(Indent).AppendLine($"<color=#85B8EB>XP: {quest.experience}</color>");
            }

            questText.text = builder.ToString().TrimEnd();
            bool visible = !closed && questText.text.Length > 0;
            questText.gameObject.SetActive(visible);
            if (background != null) background.enabled = visible;
            if (closeButton != null) closeButton.gameObject.SetActive(visible);
        }

        // 아직 끝나지 않은 첫 목표의 요약과 진행도. 목표가 하나여도 무엇을 해야 하는지 함께 표시한다.
        private static string CurrentObjective(QuestProgress progress)
        {
            QuestObjective[] objectives = progress.Quest.objectives;
            for (int i = 0; i < objectives.Length; i++)
            {
                if (progress.IsObjectiveDone(i)) continue;
                string amount = progress.AmountOf(i) + "/" + objectives[i].requiredAmount;
                return objectives[i].Text + " " + amount;
            }
            return "";
        }
    }
}
