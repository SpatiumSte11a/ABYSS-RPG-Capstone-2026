using UnityEngine;
using UnityEngine.UI;

namespace Abyss.UI
{
    // 전투 중일 때 화면 왼쪽 위에 지금이 누구 턴인지 표시한다. 탐험 중에는 숨긴다.
    // 전투가 시작되거나 끝나는 순간에는 알림창에도 한 번 알린다.
    // 게임 상태는 TurnManager에서 읽기만 한다.
    public sealed class TurnStatusDisplay : MonoBehaviour
    {
        [Tooltip("상태를 보여줄 글자. AbyssHUD 프리팹의 'Status'")]
        [SerializeField] private Text label;

        [SerializeField] private string playerTurnText = "COMBAT  -  YOUR TURN";
        [SerializeField] private string enemyTurnText = "COMBAT  -  ENEMY TURN";
        [SerializeField] private string combatStartMessage = "Combat started!";
        [SerializeField] private string combatEndMessage = "Combat ended.";

        private bool wasInCombat;
        private string shownText;

        private void Update()
        {
            TurnManager turns = TurnManager.Instance;

            if (label == null || turns == null)
                return;

            bool inCombat = turns.IsInCombat && turns.CurrentState != TurnState.GameOver;

            if (inCombat != wasInCombat)
            {
                // 죽어서 전투가 끝난 경우에는 게임 오버 창이 뜨므로 알리지 않는다
                if (turns.CurrentState != TurnState.GameOver)
                    AbyssHUD.Notify(inCombat ? combatStartMessage : combatEndMessage);

                wasInCombat = inCombat;
            }

            string text = "";

            if (inCombat)
                text = turns.CurrentState == TurnState.EnemyTurn ? enemyTurnText : playerTurnText;

            // 바뀔 때만 글자를 고친다
            if (text == shownText)
                return;

            shownText = text;
            label.text = text;
            label.gameObject.SetActive(text != "");
        }
    }
}
