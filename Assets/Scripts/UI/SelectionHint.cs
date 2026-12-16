using UnityEngine;
using UnityEngine.EventSystems;

namespace Abyss.UI
{
    // 버튼이 선택돼 있는 동안만 설명창(Hint)을 보여 준다.
    // 메인 메뉴 버튼은 마우스를 올리면 선택되므로(MainMenuSelectable), 마우스와 키보드 둘 다 이것 하나로 처리된다.
    // 설명창의 모양과 문구는 프리팹에서 직접 편집한다.
    public sealed class SelectionHint : MonoBehaviour, ISelectHandler, IDeselectHandler
    {
        [Tooltip("이 버튼이 선택됐을 때 켤 설명창 오브젝트 (평소에는 꺼 둔다)")]
        [SerializeField] private GameObject hint;

        private void Awake() => SetVisible(false);

        private void OnDisable() => SetVisible(false);

        public void OnSelect(BaseEventData eventData) => SetVisible(true);

        public void OnDeselect(BaseEventData eventData) => SetVisible(false);

        private void SetVisible(bool visible)
        {
            if (hint != null)
                hint.SetActive(visible);
        }
    }
}
