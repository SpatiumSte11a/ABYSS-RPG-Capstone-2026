using UnityEngine;
using UnityEngine.EventSystems;

namespace Abyss.UI
{
    // 아이콘 칸 하나의 마우스 올림. 툴팁 내용은 StatusIconRow가 매 프레임 Entry에 넣어 둔다.
    public sealed class StatusIconHover : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        internal StatusIconRow Row;
        internal UnitStatusEntry Entry;
        private bool hovered;

        public void OnPointerEnter(PointerEventData eventData) => hovered = true;

        public void OnPointerExit(PointerEventData eventData)
        {
            hovered = false;
            StatusTooltip.Hide(this);
        }

        private void LateUpdate()
        {
            if (hovered) StatusTooltip.Show(this, (RectTransform)transform, Entry, Row);
        }

        private void OnDisable()
        {
            hovered = false;
            StatusTooltip.Hide(this);
        }
    }
}
