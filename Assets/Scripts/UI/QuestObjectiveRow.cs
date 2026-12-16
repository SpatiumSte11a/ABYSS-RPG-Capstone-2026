using UnityEngine;
using UnityEngine.UI;

namespace Abyss.UI
{
    // 퀘스트 목표 한 줄: 체크 칸, 목표 문장, 진행도(예: 2 / 3).
    // QuestWindow가 프리팹의 템플릿(Objective Template)을 복제해서 쓴다.
    public sealed class QuestObjectiveRow : MonoBehaviour
    {
        [Tooltip("목표를 채우면 켜지는 체크 칸 안쪽")]
        [SerializeField] private Image check;
        [SerializeField] private Text label;
        [SerializeField] private Text progress;

        public void Display(string text, int amount, int required, bool done)
        {
            check.enabled = done;
            label.text = text;
            progress.text = amount + " / " + required;
        }
    }
}
