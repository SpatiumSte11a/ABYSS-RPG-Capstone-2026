using UnityEngine;

namespace Abyss.UI
{
    // 플레이어의 PlayerQuests와 JOURNAL 창(QuestWindow)을 잇는다.
    // 씬을 다시 불러오거나 재시도로 플레이어가 새로 생기면 구독을 해제하고 새 플레이어에 다시 연결한다.
    public sealed class QuestUIBridge : MonoBehaviour
    {
        [SerializeField] private UnitStatsUIBridge statsBridge;
        [SerializeField] private QuestWindow window;

        private PlayerQuests quests;

        public PlayerQuests Quests => quests;

        private void Update()
        {
            PlayerQuests current = null;
            UnitStats player = statsBridge != null ? statsBridge.Bound : null;
            if (player != null) player.TryGetComponent(out current);
            if (ReferenceEquals(current, quests)) return;

            Unsubscribe();
            quests = current;
            if (quests != null)
            {
                quests.Changed += RefreshWindow;
                quests.Notice += AbyssHUD.Notify;
            }
            RefreshWindow();
        }

        private void OnDisable()
        {
            Unsubscribe();
            quests = null;
        }

        // 플레이어가 이미 파괴됐어도 구독은 해제한다 (Unity의 == null 대신 ReferenceEquals)
        private void Unsubscribe()
        {
            if (ReferenceEquals(quests, null)) return;
            quests.Changed -= RefreshWindow;
            quests.Notice -= AbyssHUD.Notify;
        }

        private void RefreshWindow()
        {
            if (window != null) window.Refresh();
        }
    }
}
