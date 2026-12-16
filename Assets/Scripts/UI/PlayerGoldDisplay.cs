using UnityEngine;
using UnityEngine.UI;

namespace Abyss.UI
{
    // 인벤토리 창 왼쪽 아래의 골드 표시. PlayerGold가 바뀔 때만 갱신한다.
    public sealed class PlayerGoldDisplay : MonoBehaviour
    {
        [SerializeField] private Text goldText;

        private void OnEnable()
        {
            PlayerGold.Changed += Refresh;
            Refresh();
        }

        private void OnDisable()
        {
            PlayerGold.Changed -= Refresh;
        }

        private void Refresh()
        {
            if (goldText != null)
                goldText.text = "GOLD  " + PlayerGold.Amount;
        }
    }
}
