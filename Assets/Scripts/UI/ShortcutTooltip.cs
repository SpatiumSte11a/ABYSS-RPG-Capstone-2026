using UnityEngine;
using UnityEngine.EventSystems;

namespace Abyss.UI
{
    public sealed class ShortcutTooltip : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerClickHandler
    {
        public GameObject tooltip;
        public void OnPointerEnter(PointerEventData eventData) { tooltip.SetActive(true); }
        public void OnPointerExit(PointerEventData eventData) { tooltip.SetActive(false); }
        public void OnPointerClick(PointerEventData eventData) { tooltip.SetActive(false); }
        void OnDisable() { if (tooltip != null) tooltip.SetActive(false); }
    }
}
