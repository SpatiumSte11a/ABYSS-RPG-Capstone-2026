using UnityEngine;
using UnityEngine.UI;

namespace Abyss.UI
{
    // 퀘스트창 왼쪽 목록의 한 줄. QuestWindow가 프리팹의 템플릿(Entry Template)을 복제해서 쓴다.
    public sealed class QuestListEntry : MonoBehaviour
    {
        [SerializeField] private Button button;
        [SerializeField] private Image background;
        [SerializeField] private Outline outline;
        [SerializeField] private Text nameText;
        [SerializeField] private Text statusText;

        public Button Button => button;

        // 선택한 줄은 배경·테두리·글자를 밝게 한다
        public void Display(string questName, string status, bool selected, QuestWindow.EntryColors colors)
        {
            nameText.text = questName;
            statusText.text = status;
            background.color = selected ? colors.selectedBackground : colors.normalBackground;
            outline.effectColor = selected ? colors.selectedOutline : colors.normalOutline;
            nameText.color = selected ? colors.selectedText : colors.normalText;
        }
    }
}
