using UnityEngine;
using UnityEngine.EventSystems;

namespace Abyss.UI
{
    // STATS [C] 창의 능력치 이름(Text)에 붙인다. 마우스를 올리면 AttributeTooltip을 띄우고, 벗어나거나 꺼지면 숨긴다.
    // 마우스를 받으려면 같은 오브젝트의 Text에 Raycast Target이 켜져 있어야 한다.
    // 클릭·이동·턴은 건드리지 않는다.
    public sealed class AttributeTooltipTrigger : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        [SerializeField] private AttributeTooltip tooltip;
        [SerializeField] private AttributeType attribute;

        public AttributeTooltip Tooltip => tooltip;
        public AttributeType Attribute => attribute;
        public RectTransform Target => (RectTransform)transform;

        public void OnPointerEnter(PointerEventData eventData)
        {
            if (tooltip != null)
                tooltip.Show(this);
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            if (tooltip != null)
                tooltip.HideFor(this);
        }

        // 창을 닫거나 이름이 꺼지면 숨긴다
        private void OnDisable()
        {
            if (tooltip != null)
                tooltip.HideFor(this);
        }
    }
}
