using UnityEngine;
using UnityEngine.EventSystems;

namespace Abyss.UI
{
    // Single click still uses the existing Button selection. Only a second left click buys.
    // 마우스를 올리고 내리는 것은 상점 옆 비교창을 바꾸는 데만 쓴다(선택·구매는 바뀌지 않는다).
    public sealed class ShopRowClick : MonoBehaviour, IPointerClickHandler, IPointerEnterHandler, IPointerExitHandler
    {
        [SerializeField] private ShopWindow shop;
        [SerializeField] private int rowIndex;

        public void OnPointerClick(PointerEventData data)
        {
            if (shop != null) shop.HandleRowPointerClick(rowIndex, data);
        }

        public void OnPointerEnter(PointerEventData data)
        {
            if (shop != null) shop.HandleRowPointerEnter(rowIndex);
        }

        public void OnPointerExit(PointerEventData data)
        {
            if (shop != null) shop.HandleRowPointerExit(rowIndex);
        }
    }
}
